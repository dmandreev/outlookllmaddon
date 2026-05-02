@echo off
echo Cleaning build artifacts...

:: Remove all bin/ and obj/ folders recursively
for /d /r . %%d in (bin obj) do @if exist "%%d" rd /s /q "%%d"

:: Remove lscache files
for /r . %%f in (*.lscache) do @if exist "%%f" del /q "%%f"

:: Remove TestResults folder
if exist TestResults rd /s /q TestResults

:: Remove .vs folder (optional, Visual Studio user settings)
if exist .vs rd /s /q .vs

echo Clean complete.
