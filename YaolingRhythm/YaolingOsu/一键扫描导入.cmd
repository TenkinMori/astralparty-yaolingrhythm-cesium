@echo off
setlocal
chcp 65001 >nul
where py >nul 2>&1
if errorlevel 1 (
 python -X utf8 "%~dp0auto_import.py"  %*
) else (
 py -3 -X utf8 "%~dp0auto_import.py"  %*
)
pause
