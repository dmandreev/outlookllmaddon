@echo off
setlocal

set "CONFIG=%~1"
if "%CONFIG%"=="" set "CONFIG=Debug"

if /I not "%CONFIG%"=="Debug" if /I not "%CONFIG%"=="Release" (
    echo ERROR: Invalid configuration "%CONFIG%"
    echo Usage: build-all.cmd [Debug^|Release]
    echo.
    echo Default is Debug if not specified.
    exit /b 1
)

echo ============================================
echo Building full solution (MSBuild) ^(%CONFIG%^)
echo ============================================
echo.
echo This is the ONLY way to build the VSTO Add-in.
echo dotnet build does NOT work for classic .csproj VSTO projects.
echo.
echo Platform: Any CPU (VSTO must stay AnyCPU to work in 32-bit Office)
echo Output:    bin\%CONFIG%\... (no x64 subfolder for MSBuild/AnyCPU)
echo.

msbuild AdvDec.MailSage.sln -restore /p:Configuration=%CONFIG% /p:Platform="Any CPU" /v:minimal

set "EXITCODE=%ERRORLEVEL%"

if %EXITCODE% neq 0 (
    echo.
    echo ============================================
    echo BUILD FAILED
    echo ============================================
    endlocal & exit /b %EXITCODE%
)

echo.
echo ============================================
echo BUILD SUCCEEDED (%CONFIG%)
echo ============================================
endlocal & exit /b %EXITCODE%
