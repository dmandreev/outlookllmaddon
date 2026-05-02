@echo off
setlocal

echo ============================================
echo Running SDK tests (xUnit, .NET 8)
echo ============================================
echo.

:: --- Tests.AI.Core ---
set "AI_CORE_DLL=AdvDec.MailSage.Tests.AI.Core\bin\Debug\net8.0\AdvDec.MailSage.Tests.AI.Core.dll"

if exist "%AI_CORE_DLL%" (
    echo Found: %AI_CORE_DLL%
    dotnet test "%AI_CORE_DLL%" --logger "console;verbosity=detailed"
) else (
    echo ERROR: AdvDec.MailSage.Tests.AI.Core assembly not found.
    echo Run build-sdk.cmd or build-all.cmd first.
    exit /b 1
)

if %ERRORLEVEL% neq 0 goto :error

:: --- Tests.Integration ---
set "INTEGRATION_DLL=AdvDec.MailSage.Tests.Integration\bin\Debug\net8.0\AdvDec.MailSage.Tests.Integration.dll"

if exist "%INTEGRATION_DLL%" (
    echo Found: %INTEGRATION_DLL%
    dotnet test "%INTEGRATION_DLL%" --logger "console;verbosity=detailed"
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
