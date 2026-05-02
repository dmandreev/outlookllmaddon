@echo off
setlocal

echo ============================================
echo  Registering AdvDec.MailSage Outlook add-in
echo ============================================
echo.

set "scriptDir=%~dp0"
set "psScript=%scriptDir%register_mailsage.ps1"

if not exist "%psScript%" (
    echo ERROR: register_mailsage.ps1 not found in %scriptDir%
    pause
    exit /b 1
)

set "config=%~1"
if "%config%"=="" set "config=Debug"

powershell -NoProfile -ExecutionPolicy Bypass -File "%psScript%" "%config%"

echo.
pause
