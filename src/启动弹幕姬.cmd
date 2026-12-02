@echo off
chcp 65001 >nul
if not exist "%~dp0DanmakuOverlay.exe" (
    echo 找不到 DanmakuOverlay.exe，请保持启动器与程序文件在同一目录。
    pause
    exit /b 1
)
start "" "%~dp0DanmakuOverlay.exe"
