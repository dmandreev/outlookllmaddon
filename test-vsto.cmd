@echo off
setlocal

set "CONFIG=%~1"
if "%CONFIG%"=="" set "CONFIG=Debug"

if /I not "%CONFIG%"=="Debug" if /I not "%CONFIG%"=="Release" (
    echo ERROR: Invalid configuration "%CONFIG%"
    echo Usage: test-vsto.cmd [Debug^|Release]
    echo.
    echo Default is Debug if not specified.
    exit /b 1
)

echo ============================================
echo Running VSTO tests (MSTest, .NET Framework 4.7.2) ^(%CONFIG%^)
echo ============================================
echo.
echo Note: VSTO project MUST be built with MSBuild first.
echo       dotnet build cannot compile classic .csproj VSTO.
echo.

set "VSTO_DLL=AdvDec.MailSage.Tests\bin\%CONFIG%\net472\AdvDec.MailSage.Tests.dll"

if exist "%VSTO_DLL%" (
    echo Found: %VSTO_DLL%
    dotnet vstest "%VSTO_DLL%"
) else (
    echo ERROR: VSTO test assembly not found at expected path:
    echo   %VSTO_DLL%
    echo.
    echo Run build-all.cmd %CONFIG% first. Do NOT use dotnet build for the VSTO project.
    exit /b 1
)

set "EXITCODE=%ERRORLEVEL%"

if %EXITCODE% neq 0 (
    echo.
    echo ============================================
    echo VSTO TESTS FAILED
    echo ============================================
    endlocal & exit /b %EXITCODE%
)

echo.
echo ============================================
echo VSTO TESTS PASSED (%CONFIG%)
echo ============================================
endlocal & exit /b %EXITCODE%
