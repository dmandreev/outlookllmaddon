@echo off
setlocal

set "CONFIG=%~1"
if "%CONFIG%"=="" set "CONFIG=Debug"

if /I not "%CONFIG%"=="Debug" if /I not "%CONFIG%"=="Release" (
    echo ERROR: Invalid configuration "%CONFIG%"
    echo Usage: test-sdk.cmd [Debug^|Release]
    echo.
    echo Default is Debug if not specified.
    exit /b 1
)

echo ============================================
echo Running SDK tests (xUnit, .NET 8) ^(%CONFIG%^)
echo ============================================
echo.

:: --- Tests.AI.Core ---
set "AI_CORE_DLL=AdvDec.MailSage.Tests.AI.Core\bin\%CONFIG%\net8.0\AdvDec.MailSage.Tests.AI.Core.dll"

if exist "%AI_CORE_DLL%" (
    echo Found: %AI_CORE_DLL%
    dotnet test "%AI_CORE_DLL%" --logger "console;verbosity=detailed"
) else (
    echo ERROR: AdvDec.MailSage.Tests.AI.Core assembly not found.
    echo Expected: %AI_CORE_DLL%
    echo Run build-sdk.cmd %CONFIG% or build-all.cmd %CONFIG% first.
    exit /b 1
)

if %ERRORLEVEL% neq 0 goto :error

:: --- Tests.Integration ---
set "INTEGRATION_DLL=AdvDec.MailSage.Tests.Integration\bin\%CONFIG%\net8.0\AdvDec.MailSage.Tests.Integration.dll"

if exist "%INTEGRATION_DLL%" (
    echo Found: %INTEGRATION_DLL%
    dotnet test "%INTEGRATION_DLL%" --logger "console;verbosity=detailed"
) else (
    echo ERROR: AdvDec.MailSage.Tests.Integration assembly not found.
    echo Expected: %INTEGRATION_DLL%
    echo Run build-sdk.cmd %CONFIG% or build-all.cmd %CONFIG% first.
    exit /b 1
)

if %ERRORLEVEL% neq 0 goto :error

echo.
echo ============================================
echo SDK TESTS PASSED (%CONFIG%)
echo ============================================
goto :end

:error
echo.
echo ============================================
echo SDK TESTS FAILED
echo ============================================
set "EXITCODE=%ERRORLEVEL%"
endlocal & exit /b %EXITCODE%

:end
endlocal
