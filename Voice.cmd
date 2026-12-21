@echo off
setlocal
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0Setup.ps1" -Mode Voice
if errorlevel 1 echo Setup failed. Please see the message above.
pause
