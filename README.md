# AdvDec.MailSage

AI-ассистент для Microsoft Outlook. Анализирует входящие письма с помощью локальных нейросетей (LLamaSharp) и облачных моделей (OpenRouter), не блокируя работу Outlook.

## Архитектура

Решение состоит из двух основных частей:

1. **VSTO Add-in** (AnyCPU, .NET Framework 4.7.2, C# 10) — работает внутри Outlook, читает письма, отправляет на анализ.
2. **AI Host** (.NET 8, C# 12, публикуется как `win-x64`) — изолированный 64-битный процесс, загружает LLM-модели и выполняет инференс.

Обмен между Add-in и AI Host происходит через **Named Pipes + JSON-RPC** (локально, без сети и админских прав).

```
Outlook (32/64)  --Named Pipe-->  AI Host (64-bit, .NET 8)
      |                               |
      v                               v
  VSTO Add-in                   LLamaSharp
  (AnyCPU)                      OpenRouter
```

Подробное описание архитектуры — в файле [ARCHITECTURE.md](ARCHITECTURE.md).

## Структура репозитория

```
AdvDec.MailSage/
├── AdvDec.MailSage/                    # VSTO Add-in (AnyCPU, .NET Framework 4.7.2)
│   ├── Ribbon/                         # Лента Outlook (IRibbonExtensibility)
│   └── Services/                       # OutlookService, AccountMonitor, AiProxyService,
│                                       # AddInController, AddInLogger, RegistryService
├── AdvDec.MailSage.Contracts/          # DTO и интерфейсы (.NET Standard 2.0, C# 10)
├── AdvDec.MailSage.Ipc/                # Named Pipes + JSON-RPC (.NET Standard 2.0, C# 10)
├── AdvDec.MailSage.AI.Core/            # AI-логика, провайдеры (.NET 8, AnyCPU, C# 12)
├── AdvDec.MailSage.AI.Host/            # Исполняемый хост-процесс (.NET 8, AnyCPU, C# 12,
│                                       # публикуется win-x64; OutputType=Exe в Debug, WinExe в Release)
├── AdvDec.MailSage.Tests/              # Тесты Add-in (MSTest, net472, C# 7.3)
├── AdvDec.MailSage.Tests.AI.Core/      # Юнит-тесты AI (xUnit + Moq, net8.0, C# 12)
└── AdvDec.MailSage.Tests.Integration/  # Интеграционные тесты IPC (xUnit, net8.0, C# 12)
```

## Требования

### Для разработки

- **Windows 10/11** (x64)
- **Visual Studio 2022** с рабочей нагрузкой **«Разработка Office/SharePoint»**
- **.NET Framework 4.7.2 Developer Pack**
- **.NET 8 SDK** (для сборки AI Host и тестов)
- **Microsoft Outlook** (2013 или новее)
- **VSTO 4.0 Runtime** (обычно устанавливается вместе с Office/Visual Studio)

### Для запуска

- .NET 8 Runtime (x64) — если AI Host публикуется как framework-dependent
- Или ничего дополнительного — если AI Host публикуется как self-contained

## Сборка

Проект гибридный: VSTO Add-in использует классический `.csproj` (.NET Framework 4.7.2), а всё остальное — SDK-style (.NET 8 / .NET Standard 2.0). Из-за этого есть важный нюанс:

| Что собираем | Команда | Путь к бинарникам |
|--------------|---------|-------------------|
| SDK-проекты (`dotnet build`) | `build-sdk.cmd` | `bin\<Configuration>\...` |
| Всё решение, включая VSTO (`msbuild`) | `build-all.cmd` | `bin\<Configuration>\...` (Platform=Any CPU) |

> **Единый путь:** все SDK-проекты собираются в `bin\Debug\...` (или `bin\Release\...`) независимо от способа сборки.
>
> По умолчанию используется `Debug`. Для `Release` добавьте аргумент: `build-all.cmd Release`.

### Автоматическая сборка AI Host

VSTO-проект содержит MSBuild-цель `BuildAiHost`, которая автоматически собирает `AdvDec.MailSage.AI.Host` **перед** компиляцией самого add-in. Поэтому `build-all.cmd` всегда производит свежий `AI.Host.exe` вместе с add-in.

### Быстрая сборка (SDK-only, без VSTO)

Если вы работаете только над AI/IPC логикой и не трогаете Outlook-часть:

```powershell
# Debug (по умолчанию)
.\build-sdk.cmd

# Release
.\build-sdk.cmd Release
```

Внутри используется `dotnet build` с флагом `--disable-build-servers`, чтобы избежать зависаний от `VBCSCompiler.exe`.

### Полная сборка (включая VSTO Add-in)

VSTO-проект **нельзя** собрать через `dotnet build` — нужен MSBuild из Visual Studio:

```powershell
# Debug (по умолчанию)
.\build-all.cmd

# Release
.\build-all.cmd Release
```

Или вручную:

```powershell
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform="Any CPU"
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Release /p:Platform="Any CPU"
```

### Очистка

```powershell
.\clean.cmd
```

Удаляет все `bin/`, `obj/`, `.lscache`, `TestResults/` и папку `.vs`.

## Тестирование

### Запуск всех тестов

```powershell
# Debug (по умолчанию)
.\test.cmd

# Release
.\test.cmd Release
```

### По отдельности

```powershell
# Только SDK тесты (xUnit, .NET 8) — AI.Core + Integration
.\test-sdk.cmd
.\test-sdk.cmd Release

# Только VSTO тесты (MSTest, .NET Framework 4.7.2)
.\test-vsto.cmd
.\test-vsto.cmd Release
```

### Запуск вручную

```powershell
# SDK тесты (Debug)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll

# SDK тесты (Release)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\Release\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\Release\net8.0\AdvDec.MailSage.Tests.Integration.dll

# VSTO тесты (только после build-all.cmd)
dotnet vstest AdvDec.MailSage.Tests\bin\Debug\net472\AdvDec.MailSage.Tests.dll
dotnet vstest AdvDec.MailSage.Tests\bin\Release\net472\AdvDec.MailSage.Tests.dll
```

### Ожидаемый результат

| Проект тестов | Количество | Что проверяется |
|---------------|------------|-----------------|
| `AdvDec.MailSage.Tests.AI.Core` | 5 | `AnalysisPromptBuilder` (2), `ModelRouter` (3) |
| `AdvDec.MailSage.Tests.Integration` | 2 | `HealthCheck` и `AnalyzeAsync` через Named Pipe |
| `AdvDec.MailSage.Tests` | 1 | Placeholder (`Placeholder_Test_Passes`) |

## Отладка

1. В Visual Studio выберите `AdvDec.MailSage` как стартовый проект.
2. Нажмите **F5** — запустится Outlook с загруженным add-in. (`BuildAiHost` гарантирует, что EXE собран.)
3. `ThisAddIn_Startup` автоматически:
   - сгенерирует уникальное имя Named Pipe,
   - запустит `AdvDec.MailSage.AI.Host.exe`,
   - подключится к нему и создаст прокси `IAiEngine`.

## Конфигурация AI Host

Файл `AdvDec.MailSage.AI.Host\appsettings.json` (копируется в выходную папку):

```json
{
  "AiSettings": {
    "DefaultModel": "qwen2.5-3b",
    "Models": [
      {
        "Id": "qwen2.5-3b",
        "Type": "llama",
        "Path": "C:\\Models\\qwen2.5-3b-instruct-q4_0.gguf",
        "ContextSize": 4096
      },
      {
        "Id": "openrouter-gpt4o",
        "Type": "openrouter",
        "ModelId": "openai/gpt-4o",
        "ApiKey": "${OPENROUTER_API_KEY}"
      }
    ]
  },
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "Microsoft.Hosting.Lifetime": "Information",
      "System.IO.Pipes": "Warning"
    }
  }
}
```

> **Примечание:** На текущий момент модели жёстко заданы в `Program.cs`. `appsettings.json` содержит логирование и заготовку под будущую конфигурацию моделей. GGUF-модели рекомендуется хранить в `%LocalAppData%\AdvDec.MailSage\Models\`, а не внутри папки проекта.

## Безопасность

- Named Pipe доступен **только текущему пользователю Windows** (ACL по SID).
- API-ключи OpenRouter не должны попадать в репозиторий. Используйте переменные окружения или Windows Credential Manager.
- Для production-деплоя замените временный сертификат `AdvDec.MailSage_TemporaryKey.pfx` на доверенный кодовый подписной.
- Состояние UI (выбранный аккаунт, провайдер, модель) сохраняется в `HKCU\Software\AdvDec\MailSage` через `RegistryService`.

## Лицензия

[Укажите лицензию]
