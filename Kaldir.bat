@echo off
set "DEST=C:\taskybydannoglobal"
choice /c EH /m "Tasky kaldirilsin mi (E=evet, H=hayir)"
if errorlevel 2 exit /b 0
if exist "%DEST%\Tasky.exe" "%DEST%\Tasky.exe" --stop
timeout /t 3 /nobreak >nul
if exist "%DEST%\Tasky.exe" "%DEST%\Tasky.exe" --restore
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v Tasky /f >nul 2>&1
rmdir /s /q "%APPDATA%\Tasky" 2>nul
rmdir /s /q "%TEMP%\tasky_update" 2>nul
echo Tasky kaldirildi.
pause
cd /d "%TEMP%" & rmdir /s /q "%DEST%"
