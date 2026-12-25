@echo off
rem Opens two copies of Aimless Mech side by side to try online rooms on one PC.
rem Arguments are passed on, for example: test-online-windows.bat -Mode web
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0test-online-windows.ps1" %*
if errorlevel 1 pause
