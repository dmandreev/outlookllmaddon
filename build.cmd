@echo off
setlocal

set "CONFIG=%~1"
if "%CONFIG%"=="" set "CONFIG=Debug"

if /I not "%CONFIG%"=="Debug" if /I not "%CONFIG%"=="Release" (
    echo ERROR: Invalid configuration "%CONFIG%"
    echo Usage: build.cmd [Debug^|Release]
    echo.
    echo Default is Debug if not specified.
    exit /b 1
)

echo Building AdvDec.MailSage solution ^(%CONFIG%^)...
msbuild AdvDec.MailSage.sln -restore /p:Configuration=%CONFIG% /p:Platform="Any CPU" /v:minimal

set "EXITCODE=%ERRORLEVEL%"

if %EXITCODE% neq 0 (
    echo.
    echo BUILD FAILED
    exit /b %EXITCODE%
)

echo.
echo BUILD SUCCEEDED (%CONFIG%)
endlocal & exit /b %EXITCODE%
