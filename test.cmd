@echo off
setlocal

set "CONFIG=%~1"
if "%CONFIG%"=="" set "CONFIG=Debug"

if /I not "%CONFIG%"=="Debug" if /I not "%CONFIG%"=="Release" (
    echo ERROR: Invalid configuration "%CONFIG%"
    echo Usage: test.cmd [Debug^|Release]
    echo.
    echo Default is Debug if not specified.
    exit /b 1
)

echo ============================================
echo Running ALL tests ^(%CONFIG%^)
echo ============================================
echo.

call test-sdk.cmd %CONFIG%
if %ERRORLEVEL% neq 0 exit /b %ERRORLEVEL%

echo.

call test-vsto.cmd %CONFIG%
if %ERRORLEVEL% neq 0 exit /b %ERRORLEVEL%

echo.
echo ============================================
echo ALL TESTS PASSED (%CONFIG%)
echo ============================================
endlocal
