@echo off
cd /d "%~dp0"
title BoardRGB - Kaynak Koddan Derle ve Ac
powershell -NoProfile -ExecutionPolicy Bypass -File ".\run.ps1"
if errorlevel 1 (
    echo.
    echo Derleme sirasinda bir hata olustu.
    pause
)
