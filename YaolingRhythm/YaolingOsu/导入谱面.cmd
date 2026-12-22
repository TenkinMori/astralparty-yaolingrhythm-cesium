@echo off
setlocal
chcp 65001 >nul
if "%~1"=="" (
 echo Drag an .osz or .osu file onto this script.
 pause
 exit /b 1
)
where py >nul 2>&1
if errorlevel 1 (
 python -X utf8 "%~dp0import_osu.py" %*
) else (
 py -3 -X utf8 "%~dp0import_osu.py" %*
)
pause
