# AdvDec.MailSage — Agent Guide

## Project Overview

**AdvDec.MailSage** is a Microsoft Outlook VSTO add-in with an out-of-process AI engine. The add-in communicates with a 64-bit AI Host via Named Pipes (JSON-RPC) to run local LLMs (via LLamaSharp) and cloud models (via OpenRouter) without blocking Outlook.

## Technology Stack

| Component | Target | Notes |
|-----------|--------|-------|
| **Add-in** | .NET Framework 4.7.2, **AnyCPU** | VSTO 4.0, classic `.csproj` format, C# 10.0. References `Microsoft.Office.Interop.Word` for programmatic reply editing. |
| **Contracts** | .NET Standard 2.0, C# 10 | Shared DTOs and `IAiEngine` interface |
| **IPC** | .NET Standard 2.0, C# 10 | Named Pipes + lightweight JSON-RPC transport |
| **AI.Core** | .NET 8, **AnyCPU**, C# 12 | LLamaSharp / OpenRouter providers, prompt builders (runs x64 at runtime) |
| **AI.Host** | .NET 8, **AnyCPU**, C# 12, Console EXE (`win-x64` RID) | `Microsoft.Extensions.Hosting`, self-hosted pipe server. `OutputType` is `Exe` in Debug, `WinExe` in Release |
| **Tests.AI.Core** | net8.0, C# 12 | xUnit + Moq |
| **Tests.Integration** | net8.0, C# 12 | xUnit |
| **Tests** | net472, C# 7.3 | MSTest (VSTO add-in tests) |

## Project Structure

```
AdvDec.MailSage/
├── AdvDec.MailSage.sln
├── ARCHITECTURE.md              # High-level architecture (Russian)
├── AGENTS.md                    # This file
├── README.md                    # Human-facing readme
├── build.cmd                    # Build script (Debug)
├── test.cmd                     # Test script
│
├── AdvDec.MailSage/             # VSTO Add-in (AnyCPU, classic csproj)
│   ├── ThisAddIn.cs             # Composition root
│   ├── Ribbon/
│   │   ├── MailSageRibbon.cs    # IRibbonExtensibility implementation
│   │   └── MailSageRibbon.xml   # Ribbon XML (embedded resource)
│   ├── Services/
│   │   ├── OutlookService.cs    # Outlook Object Model wrapper
│   │   ├── AccountMonitor.cs    # Inbox folder event monitor
│   │   ├── AiProxyService.cs    # NamedPipe client + AI Host process spawn
│   │   ├── AddInController.cs   # UI + business logic orchestration
│   │   ├── ReplyComposerService.cs  # Word editor reply creation + word-by-word typing with markdown formatting
│   │   ├── AddInLogger.cs       # Static file logger (%TEMP%\MailSage.log)
│   │   └── RegistryService.cs   # HKCU persistence for selected account/model
│   └── Properties/
│
├── AdvDec.MailSage.Contracts/   # .NET Standard 2.0 (SDK-style)
│   ├── Dto/
│   │   ├── EmailMessageDto.cs
│   │   ├── AnalysisRequest.cs
│   │   ├── AnalysisResult.cs
│   │   ├── AttachmentInfo.cs
│   │   └── ModelInfo.cs
│   ├── Enums/
│   │   └── AnalysisType.cs
│   └── Ipc/
│       └── IAiEngine.cs
│
├── AdvDec.MailSage.Ipc/         # .NET Standard 2.0 (SDK-style)
│   └── JsonRpc/
│       ├── JsonRpcAiClient.cs   # IAiEngine client implementation
│       ├── JsonRpcAiServer.cs   # Request dispatcher
│       └── JsonRpcMessage.cs    # Internal JSON-RPC DTO
│
├── AdvDec.MailSage.AI.Core/     # .NET 8, AnyCPU (SDK-style)
│   ├── Abstractions/
│   │   └── ILanguageModel.cs
│   ├── Models/
│   │   └── ModelCapabilities.cs
│   ├── Providers/
│   │   ├── LlamaSharpProvider.cs      # Stub (NotImplementedException)
│   │   ├── OpenRouterProvider.cs      # Stub (NotImplementedException)
│   │   ├── ModelRouter.cs             # Routing by model ID
│   │   └── StubLanguageModel.cs       # Working demo provider
│   └── Prompts/
│       └── AnalysisPromptBuilder.cs
│
├── AdvDec.MailSage.AI.Host/     # .NET 8, AnyCPU, Console EXE (SDK-style)
│   ├── Program.cs
│   ├── HostService.cs           # BackgroundService hosting NamedPipeServerStream
│   ├── AiEngineRpcImpl.cs       # Server-side IAiEngine implementation
│   └── appsettings.json
│
├── AdvDec.MailSage.Tests/       # net472, MSTest (SDK-style)
│   └── ThisAddInTests.cs
│
├── AdvDec.MailSage.Tests.AI.Core/      # net8.0, xUnit + Moq
│   ├── Prompts/
│   │   └── AnalysisPromptBuilderTests.cs
│   └── Providers/
│       └── ModelRouterTests.cs
│
└── AdvDec.MailSage.Tests.Integration/  # net8.0, xUnit
    └── Ipc/
        └── NamedPipeIntegrationTests.cs
```

## Build System

### Platform Rules

| Project | Platform | Why |
|---------|----------|-----|
| `AdvDec.MailSage` | **AnyCPU** | Must load into 32-bit or 64-bit Outlook |
| `AdvDec.MailSage.AI.Host` | **AnyCPU** (publishes as `win-x64`) | LLamaSharp runs in 64-bit process via OS default on x64 Windows |
| `AdvDec.MailSage.AI.Core` | **AnyCPU** | Loaded by AI.Host; JIT-compiles to x64 at runtime |
| All others | **AnyCPU** | .NET Standard 2.0 or test projects |

> **Critical:** Never change the VSTO add-in to `x64` — it will fail to load in 32-bit Office installations.
> **Note:** LLamaSharp requires a 64-bit process. On x64 Windows, .NET 8 defaults to x64 execution even with `AnyCPU`, so native `llama.dll` loads correctly.

### Warnings Policy

All projects have `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` enabled. Warnings must be resolved architecturally — never suppressed with `#pragma warning disable` or `NoWarn` (unless explicitly documented).

> **Exception:** `AdvDec.MailSage.AI.Host` explicitly sets `<NoWarn>CA1416</NoWarn>` because it uses platform-specific Windows APIs (`NamedPipeServerStreamAcl`, `PipeSecurity`). This is the only allowed suppression.

### Automatic AI Host Build

The VSTO `.csproj` contains an MSBuild target (`BuildAiHost`) that automatically restores and builds `AdvDec.MailSage.AI.Host` **before** the add-in compiles:

```xml
<Target Name="BuildAiHost" BeforeTargets="BeforeBuild">
  <MSBuild Projects="..\AdvDec.MailSage.AI.Host\AdvDec.MailSage.AI.Host.csproj"
           Targets="Restore;Build"
           Properties="Configuration=$(Configuration);Platform=AnyCPU" />
</Target>
```

This means `build-all.cmd` (MSBuild) will always produce a fresh `AI.Host.exe` alongside the add-in.

### Build Commands

#### Quick reference

| Script | What it does | When to use |
|--------|--------------|-------------|
| `clean.cmd` | Deletes `bin/`, `obj/`, `.lscache`, `TestResults/`, `.vs/` | Before switching build methods or after pull |
| `build-sdk.cmd [Debug\|Release]` | `dotnet build` for all SDK-style projects | Working on AI/IPC only; faster, no VSTO |
| `build-all.cmd [Debug\|Release]` | `msbuild` for the **entire** solution | When VSTO add-in changed or for CI |
| `test-sdk.cmd [Debug\|Release]` | Runs xUnit tests (AI.Core + Integration) | After either build script |
| `test-vsto.cmd [Debug\|Release]` | Runs MSTest (net472) via `dotnet vstest` | Only after `build-all.cmd` |
| `test.cmd [Debug\|Release]` | Runs `test-sdk.cmd` + `test-vsto.cmd` | Full validation |

> **Default:** `Debug` is used when configuration is omitted. Pass `Release` as the first argument to any build or test script. All scripts validate the argument and reject unknown values.

#### SDK-style projects (Contracts, Ipc, AI.Core, AI.Host, Tests)

```powershell
# Option A: convenience script (recommended)
.\build-sdk.cmd          # Debug (default)
.\build-sdk.cmd Release  # Release

# Option B: manual (add --disable-build-servers if VBCSCompiler locks files)
dotnet build AdvDec.MailSage.Contracts --disable-build-servers --property:Platform=AnyCPU --property:Configuration=Debug
dotnet build AdvDec.MailSage.Ipc --disable-build-servers --property:Platform=AnyCPU --property:Configuration=Debug
...
```

#### VSTO Add-in (classic csproj)

The VSTO project **cannot** be built with `dotnet build` (it requires `Microsoft.VisualStudio.Tools.Office.targets`). Always use MSBuild:

```powershell
# Convenience script
.\build-all.cmd          # Debug (default)
.\build-all.cmd Release  # Release

# Manual
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform="Any CPU"
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Release /p:Platform="Any CPU"
```

### Run / Debug

1. Set `AdvDec.MailSage` as the startup project in Visual Studio.
2. Press **F5** — Visual Studio launches Outlook with the add-in loaded. (`BuildAiHost` ensures the EXE is built automatically.)
3. `ThisAddIn_Startup` automatically:
   - generates a unique pipe name,
   - launches `AdvDec.MailSage.AI.Host.exe`,
   - connects via `NamedPipeClientStream`,
   - creates the `IAiEngine` proxy.

## Testing

### Running Tests

```powershell
# All tests at once
.\test.cmd          # Debug (default)
.\test.cmd Release  # Release

# SDK tests only (xUnit, .NET 8)
.\test-sdk.cmd
.\test-sdk.cmd Release

# VSTO tests only (MSTest, .NET Framework 4.7.2)
.\test-vsto.cmd
.\test-vsto.cmd Release
```

#### Manual test commands (for diagnostics)

```powershell
# SDK tests (Debug)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll

# SDK tests (Release)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\Release\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\Release\net8.0\AdvDec.MailSage.Tests.Integration.dll

# VSTO tests (only valid after build-all.cmd / MSBuild)
dotnet vstest AdvDec.MailSage.Tests\bin\Debug\net472\AdvDec.MailSage.Tests.dll
dotnet vstest AdvDec.MailSage.Tests\bin\Release\net472\AdvDec.MailSage.Tests.dll
```

### Current Test Coverage

| Assembly | Framework | Count | Focus |
|----------|-----------|-------|-------|
| `AdvDec.MailSage.Tests.AI.Core` | net8.0, xUnit | 5 | `AnalysisPromptBuilder` (2), `ModelRouter` (3) |
| `AdvDec.MailSage.Tests.Integration` | net8.0, xUnit | 2 | `HealthCheck` + `AnalyzeAsync` over real Named Pipe |
| `AdvDec.MailSage.Tests` | net472, MSTest | 1 | Placeholder (`Placeholder_Test_Passes`) |

### Testability Guidelines

- **Contracts** are pure DTOs — trivial to test.
- **AI.Core** uses `ILanguageModel` abstraction — mock it for prompt/router tests.
- **Add-in logic** (`AddInController`) depends on `IAiEngine`, not concrete pipes — mock `IAiEngine`.
- **Outlook interop** is wrapped in `OutlookService` / `AccountMonitor` — keep these thin.
- **Integration tests** spin up real `NamedPipeServerStream` + `NamedPipeClientStream` pairs to validate JSON-RPC serialization.

## Inter-Process Communication (IPC)

- **Transport:** `System.IO.Pipes` (Named Pipes), local machine only.
- **Protocol:** Line-delimited JSON (one JSON object per line).
- **Security:** `PipeSecurity` restricted to the current Windows user SID.
- **No COM registration** is required. The add-in spawns `AI.Host.exe` with a generated pipe name passed via command-line argument.

## NuGet Packages

| Project | Package | Version |
|---------|---------|---------|
| Contracts | `Microsoft.Bcl.AsyncInterfaces` | 8.0.0 |
| Ipc | `System.Text.Json` | 8.0.5 |
| Ipc | `System.IO.Pipes.AccessControl` | 5.0.0 |
| Ipc | `Microsoft.Extensions.Logging.Abstractions` | 8.0.0 |
| VSTO Add-in | `Microsoft.Extensions.Logging.Abstractions` | 8.0.0 |
| AI.Host | `Microsoft.Extensions.Hosting` | 8.0.0 |
| AI.Host | `Microsoft.Extensions.Configuration.Json` | 8.0.0 |
| AI.Host | `Microsoft.Extensions.Options.ConfigurationExtensions` | 8.0.0 |
| Tests (VSTO) | `Microsoft.NET.Test.Sdk` | 17.8.0 |
| Tests (VSTO) | `MSTest.TestAdapter` | 3.1.1 |
| Tests (VSTO) | `MSTest.TestFramework` | 3.1.1 |
| Tests.AI.Core | `Microsoft.NET.Test.Sdk` | 17.8.0 |
| Tests.AI.Core | `xunit` | 2.6.2 |
| Tests.AI.Core | `xunit.runner.visualstudio` | 2.5.4 |
| Tests.AI.Core | `Moq` | 4.20.69 |
| Tests.Integration | `Microsoft.NET.Test.Sdk` | 17.8.0 |
| Tests.Integration | `xunit` | 2.6.2 |
| Tests.Integration | `xunit.runner.visualstudio` | 2.5.4 |

> **Note:** `LLamaSharp` packages are **commented out** in `AI.Core.csproj` — the project compiles without them. `LlamaSharpProvider` and `OpenRouterProvider` are currently stubs that throw `NotImplementedException`. Only `StubLanguageModel` has a working implementation (word-by-word demo generation with delays).

## Security Considerations

- **Pipe ACL:** Only the current interactive user can connect to the AI Host pipe.
- **API Keys:** OpenRouter keys should be stored in Windows Credential Manager or DPAPI-encrypted config, not committed to source control.
- **ClickOnce signing:** The temporary PFX (`AdvDec.MailSage_TemporaryKey.pfx`) must be replaced with a production certificate before release.
- **Models:** GGUF files are stored outside the install directory (`%LocalAppData%\AdvDec.MailSage\Models\`) to avoid bloating the installer.
- **Registry:** `RegistryService` persists only non-sensitive UI state (`SelectedAccount`, `SelectedProvider`, `SelectedModel`) under `HKCU\Software\AdvDec\MailSage`.

## Common Pitfalls for Agents

1. **Do not** use `dotnet build` on the VSTO project — it will fail with missing `Microsoft.VisualStudio.Tools.Office.targets`.
2. **Do not** change `AdvDec.MailSage` platform to `x64` — keep it `AnyCPU`.
3. **Do not** reference `AI.Core` or `AI.Host` directly from the VSTO project — they are .NET 8 (runs as x64). The add-in only references `Contracts` and `Ipc` (both .NET Standard 2.0).
4. When adding new files to the VSTO project, you **must** add `<Compile Include="...">` entries in the classic `.csproj` file — SDK-style auto-globbing does not apply.
5. `StreamReader` over a `NamedPipeServerStream` may throw `IOException` or `ObjectDisposedException` when the client disconnects — handle gracefully (see `JsonRpcAiServer.RunAsync`).
6. The VSTO project **auto-builds** `AI.Host` via `BuildAiHost` target, so you generally do not need to run `build-sdk.cmd` before `build-all.cmd`.
7. **Word Interop thread affinity:** `Inspector.WordEditor` and all `Word.Document` / `Word.Range` operations must run on the UI thread. Do **not** use `ConfigureAwait(false)` before or during Word OM calls.
8. **Word Interop initialization delay:** After `MailItem.Reply()` + `Display()`, `Inspector.WordEditor` may not be immediately ready. Always await a short delay (`Task.Delay(200-300)`) before casting `Inspector.WordEditor` to `Word.Document`.
9. **No `record` types in the VSTO project:** .NET Framework 4.7.2 does not provide `System.Runtime.CompilerServices.IsExternalInit` without a polyfill. Use plain `struct` or `class` instead of `record struct` / `record class`.
10. **Ambiguous `Exception` type:** When `using Microsoft.Office.Interop.Outlook;` is present, `catch (Exception ex)` becomes ambiguous because Outlook defines its own `Exception` type. Always qualify it as `catch (System.Exception ex)`.
11. **Reply feature:** The Ribbon `btnReply` creates a real Outlook reply (`MailItem.Reply()`), sends `AnalysisType.ReplyDraft` to the AI Host, then types the response word-by-word into the Word editor using `Word.Range.Text`. It supports live `**bold**` and `*italic*` formatting parsed from markdown.
