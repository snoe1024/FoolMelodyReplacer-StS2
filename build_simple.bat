@echo off
cd /d "%~dp0"
dotnet build FoolMelodyReplacer.sln %*
set "buildExit=%ERRORLEVEL%"
pause
exit /b %buildExit%
