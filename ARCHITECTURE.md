# AdvDec.MailSage — Архитектура решения

## Ключевые архитектурные решения

| Аспект | Решение | Обоснование |
|--------|---------|-------------|
| **IPC (обмен между Add-in и AI)** | **Named Pipes + JSON-RPC** | Не требует админских прав (в отличие от COM), работает между 32->64 бит, локально, без TCP/сети. Проще версионирование и отладка. |
| **COM** | **Не используем** для IPC | COM out-of-process требует регистрации интерфейсов (regasm/Tlbexp), proxy/stub для 32<->64, права администратора. Избыточно для задачи. |
| **Add-in** | VSTO, **.NET Framework 4.7.2**, **AnyCPU**, C# 10 | Стандарт для Outlook. AnyCPU автоматически загрузится как 32 или 64 бит в зависимости от Office. |
| **AI Host** | **.NET 8**, Console/Background Worker (`win-x64`), C# 12 | LLamaSharp и тяжелые GGUF-модели требуют 64 бит. .NET 8 на x64 Windows запускается как x64 даже с AnyCPU. `OutputType` = `Exe` (Debug) / `WinExe` (Release). |
| **Общие контракты** | **.NET Standard 2.0**, C# 10 | Единая сборка DTO и интерфейсов, работает и в .NET Framework (VSTO), и в .NET 8 (AI Host). |
| **LLamaSharp** | Инкапсулирован в 64-битном AI Host, lazy load | Не блокирует Outlook, модель грузится при первом запросе. |
| **OpenRouter** | HttpClient внутри AI Host | Внешние вызовы идут из изолированного процесса, не из Outlook. |

## Структура решения (проекты)

```
AdvDec.MailSage.sln
|
├── AdvDec.MailSage/                    <- VSTO Add-in (.NET Framework 4.7.2, AnyCPU, C# 10)
│   ├── ThisAddIn.cs                       (Composition Root)
│   ├── Ribbon/
│   │   ├── MailSageRibbon.cs              (IRibbonExtensibility, UI на русском)
│   │   └── MailSageRibbon.xml             (XML-разметка ленты, embedded resource)
│   ├── Services/
│   │   ├── OutlookService.cs              (обертка над Outlook Object Model)
│   │   ├── AccountMonitor.cs              (слежение за папками выбранного аккаунта)
│   │   ├── AiProxyService.cs              (клиент Named Pipe, реализация IAiEngine)
│   │   ├── AddInController.cs             (оркестрация UI + бизнес-логика)
│   │   ├── AddInLogger.cs                 (статический логгер в %TEMP%\MailSage.log)
│   │   └── RegistryService.cs             (HKCU\Software\AdvDec\MailSage)
│   └── Properties/
│
├── AdvDec.MailSage.Contracts/          <- .NET Standard 2.0, C# 10 (общие типы)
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
├── AdvDec.MailSage.Ipc/                <- .NET Standard 2.0, C# 10 (транспорт)
│   └── JsonRpc/
│       ├── JsonRpcAiClient.cs             (IAiEngine поверх NamedPipeClientStream)
│       ├── JsonRpcAiServer.cs             (диспетчер RPC-вызовов)
│       └── JsonRpcMessage.cs              (внутренний DTO для JSON-RPC)
│
├── AdvDec.MailSage.AI.Host/            <- .NET 8, AnyCPU, C# 12, Console App (публикуется win-x64)
│   ├── Program.cs
│   ├── HostService.cs                     (HostedService, держит PipeServer)
│   ├── AiEngineRpcImpl.cs                 (реализация IAiEngine для JSON-RPC)
│   └── appsettings.json
│
├── AdvDec.MailSage.AI.Core/            <- .NET 8, AnyCPU, C# 12 (чистая логика)
│   ├── Abstractions/
│   │   └── ILanguageModel.cs
│   ├── Models/
│   │   └── ModelCapabilities.cs
│   ├── Providers/
│   │   ├── LlamaSharpProvider.cs          (заглушка — NotImplementedException)
│   │   ├── OpenRouterProvider.cs          (заглушка — NotImplementedException)
│   │   ├── ModelRouter.cs                 (выбор модели по задаче)
│   │   └── StubLanguageModel.cs           (рабочий демо-провайдер)
│   └── Prompts/
│       └── AnalysisPromptBuilder.cs
│
├── AdvDec.MailSage.Tests/              <- net472, MSTest, C# 7.3
├── AdvDec.MailSage.Tests.AI.Core/      <- net8.0, xUnit + Moq, C# 12
└── AdvDec.MailSage.Tests.Integration/  <- net8.0, xUnit, C# 12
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

### Автоматическая сборка AI Host

VSTO-проект содержит цель `BuildAiHost` (`BeforeTargets="BeforeBuild"`), которая автоматически вызывает `Restore;Build` для `AdvDec.MailSage.AI.Host.csproj` перед компиляцией add-in. Это гарантирует, что `AI.Host.exe` всегда актуален при сборке через MSBuild (`build-all.cmd` или Visual Studio).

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

> **Скрипты:** `test.cmd`, `test-sdk.cmd` и `test-vsto.cmd` принимают аргумент `Debug` или `Release` (по умолчанию `Debug`).

### Отладка

1. Соберите `AdvDec.MailSage.AI.Host` (или полагайтесь на `BuildAiHost` при сборке VSTO).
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
    public DateTime ReceivedTime { get; set; }
    public List<AttachmentInfo> Attachments { get; set; } = new();
}

public class AttachmentInfo
{
    public string FileName { get; set; } = string.Empty;
    public long Size { get; set; }
    public string ContentType { get; set; } = string.Empty;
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
    public TimeSpan Duration { get; set; }
}

public class ModelInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public bool IsLocal { get; set; }
    public bool IsAvailable { get; set; }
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

На текущий момент модели и `ModelRouter` жёстко заданы в `Program.cs`:

```csharp
// AI.Host — точка входа
var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
builder.Logging.AddSimpleConsole(options =>
{
    options.ColorBehavior = LoggerColorBehavior.Enabled;
    options.SingleLine = true;
    options.TimestampFormat = "[HH:mm:ss] ";
});

var sharedHttpClient = new HttpClient { BaseAddress = new Uri("https://openrouter.ai/api/") };

var stubModel = new StubLanguageModel("stub-llama");
var llamaModel = new LlamaSharpProvider("qwen2.5-3b", @"C:\Models\qwen2.5-3b-instruct-q4_0.gguf");
var openRouterGpt4o = new OpenRouterProvider("openrouter-gpt4o", "not-set", sharedHttpClient);
var openRouterClaude = new OpenRouterProvider("openrouter-claude-sonnet", "not-set", sharedHttpClient);

var router = new ModelRouter(
    new ILanguageModel[] { stubModel, llamaModel, openRouterGpt4o, openRouterClaude },
    "stub-llama");

var modelInfos = new List<ModelInfo>
{
    new() { Id = "stub-llama", Name = "Stub Llama (Demo)", Provider = "LlamaSharp", IsLocal = true, IsAvailable = true },
    new() { Id = "qwen2.5-3b", Name = "Qwen 2.5 3B", Provider = "LlamaSharp", IsLocal = true, IsAvailable = File.Exists(@"C:\Models\qwen2.5-3b-instruct-q4_0.gguf") },
    new() { Id = "openrouter-gpt4o", Name = "OpenAI GPT-4o", Provider = "OpenRouter", IsLocal = false, IsAvailable = false },
    new() { Id = "openrouter-claude-sonnet", Name = "Anthropic Claude 3.5 Sonnet", Provider = "OpenRouter", IsLocal = false, IsAvailable = false }
};

builder.Services.AddSingleton(router);
builder.Services.AddSingleton<IAiEngine>(sp => new AiEngineRpcImpl(
    sp.GetRequiredService<ModelRouter>(),
    modelInfos,
    sp.GetRequiredService<ILogger<AiEngineRpcImpl>>()));
builder.Services.AddHostedService<HostService>();

var host = builder.Build();
await host.RunAsync().ConfigureAwait(false);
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

| Провайдер | Состояние |
|-----------|-----------|
| `StubLanguageModel` | **Рабочий** — демо-генерация слов с задержкой 50–150 мс |
| `LlamaSharpProvider` | **Заглушка** — `NotImplementedException` (LLamaSharp NuGet закомментированы) |
| `OpenRouterProvider` | **Заглушка** — `NotImplementedException` |

## Поток данных (Sequence)

1. **Outlook запускается** → VSTO Add-in загружается.
2. `ThisAddIn_Startup`:
   * Определяет `pipeName = $"AdvDecMailSage_{Guid.NewGuid():N}"`.
   * Запускает `AdvDec.MailSage.AI.Host.exe {pipeName}` (`Process.Start`, скрытое окно).
   * Ждет `NamedPipeClientStream.Connect(timeout)` (30 секунд).
   * Создает `AiProxyService` (реализацию `IAiEngine`) поверх подключенного pipe.
   * Восстанавливает ранее выбранный аккаунт/провайдер/модель из реестра (`RegistryService`).
3. Пользователь **выбирает аккаунт** в Ribbon dropdown:
   * `OutlookService.SetActiveAccount(smtpAddress)`.
   * `AccountMonitor` подписывается на `Items.ItemAdd` папки Inbox выбранного `Store`.
4. **Приходит письмо** (или пользователь нажимает кнопку):
   * `AddInController` конвертирует `MailItem` → `EmailMessageDto`.
   * Вызывает `_aiEngine.AnalyzeAsync(request)`.
   * `AiProxyService` сериализует в JSON и пишет в Named Pipe.
5. **AI Host** получает вызов через `NamedPipeServer` → `AiEngineRpcImpl` → `AnalysisPromptBuilder` → `ModelRouter` → `StubLanguageModel` / `LlamaSharpProvider` / `OpenRouterProvider`.
6. Результат возвращается по тому же pipe.
7. Add-in показывает результат в `MessageBox` (текущая реализация) или пишет в `UserProperty` письма.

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
| **Извлечение писем** | `AddInController` конвертирует `MailItem` в DTO; тонкая обертка минимизирует зависимость от Outlook. |
| **AI Core** | `AnalysisPromptBuilder` и `ModelRouter` — чистые юнит-тесты. `ILanguageModel` мокается. |
| **LLamaSharp** | Пока заглушка; интеграционный тест на маленькой модели в CI — в планах. |
| **IPC** | Интеграционный тест: `NamedPipeServerStream` <-> `NamedPipeClientStream` + JSON-RPC. |
| **Outlook-зависимый код** | Минимизирован до тонких оберток (`OutlookService`, `AccountMonitor`). |

## Жизненный цикл и отказоустойчивость

* **Heartbeat:** Add-in раз в 30 секунд шлет `HealthCheckAsync()`. Если timeout — процесс считается мертвым.
* **Reconnect:** Если AI Host упал, Add-in убивает процесс-зомби и перезапускает Host с новым `pipeName`.
* **Graceful shutdown:** `ThisAddIn_Shutdown` посылает Host сигнал завершения.
* **Lazy Model Load:** GGUF-модель не грузится при старте Host, а при первом запросе (в будущем, когда `LlamaSharpProvider` будет реализован).
* **Cancellation:** Все операции `IAiEngine` принимают `CancellationToken`.
* **Pipe Security:** `PipeSecurity` с доступом только для текущего Windows-пользователя.
* **Logging:** `AddInLogger` пишет в `%TEMP%\MailSage.log` с временной меткой, уровнем и ID потока. Ошибки логирования подавляются, чтобы не дестабилизировать Outlook.

## Деплой

* **Add-in:** `AnyCPU`, .NET Framework 4.7.2. Устанавливается через ClickOnce/VSTO Add-in installer.
* **AI Host:** публикуется как `win-x64`, framework-dependent (текущая настройка). Лежит рядом с add-in или в подпапке `.
Host\`.
* **Native deps:** `llama.dll` будет копироваться в папку AI Host автоматически при публикации (когда LLamaSharp NuGet будут подключены).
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
|   |  |StubLang-| | LLamaSharp|      |    |
|   |  |uageModel| | Provider  |      |    |
|   |  +---------+ +-----------+      |    |
|   |  +---------+                     |    |
|   |  |OpenRouter|                    |    |
|   |  | Provider |                    |    |
|   |  +---------+                     |    |
|   +----------------------------------+    |
+-------------------------------------------+
```
