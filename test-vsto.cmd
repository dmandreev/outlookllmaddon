@echo off
setlocal

echo ============================================
echo Running VSTO tests (MSTest, .NET Framework 4.7.2)
echo ============================================
echo.
echo Note: VSTO project MUST be built with MSBuild first.
echo       dotnet build cannot compile classic .csproj VSTO.
echo.

set "VSTO_DLL=AdvDec.MailSage.Tests\bin\Debug\net472\AdvDec.MailSage.Tests.dll"

if exist "%VSTO_DLL%" (
    echo Found: %VSTO_DLL%
    dotnet vstest "%VSTO_DLL%"
) else (
    echo ERROR: VSTO test assembly not found at expected path:
    echo   %VSTO_DLL%
    echo.
    echo Run build-all.cmd first. Do NOT use dotnet build for the VSTO project.
    exit /b 1
)

if %ERRORLEVEL% neq 0 (
    echo.
    echo ============================================
    echo VSTO TESTS FAILED
    echo ============================================
    exit /b %ERRORLEVEL%
)

echo.
echo ============================================
echo VSTO TESTS PASSED
echo ============================================
endlocal
