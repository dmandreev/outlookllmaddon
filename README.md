# AdvDec.MailSage

AI-ассистент для Microsoft Outlook. Анализирует входящие письма с помощью локальных нейросетей (LLamaSharp) и облачных моделей (OpenRouter), не блокируя работу Outlook.

## Архитектура

Решение состоит из двух основных частей:

1. **VSTO Add-in** (AnyCPU, .NET Framework 4.7.2) — работает внутри Outlook, читает письма, отправляет на анализ.
2. **AI Host** (x64, .NET 8) — изолированный 64-битный процесс, загружает LLM-модели и выполняет инференс.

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
│   └── Services/                       # OutlookService, AccountMonitor, AiProxyService
├── AdvDec.MailSage.Contracts/          # DTO и интерфейсы (.NET Standard 2.0)
├── AdvDec.MailSage.Ipc/                # Named Pipes + JSON-RPC (.NET Standard 2.0)
├── AdvDec.MailSage.AI.Core/            # AI-логика, провайдеры (.NET 8, x64)
├── AdvDec.MailSage.AI.Host/            # Исполняемый хост-процесс (.NET 8, x64)
├── AdvDec.MailSage.Tests/              # Тесты Add-in (MSTest, net472)
├── AdvDec.MailSage.Tests.AI.Core/      # Юнит-тесты AI (xUnit + Moq, net8.0)
└── AdvDec.MailSage.Tests.Integration/  # Интеграционные тесты IPC (xUnit, net8.0)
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
| SDK-проекты (`dotnet build`) | `build-sdk.cmd` | `bin\x64\Debug\...` (текущая платформа x64) |
| Всё решение, включая VSTO (`msbuild`) | `build-all.cmd` | `bin\Debug\...` (Platform=Any CPU) |

> **Почему разные пути?** `dotnet build` по умолчанию использует платформу текущей машины (`x64`), а MSBuild собирает с `Platform="Any CPU"`. Тестовые скрипты (`test-sdk.cmd`, `test-vsto.cmd`) автоматически ищут сборки в обоих местах.

### Быстрая сборка (SDK-only, без VSTO)

Если вы работаете только над AI/IPC логикой и не трогаете Outlook-часть:

```powershell
.\build-sdk.cmd
```

Внутри используется `dotnet build` с флагом `--disable-build-servers`, чтобы избежать зависаний от `VBCSCompiler.exe`.

### Полная сборка (включая VSTO Add-in)

VSTO-проект **нельзя** собрать через `dotnet build` — нужен MSBuild из Visual Studio:

```powershell
.\build-all.cmd
```

Или вручную:

```powershell
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform="Any CPU"
```

### Очистка

```powershell
.\clean.cmd
```

Удаляет все `bin/`, `obj/`, `.lscache`, `TestResults/` и папку `.vs`.

## Тестирование

### Запуск всех тестов

```powershell
.\test.cmd
```

### По отдельности

```powershell
# Только SDK тесты (xUnit, .NET 8) — AI.Core + Integration
.\test-sdk.cmd

# Только VSTO тесты (MSTest, .NET Framework 4.7.2)
.\test-vsto.cmd
```

### Запуск вручную

```powershell
# После build-sdk.cmd (файлы в bin\x64\Debug)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\x64\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\x64\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll

# После build-all.cmd (файлы в bin\Debug)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll

# VSTO тесты (только после build-all.cmd)
dotnet vstest AdvDec.MailSage.Tests\bin\Debug\net472\AdvDec.MailSage.Tests.dll
```

### Ожидаемый результат

- `AdvDec.MailSage.Tests.AI.Core` — 5+ тестов (PromptBuilder, ModelRouter)
- `AdvDec.MailSage.Tests.Integration` — 2 теста (HealthCheck и Analyze через Named Pipe)
- `AdvDec.MailSage.Tests` — 1+ тестов (Add-in logic)

## Отладка

1. Убедитесь, что `AdvDec.MailSage.AI.Host` собран (EXE должен существовать в `bin\x64\Debug\net8.0\win-x64\`).
2. В Visual Studio выберите `AdvDec.MailSage` как стартовый проект.
3. Нажмите **F5** — запустится Outlook с загруженным add-in.
4. `ThisAddIn_Startup` автоматически:
   - сгенерирует уникальное имя Named Pipe,
   - запустит `AdvDec.MailSage.AI.Host.exe`,
   - подключится к нему и создаст прокси `IAiEngine`.

## Конфигурация AI Host

Файл `AdvDec.MailSage.AI.Host\appsettings.json`:

```json
{
  "AiSettings": {
    "DefaultModel": "qwen2.5-3b",
    "Models": [
      {
        "Id": "qwen2.5-3b",
        "Type": "llama",
        "Path": "C:/Models/qwen2.5-3b-instruct-q4_0.gguf",
        "ContextSize": 4096
      },
      {
        "Id": "openrouter-gpt4o",
        "Type": "openrouter",
        "ModelId": "openai/gpt-4o",
        "ApiKey": "${OPENROUTER_API_KEY}"
      }
    ]
  }
}
```

> **Примечание:** GGUF-модели рекомендуется хранить в `%LocalAppData%\AdvDec.MailSage\Models\`, а не внутри папки проекта.

## Безопасность

- Named Pipe доступен **только текущему пользователю Windows** (ACL по SID).
- API-ключи OpenRouter не должны попадать в репозиторий. Используйте переменные окружения или Windows Credential Manager.
- Для production-деплоя замените временный сертификат `AdvDec.MailSage_TemporaryKey.pfx` на доверенный кодовый подписной.

## Лицензия

[Укажите лицензию]
