# AdvDec.MailSage — Agent Guide

## Project Overview

**AdvDec.MailSage** is a Microsoft Outlook VSTO add-in with an out-of-process AI engine. The add-in communicates with a 64-bit AI Host via Named Pipes (JSON-RPC) to run local LLMs (via LLamaSharp) and cloud models (via OpenRouter) without blocking Outlook.

## Technology Stack

| Component | Target | Notes |
|-----------|--------|-------|
| **Add-in** | .NET Framework 4.7.2, **AnyCPU** | VSTO 4.0, classic `.csproj` format |
| **Contracts** | .NET Standard 2.0, C# 10 | Shared DTOs and `IAiEngine` interface |
| **IPC** | .NET Standard 2.0, C# 10 | Named Pipes + lightweight JSON-RPC transport |
| **AI.Core** | .NET 8, **x64** | LLamaSharp / OpenRouter providers, prompt builders |
| **AI.Host** | .NET 8, **x64**, Console EXE | `Microsoft.Extensions.Hosting`, self-hosted pipe server |
| **Tests** | net472 (MSTest) / net8.0 (xUnit + Moq) | Unit + integration tests |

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
│   ├── Services/
│   │   ├── OutlookService.cs
│   │   ├── AccountMonitor.cs
│   │   ├── AiProxyService.cs    # NamedPipe client + AI Host process spawn
│   │   └── AddInController.cs
│   └── Properties/
│
├── AdvDec.MailSage.Contracts/   # .NET Standard 2.0 (SDK-style)
│   ├── Dto/
│   ├── Enums/
│   └── Ipc/IAiEngine.cs
│
├── AdvDec.MailSage.Ipc/         # .NET Standard 2.0 (SDK-style)
│   └── JsonRpc/
│       ├── JsonRpcAiClient.cs   # IAiEngine client implementation
│       └── JsonRpcAiServer.cs   # Request dispatcher
│
├── AdvDec.MailSage.AI.Core/     # .NET 8, x64 (SDK-style)
│   ├── Abstractions/ILanguageModel.cs
│   ├── Providers/
│   │   ├── LlamaSharpProvider.cs
│   │   ├── OpenRouterProvider.cs
│   │   └── ModelRouter.cs
│   └── Prompts/
│
├── AdvDec.MailSage.AI.Host/     # .NET 8, x64, Console EXE (SDK-style)
│   ├── Program.cs
│   ├── HostService.cs           # BackgroundService hosting NamedPipeServerStream
│   ├── AiEngineRpcImpl.cs       # Server-side IAiEngine implementation
│   └── appsettings.json
│
├── AdvDec.MailSage.Tests/       # net472, MSTest (SDK-style)
│   └── ThisAddInTests.cs
│
├── AdvDec.MailSage.Tests.AI.Core/      # net8.0, xUnit + Moq
│   └── Prompts, Providers tests
│
└── AdvDec.MailSage.Tests.Integration/  # net8.0, xUnit
    └── Ipc/NamedPipeIntegrationTests.cs
```

## Build System

### Platform Rules

| Project | Platform | Why |
|---------|----------|-----|
| `AdvDec.MailSage` | **AnyCPU** | Must load into 32-bit or 64-bit Outlook |
| `AdvDec.MailSage.AI.Host` | **x64** | LLamaSharp / large models need 64-bit address space |
| `AdvDec.MailSage.AI.Core` | **x64** | Same as host |
| `AdvDec.MailSage.Tests.AI.Core` | **x64** | Must match the platform of AI.Core |
| All others | **AnyCPU** | .NET Standard 2.0 or test projects |

> **Critical:** Never change the VSTO add-in to `x64` — it will fail to load in 32-bit Office installations.

### Warnings Policy

All projects have `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` enabled. Warnings must be resolved architecturally — never suppressed with `#pragma warning disable` or `NoWarn` (unless explicitly documented, e.g., `CA1416` in AI.Host for platform-specific API usage).

### Build Commands

#### Quick reference

| Script | What it does | When to use |
|--------|--------------|-------------|
| `clean.cmd` | Deletes `bin/`, `obj/`, `.lscache`, `TestResults/`, `.vs/` | Before switching build methods or after pull |
| `build-sdk.cmd` | `dotnet build` for all SDK-style projects | Working on AI/IPC only; faster, no VSTO |
| `build-all.cmd` | `msbuild` for the **entire** solution | When VSTO add-in changed or for CI |
| `test-sdk.cmd` | Runs xUnit tests (AI.Core + Integration) | After either build script |
| `test-vsto.cmd` | Runs MSTest (net472) via `dotnet vstest` | Only after `build-all.cmd` |
| `test.cmd` | Runs `test-sdk.cmd` + `test-vsto.cmd` | Full validation |

#### Platform / output folder nuance

- **`dotnet build`** uses the **current machine platform** (`x64` on modern dev boxes). Output lands in `bin\x64\Debug\...` for projects with `<PlatformTarget>x64</PlatformTarget>`.
- **`msbuild /p:Platform="Any CPU"`** puts output in `bin\Debug\...` (no `x64` subfolder).
- The test scripts (`test-sdk.cmd`, `test-vsto.cmd`) check **both** locations automatically so you don't have to remember which build you ran.

#### SDK-style projects (Contracts, Ipc, AI.Core, AI.Host, Tests)

```powershell
# Option A: convenience script (recommended)
.\build-sdk.cmd

# Option B: manual (add --disable-build-servers if VBCSCompiler locks files)
dotnet build AdvDec.MailSage.Contracts --disable-build-servers
dotnet build AdvDec.MailSage.Ipc --disable-build-servers
dotnet build AdvDec.MailSage.AI.Core --disable-build-servers
dotnet build AdvDec.MailSage.AI.Host --disable-build-servers
dotnet build AdvDec.MailSage.Tests.AI.Core --disable-build-servers
dotnet build AdvDec.MailSage.Tests.Integration --disable-build-servers
```

#### VSTO Add-in (classic csproj)

The VSTO project **cannot** be built with `dotnet build` (it requires `Microsoft.VisualStudio.Tools.Office.targets`). Always use MSBuild:

```powershell
# Convenience script
.\build-all.cmd

# Manual
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform="Any CPU"
```

### Run / Debug

1. Set `AdvDec.MailSage` as the startup project in Visual Studio.
2. Ensure `AdvDec.MailSage.AI.Host` is built first (so the EXE exists for the add-in to spawn).
3. Press **F5** — Visual Studio launches Outlook with the add-in loaded.

## Testing

### Running Tests

```powershell
# All tests at once
.\test.cmd

# SDK tests only (xUnit, .NET 8)
.\test-sdk.cmd

# VSTO tests only (MSTest, .NET Framework 4.7.2)
.\test-vsto.cmd
```

#### Manual test commands (for diagnostics)

```powershell
# SDK tests after build-sdk.cmd (bin\x64\Debug)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\x64\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\x64\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll

# SDK tests after build-all.cmd (bin\Debug)
dotnet test AdvDec.MailSage.Tests.AI.Core\bin\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll
dotnet test AdvDec.MailSage.Tests.Integration\bin\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll

# VSTO tests (only valid after build-all.cmd / MSBuild)
dotnet vstest AdvDec.MailSage.Tests\bin\Debug\net472\AdvDec.MailSage.Tests.dll
```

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
| AI.Host | `Microsoft.Extensions.Hosting` | 8.0.0 |
| AI.Host | `Microsoft.Extensions.Configuration.Json` | 8.0.0 |
| Tests.AI.Core | `xunit` | 2.6.2 |
| Tests.AI.Core | `Moq` | 4.20.69 |
| Tests.Integration | `xunit` | 2.6.2 |

> **Note:** `LLamaSharp` packages are **not yet referenced** — they will be added to `AI.Core` when the provider is implemented.

## Security Considerations

- **Pipe ACL:** Only the current interactive user can connect to the AI Host pipe.
- **API Keys:** OpenRouter keys should be stored in Windows Credential Manager or DPAPI-encrypted config, not committed to source control.
- **ClickOnce signing:** The temporary PFX (`AdvDec.MailSage_TemporaryKey.pfx`) must be replaced with a production certificate before release.
- **Models:** GGUF files are stored outside the install directory (`%LocalAppData%\AdvDec.MailSage\Models\`) to avoid bloating the installer.

## Common Pitfalls for Agents

1. **Do not** use `dotnet build` on the VSTO project — it will fail with missing `Microsoft.VisualStudio.Tools.Office.targets`.
2. **Do not** change `AdvDec.MailSage` platform to `x64` — keep it `AnyCPU`.
3. **Do not** reference `AI.Core` or `AI.Host` directly from the VSTO project — they are .NET 8 / x64. The add-in only references `Contracts` and `Ipc` (both .NET Standard 2.0).
4. When adding new files to the VSTO project, you **must** add `<Compile Include="...">` entries in the classic `.csproj` file — SDK-style auto-globbing does not apply.
5. `StreamReader` over a `NamedPipeServerStream` may throw `IOException` or `ObjectDisposedException` when the client disconnects — handle gracefully (see `JsonRpcAiServer.RunAsync`).
