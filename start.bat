@echo off
title Windows Deep Uninstaller
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0cleaner.ps1"
if %errorlevel% neq 0 (
    echo.
    pause
)
