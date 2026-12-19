@echo off
rem 人に渡す形（Windows 用）に書き出す。出力は ..\.tools\dist\FrontLine\FrontLine.exe
rem 書き出し用テンプレート（Windows 用）は ..\.tools\Godot_v4.5.1-stable_mono_win64\editor_data\export_templates\4.5.1.stable.mono に置く
setlocal
cd /d "%~dp0"
set "ENGINE=%~dp0..\.tools\Godot_v4.5.1-stable_mono_win64"
set "GODOT=%ENGINE%\Godot_v4.5.1-stable_mono_win64_console.exe"
set "NUGET_PACKAGES=%~dp0..\.tools\packages"
set "DOTNET_ROLL_FORWARD=Major"
if not exist "..\.tools\dist\FrontLine" mkdir "..\.tools\dist\FrontLine"
"%GODOT%" --headless --path . --export-release "Windows Desktop"
