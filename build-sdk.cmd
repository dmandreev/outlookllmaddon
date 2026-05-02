@echo off
setlocal

echo ============================================
echo Building SDK-style projects
echo ============================================
echo.
echo Note: all SDK projects use AnyCPU; output goes to bin\Debug\...
echo --disable-build-servers prevents VBCSCompiler.exe file locks.
echo.

echo [1/6] Contracts (netstandard2.0)...
dotnet build AdvDec.MailSage.Contracts --disable-build-servers --property:Platform=AnyCPU
if %ERRORLEVEL% neq 0 goto :error

echo [2/6] IPC (netstandard2.0)...
dotnet build AdvDec.MailSage.Ipc --disable-build-servers --property:Platform=AnyCPU
if %ERRORLEVEL% neq 0 goto :error

echo [3/6] AI.Core (net8.0)...
dotnet build AdvDec.MailSage.AI.Core --disable-build-servers --property:Platform=AnyCPU
if %ERRORLEVEL% neq 0 goto :error

echo [4/6] AI.Host (net8.0, win-x64)...
dotnet build AdvDec.MailSage.AI.Host --disable-build-servers --property:Platform=AnyCPU
if %ERRORLEVEL% neq 0 goto :error

echo [5/6] Tests.AI.Core (xUnit, net8.0)...
dotnet build AdvDec.MailSage.Tests.AI.Core --disable-build-servers --property:Platform=AnyCPU
if %ERRORLEVEL% neq 0 goto :error

echo [6/6] Tests.Integration (xUnit, net8.0)...
dotnet build AdvDec.MailSage.Tests.Integration --disable-build-servers --property:Platform=AnyCPU
if %ERRORLEVEL% neq 0 goto :error

echo.
echo ============================================
echo SDK BUILD SUCCEEDED
echo ============================================
goto :end

:error
echo.
echo ============================================
echo SDK BUILD FAILED
echo ============================================
exit /b %ERRORLEVEL%

:end
endlocal
