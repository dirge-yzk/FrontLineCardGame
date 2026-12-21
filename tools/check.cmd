@echo off
rem Run every check before a commit: tests, game build, headless play checks. Exit code 0 = all passed.
rem   tools\check.cmd         everything
rem   tools\check.cmd core    tests only (no Godot)
setlocal
cd /d "%~dp0.."
set "GODOT=%CD%\.tools\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe"
set "LOG=%TEMP%\frontline-check-%RANDOM%.log"

echo [1/3] tests
dotnet test tests\FrontLine.Tests --nologo -v q || goto failed
if /i "%~1"=="core" goto passed

echo [2/3] game build
if not exist "%GODOT%" (
  echo Godot .NET 4.5.1 not found. See game\README.md.
  goto failed
)
dotnet build game\FrontLine.csproj --nologo -v q || goto failed

echo [3/3] play checks
set "NUGET_PACKAGES=%CD%\.tools\packages"
set "DOTNET_ROLL_FORWARD=Major"
"%GODOT%" --headless --path game -- --check-play > "%LOG%" 2>&1
findstr /c:"Play checks passed" "%LOG%" >nul
if errorlevel 1 (
  type "%LOG%"
  del "%LOG%"
  goto failed
)
del "%LOG%"

:passed
echo CHECK PASSED
exit /b 0

:failed
echo CHECK FAILED
exit /b 1
