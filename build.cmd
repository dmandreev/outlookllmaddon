@echo off
setlocal

echo Building AdvDec.MailSage solution...
msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform="Any CPU" /v:minimal

if %ERRORLEVEL% neq 0 (
    echo.
    echo BUILD FAILED
    exit /b %ERRORLEVEL%
)

echo.
echo BUILD SUCCEEDED
endlocal
