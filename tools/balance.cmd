@echo off
rem Measure card balance (about 5 minutes) and write results\balance-*\card_lens_N.md and .json.
rem Runs from its own copy, so the source can be edited and rebuilt while it runs.
rem   tools\balance.cmd [out.md] [games=200000] [previous.json]
setlocal
cd /d "%~dp0.."
set "RUN=%CD%\.tools\sim\run-%RANDOM%%RANDOM%"
dotnet build src\FrontLine.Sim -c Release --nologo -v q || exit /b 1
xcopy /e /i /q /y src\FrontLine.Sim\bin\Release\net10.0 "%RUN%" >nul || exit /b 1
"%RUN%\FrontLine.Sim.exe" balance %*
set "CODE=%ERRORLEVEL%"
rmdir /s /q "%RUN%"
exit /b %CODE%
