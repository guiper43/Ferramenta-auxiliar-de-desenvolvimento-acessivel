@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0atualizar.ps1" %*
set codigo=%ERRORLEVEL%
if "%~1"=="" pause
exit /b %codigo%
