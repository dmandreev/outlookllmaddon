@echo off
setlocal

echo ============================================
echo  Unregistering AdvDec.MailSage Outlook add-in
echo ============================================
echo.

set "scriptDir=%~dp0"
set "psScript=%scriptDir%unregister_mailsage.ps1"

if not exist "%psScript%" (
    echo ERROR: unregister_mailsage.ps1 not found in %scriptDir%
    pause
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%psScript%"

echo.
pause
