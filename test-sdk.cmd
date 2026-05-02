@echo off
setlocal

echo ============================================
echo Running SDK tests (xUnit, .NET 8)
echo ============================================
echo.
echo Looking for test assemblies in both possible locations:
echo   - bin\x64\Debug\...  (after dotnet build)
echo   - bin\Debug\...     (after MSBuild /p:Platform="Any CPU")
echo.

:: --- Tests.AI.Core ---
set "AI_CORE_X64=AdvDec.MailSage.Tests.AI.Core\bin\x64\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll"
set "AI_CORE_ANY=AdvDec.MailSage.Tests.AI.Core\bin\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll"

if exist "%AI_CORE_X64%" (
    echo Found: %AI_CORE_X64%
    dotnet test "%AI_CORE_X64%" --logger "console;verbosity=detailed"
) else if exist "%AI_CORE_ANY%" (
    echo Found: %AI_CORE_ANY%
    dotnet test "%AI_CORE_ANY%" --logger "console;verbosity=detailed"
) else (
    echo ERROR: AdvDec.MailSage.Tests.AI.Core assembly not found.
    echo Run build-sdk.cmd or build-all.cmd first.
    exit /b 1
)

if %ERRORLEVEL% neq 0 goto :error

:: --- Tests.Integration ---
set "INTEGRATION_X64=AdvDec.MailSage.Tests.Integration\bin\x64\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll"
set "INTEGRATION_ANY=AdvDec.MailSage.Tests.Integration\bin\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll"

if exist "%INTEGRATION_X64%" (
    echo Found: %INTEGRATION_X64%
    dotnet test "%INTEGRATION_X64%" --logger "console;verbosity=detailed"
) else if exist "%INTEGRATION_ANY%" (
    echo Found: %INTEGRATION_ANY%
    dotnet test "%INTEGRATION_ANY%" --logger "console;verbosity=detailed"
) else (
    echo ERROR: AdvDec.MailSage.Tests.Integration assembly not found.
    echo Run build-sdk.cmd or build-all.cmd first.
    exit /b 1
)

if %ERRORLEVEL% neq 0 goto :error

echo.
echo ============================================
echo SDK TESTS PASSED
echo ============================================
goto :end

:error
echo.
echo ============================================
echo SDK TESTS FAILED
echo ============================================
exit /b %ERRORLEVEL%

:end
endlocal
