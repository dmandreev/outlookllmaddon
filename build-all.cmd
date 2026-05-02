@echo off
setlocal

echo ============================================
echo Building full solution (MSBuild)
echo ============================================
echo.
echo This is the ONLY way to build the VSTO Add-in.
echo dotnet build does NOT work for classic .csproj VSTO projects.
echo.
echo Platform: Any CPU (VSTO must stay AnyCPU to work in 32-bit Office)
echo Output:    bin\Debug\... (no x64 subfolder for MSBuild/AnyCPU)
echo.

msbuild AdvDec.MailSage.sln -restore /p:Configuration=Debug /p:Platform="Any CPU" /v:minimal

if %ERRORLEVEL% neq 0 (
    echo.
    echo ============================================
    echo BUILD FAILED
    echo ============================================
    exit /b %ERRORLEVEL%
)

echo.
echo ============================================
echo BUILD SUCCEEDED
echo ============================================
endlocal
