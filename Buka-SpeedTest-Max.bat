@echo off
cd /d "%~dp0"
start "" /MIN powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0SpeedTestMax.ps1"
