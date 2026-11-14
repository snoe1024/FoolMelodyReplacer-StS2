@echo off
cd /d "%~dp0"
dotnet publish FoolMelodyReplacer.sln -c ExportRelease -p:Optimize=true %*
set "buildExit=%ERRORLEVEL%"
pause
exit /b %buildExit%
