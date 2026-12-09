@echo off
cd /d "%~dp0"
ipconfig
LightLimitServer.exe --bind 0.0.0.0
pause
