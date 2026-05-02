@echo off
setlocal

echo ============================================
echo Running ALL tests
echo ============================================
echo.

call test-sdk.cmd
if %ERRORLEVEL% neq 0 exit /b %ERRORLEVEL%

echo.

call test-vsto.cmd
if %ERRORLEVEL% neq 0 exit /b %ERRORLEVEL%

echo.
echo ============================================
echo ALL TESTS PASSED
echo ============================================
endlocal
