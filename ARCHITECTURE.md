# AdvDec.MailSage — Архитектура решения

## Ключевые архитектурные решения

| Аспект | Решение | Обоснование |
|--------|---------|-------------|
| **IPC (обмен между Add-in и AI)** | **Named Pipes + JSON-RPC** | Не требует админских прав (в отличие от COM), работает между 32->64 бит, локально, без TCP/сети. Проще версионирование и отладка. |
| **COM** | **Не используем** для IPC | COM out-of-process требует регистрации интерфейсов (regasm/Tlbexp), proxy/stub для 32<->64, права администратора. Избыточно для задачи. |
| **Add-in** | VSTO, **.NET Framework 4.7.2**, **AnyCPU** | Стандарт для Outlook. AnyCPU автоматически загрузится как 32 или 64 бит в зависимости от Office. |
| **AI Host** | **.NET 8**, Console/Background Worker (`win-x64`) | LLamaSharp и тяжелые GGUF-модели требуют 64 бит. .NET 8 на x64 Windows запускается как x64 даже с AnyCPU. |
| **Общие контракты** | **.NET Standard 2.0** | Единая сборка DTO и интерфейсов, работает и в .NET Framework (VSTO), и в .NET 8 (AI Host). |
| **LLamaSharp** | Инкапсулирован в 64-битном AI Host, lazy load | Не блокирует Outlook, модель грузится при первом запросе. |
| **OpenRouter** | HttpClient внутри AI Host | Внешние вызовы идут из изолированного процесса, не из Outlook. |

## Структура решения (проекты)

```
AdvDec.MailSage.sln
|
├── AdvDec.MailSage/                    <- VSTO Add-in (.NET Framework 4.7.2, AnyCPU)
│   ├── ThisAddIn.cs                       (Composition Root)
│   ├── Services/
│   │   ├── OutlookService.cs              (обертка над Outlook Object Model)
│   │   ├── AccountMonitor.cs              (слежение за папками выбранного аккаунта)
│   │   ├── AiProxyService.cs              (клиент Named Pipe, реализация IAiEngine)
│   │   └── AddInController.cs             (оркестрация UI + бизнес-логика)
│   └── Properties/
│
├── AdvDec.MailSage.Contracts/          <- .NET Standard 2.0 (общие типы)
│   ├── Dto/
│   │   ├── EmailMessageDto.cs
│   │   ├── AnalysisRequest.cs
│   │   ├── AnalysisResult.cs
│   │   ├── AttachmentInfo.cs
│   │   └── ModelInfo.cs
│   ├── Enums/
│   │   └── AnalysisType.cs
│   └── Ipc/
│       └── IAiEngine.cs                   (RPC-контракт)
│
├── AdvDec.MailSage.Ipc/                <- .NET Standard 2.0 (транспорт)
│   └── JsonRpc/
│       ├── JsonRpcAiClient.cs             (IAiEngine поверх NamedPipeClientStream)
│       └── JsonRpcAiServer.cs             (диспетчер RPC-вызовов)
│
├── AdvDec.MailSage.AI.Host/            <- .NET 8, AnyCPU, Console App (публикуется win-x64)
│   ├── Program.cs
│   ├── HostService.cs                     (HostedService, держит PipeServer)
│   ├── AiEngineRpcImpl.cs                 (реализация IAiEngine для JSON-RPC)
│   └── appsettings.json
│
├── AdvDec.MailSage.AI.Core/            <- .NET 8, AnyCPU (чистая логика)
│   ├── Abstractions/
│   │   └── ILanguageModel.cs
│   ├── Models/
│   │   └── ModelCapabilities.cs
│   ├── Providers/
│   │   ├── LlamaSharpProvider.cs
│   │   ├── OpenRouterProvider.cs
│   │   └── ModelRouter.cs                 (выбор модели по задаче)
│   └── Prompts/
│       └── AnalysisPromptBuilder.cs
│
├── AdvDec.MailSage.Tests/              <- net472, MSTest
├── AdvDec.MailSage.Tests.AI.Core/      <- net8.0, xUnit + Moq
└── AdvDec.MailSage.Tests.Integration/  <- net8.0, xUnit
    └── Ipc/
        └── NamedPipeIntegrationTests.cs   (Add-in <-> AI Host по Named Pipe)
```

## Сборка и тестирование

### Платформы

| Проект | Платформа | Почему |
|--------|-----------|--------|
| `AdvDec.MailSage` | **AnyCPU** | Должен работать и в 32-битном, и в 64-битном Outlook |
| `AdvDec.MailSage.AI.Host` | **AnyCPU** (публикуется как `win-x64`) | LLamaSharp требует 64-битный процесс; .NET 8 на x64 Windows запускается как x64 даже с AnyCPU |
| `AdvDec.MailSage.AI.Core` | **AnyCPU** | Загружается AI.Host; JIT-компилируется в x64 на x64 Windows |
| Остальные | **AnyCPU** | .NET Standard 2.0 или тесты |

### Сборка SDK-style проектов

```powershell
# Контракты и IPC
dotnet build AdvDec.MailSage.Contracts --property:Platform=AnyCPU --property:Configuration=Debug
dotnet build AdvDec.MailSage.Ipc --property:Platform=AnyCPU --property:Configuration=Debug

# AI ядро и хост
dotnet build AdvDec.MailSage.AI.Core --property:Platform=AnyCPU --property:Configuration=Debug
dotnet build AdvDec.MailSage.AI.Host --property:Platform=AnyCPU --property:Configuration=Debug

# Тесты
dotnet build AdvDec.MailSage.Tests.AI.Core --property:Platform=AnyCPU --property:Configuration=Debug
dotnet build AdvDec.MailSage.Tests.Integration --property:Platform=AnyCPU --property:Configuration=Debug
```

### Сборка VSTO Add-in

VSTO-проект (классический `.csproj`) **не собирается** через `dotnet build`. Используйте Visual Studio или MSBuild:

```powershell
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform='Any CPU'
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Release /p:Platform='Any CPU'
```

### Запуск тестов

```powershell
# Модульные тесты AI.Core (xUnit + Moq)
dotnet test AdvDec.MailSage.Tests.AI.Core

# Интеграционные тесты Named Pipe (xUnit)
dotnet test AdvDec.MailSage.Tests.Integration

# Тесты Add-in (MSTest, требует net472)
dotnet test AdvDec.MailSage.Tests
```

> **Скрипты:** `test.cmd`, `test-sdk.cmd` и `test-vsto.cmd` теперь принимают аргумент `Debug` или `Release` (по умолчанию `Debug`).

### Отладка

1. Соберите `AdvDec.MailSage.AI.Host` (чтобы EXE существовал).
2. В Visual Studio выберите `AdvDec.MailSage` как стартап-проект.
3. Нажмите **F5** — запустится Outlook с загруженным add-in.
4. `ThisAddIn_Startup` автоматически запустит AI Host и подключится по Named Pipe.

## Почему Named Pipes, а не COM

* Нужно регистрировать сборку (`regasm /codebase`) — требуются права администратора.
* Для нестандартных типов в параметрах интерфейсов нужен **Proxy/Stub** (Tlbexp + регистрация).
* Версионирование COM-интерфейсов быстро превращается в ад.
* Зависание AI-процесса может повесить Outlook, т.к. COM-вызовы синхронные.

**Named Pipes**:
* Не требуют регистрации — AI Host просто запускается как `Process.Start()`.
* Асинхронные потоки (`PipeTransmissionMode.Byte`).
* Полный контроль над сериализацией (JSON).
* Можно сделать heartbeat / reconnect.

## Контракты (C#)

```csharp
// AdvDec.MailSage.Contracts — .NET Standard 2.0

namespace AdvDec.MailSage.Contracts.Dto;

public class EmailMessageDto
{
    public string EntryId { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string PlainTextBody { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = string.Empty;
    public List<string> RecipientsTo { get; set; } = new();
    public List<string> RecipientsCc { get; set; } = new();
    public DateTime ReceivedTime { get; set; };
    public List<AttachmentInfo> Attachments { get; set; } = new();
}

public class AnalysisRequest
{
    public EmailMessageDto Email { get; set; } = new();
    public AnalysisType Type { get; set; }
    public string? PreferredModel { get; set; }
}

public class AnalysisResult
{
    public bool Success { get; set; }
    public string OutputText { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public int TokensUsed { get; set; }
    public TimeSpan Duration { get; set; };
}

// ---------- IPC Interface ----------
namespace AdvDec.MailSage.Contracts.Ipc;

public interface IAiEngine
{
    Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken);
    Task<bool> HealthCheckAsync(CancellationToken cancellationToken);
}
```

Этот `IAiEngine` реализуется **дважды**:
* На стороне Add-in: `AiProxyService` — обертка над NamedPipeClient + JSON-RPC.
* На стороне AI Host: `AiEngineRpcImpl` — принимает RPC-вызов и дергает `AI.Core`.

## Архитектура AI Host (64-bit)

```csharp
// AI.Host — точка входа
var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton<ILanguageModel>(sp => 
{
    // Фабрика: LLamaSharp или OpenRouter в зависимости от конфига
    var cfg = sp.GetRequiredService<IOptions<AiSettings>>();
    return cfg.Value.Backend switch
    {
        "llama" => new LlamaSharpProvider(cfg.Value.Llama),
        "openrouter" => new OpenRouterProvider(cfg.Value.OpenRouter),
        _ => new CompositeRouter(...)
    };
});
builder.Services.AddSingleton<IAiEngine, AiEngineRpcImpl>();
builder.Services.AddHostedService<HostService>();
await builder.Build().RunAsync();
```

**Провайдеры моделей:**

```csharp
public interface ILanguageModel
{
    string ModelId { get; }
    ModelCapabilities Capabilities { get; }
    Task<string> GenerateAsync(string prompt, int maxTokens, CancellationToken ct);
}
```

## Поток данных (Sequence)

1. **Outlook запускается** → VSTO Add-in загружается.
2. `ThisAddIn_Startup`:
   * Определяет `pipeName = $"AdvDecMailSage_{Guid.NewGuid():N}"`.
   * Запускает `AdvDec.MailSage.AI.Host.exe {pipeName}` (`Process.Start`, скрытое окно).
   * Ждет `NamedPipeClientStream.Connect(timeout)` (30 секунд).
   * Создает `AiProxyService` (реализацию `IAiEngine`) поверх подключенного pipe.
3. Пользователь **выбирает аккаунт** в Ribbon dropdown:
   * `OutlookService.SetActiveAccount(smtpAddress)`.
   * `AccountMonitor` подписывается на `Items.ItemAdd` папки Inbox выбранного `Store`.
4. **Приходит письмо** (или пользователь нажимает кнопку):
   * `EmailExtractor` конвертирует `MailItem` → `EmailMessageDto`.
   * `AddInController` вызывает `_aiEngine.AnalyzeAsync(request)`.
   * `AiProxyService` сериализует в JSON и пишет в Named Pipe.
5. **AI Host** получает вызов через `NamedPipeServer` → `AiEngineRpcImpl` → `ModelRouter` → `LlamaSharpProvider`/`OpenRouterProvider`.
6. Результат возвращается по тому же pipe.
7. Add-in показывает результат в TaskPane или пишет в `UserProperty` письма.

## Работа с Outlook: выбор аккаунта

```csharp
public class OutlookService
{
    private readonly Application _application;

    public OutlookService(Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    public IEnumerable<AccountInfo> GetAccounts()
    {
        foreach (Account account in _application.Session.Accounts)
            yield return new AccountInfo(account.SmtpAddress, account.DisplayName);
    }

    public MAPIFolder? GetInboxForAccount(string smtpAddress)
    {
        foreach (Account account in _application.Session.Accounts)
        {
            if (account.SmtpAddress.Equals(smtpAddress, StringComparison.OrdinalIgnoreCase))
                return account.DeliveryStore.GetDefaultFolder(OlDefaultFolders.olFolderInbox);
        }
        return null;
    }
}

public record AccountInfo(string SmtpAddress, string DisplayName);
```

**Важно:** `MailItem` принадлежит конкретному `Store`. События `Items.ItemAdd` нужно вешать на Inbox именно выбранного `Store`, а не на `Application.Session.GetDefaultFolder(...)`, который возвращает дефолтный профиль.

## Тестируемость

| Что тестируем | Как |
|---------------|-----|
| **Логика Add-in** | `AddInController` принимает `IAiEngine`. В тестах — моки. |
| **Извлечение писем** | `EmailExtractor` тестируется сгенерированными DTO, без Outlook. |
| **AI Core** | `AnalysisPromptBuilder` и `ModelRouter` — чистые юнит-тесты. `ILanguageModel` мокается. |
| **LLamaSharp** | Интеграционный тест на маленькой модели в CI. |
| **IPC** | Интеграционный тест: `NamedPipeServerStream` <-> `NamedPipeClientStream` + JSON-RPC. |
| **Outlook-зависимый код** | Минимизирован до тонких оберток (`OutlookService`, `AccountMonitor`). |

## Жизненный цикл и отказоустойчивость

* **Heartbeat:** Add-in раз в 30 секунд шлет `HealthCheckAsync()`. Если timeout — процесс считается мертвым.
* **Reconnect:** Если AI Host упал, Add-in убивает процесс-зомби и перезапускает Host с новым `pipeName`.
* **Graceful shutdown:** `ThisAddIn_Shutdown` посылает Host сигнал завершения.
* **Lazy Model Load:** GGUF-модель не грузится при старте Host, а при первом запросе.
* **Cancellation:** Все операции `IAiEngine` принимают `CancellationToken`.
* **Pipe Security:** `PipeSecurity` с доступом только для текущего Windows-пользователя.

## Деплой

* **Add-in:** `AnyCPU`, .NET Framework 4.7.2. Устанавливается через ClickOnce/VSTO Add-in installer.
* **AI Host:** публикуется как `win-x64`, self-contained или framework-dependent. Лежит в подпапке `.\Host\`.
* **Native deps:** `llama.dll` копируется в папку AI Host автоматически при публикации.
* **Models:** GGUF-файлы хранятся в `%LocalAppData%\AdvDec.MailSage\Models\`.

## Итоговая схема

```
+------------------------------------------+
|   Outlook (32 или 64 bit)                |
|   +----------------------------------+   |
|   |  VSTO Add-in (AnyCPU, .NET FW)   |   |
|   |  +----------+  +--------------+  |   |
|   |  | Ribbon/UI|  |AddInController|  |   |
|   |  +-----+----+  +------+-------+  |   |
|   |        |               |          |   |
|   |  +-----v---------------v------+   |   |
|   |  |    AiProxyService          |   |   |
|   |  |    (IAiEngine impl)        |   |   |
|   |  +-----+----------------------+   |   |
|   +--------+--------------------------+   |
|            | Named Pipe (локально)        |
+------------+------------------------------+
             |
+------------v------------------------------+
|   AI Host (64 bit, .NET 8)                |
|   +----------------------------------+    |
|   |  NamedPipeServer + JsonRpc       |    |
|   |  +-----------+-----------------+ |    |
|   |            | IAiEngine            |    |
|   |  +---------v------------------+  |    |
|   |  |  AiEngineRpcImpl            |  |    |
|   |  |  ModelRouter                |  |    |
|   |  +-----+----------+-----------+  |    |
|   |        |          |              |    |
|   |  +-----v---+ +----v------+      |    |
|   |  | LLamaSharp| | OpenRouter|      |    |
|   |  | Provider  | | Provider  |      |    |
|   |  +-----------+ +-----------+      |    |
|   +----------------------------------+    |
+-------------------------------------------+
```
