@echo off
setlocal
cd /d "%~dp0"
set "ENGINE=%~dp0..\.tools\Godot_v4.5.1-stable_mono_win64"
set "GODOT=%ENGINE%\Godot_v4.5.1-stable_mono_win64.exe"
set "NUGET_PACKAGES=%~dp0..\.tools\packages"
set "DOTNET_ROLL_FORWARD=Major"
if not exist "%GODOT%" (
  echo Godot .NET 4.5.1 not found. See game\README.md.
  pause
  exit /b 1
)
dotnet build FrontLine.csproj --source "%ENGINE%\GodotSharp\Tools\nupkgs" -p:RestoreFallbackFolders="%USERPROFILE%\.nuget\packages" -p:NuGetAudit=false
if errorlevel 1 (
  pause
  exit /b 1
)
if not exist ".godot\imported\cards-26.png-*.ctex" start "" /wait "%GODOT%" --headless --path . --import
start "" "%GODOT%" --path . %*
