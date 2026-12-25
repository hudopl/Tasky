@echo off
setlocal
cd /d "%~dp0"
set "DEST=C:\taskybydannoglobal"
set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"

echo Tasky sunlari yapacak:
echo  - %DEST% klasorune kurulacak
echo  - Windows acilisina eklenecek
echo  - Calisirken Windows taskbar'ini gizleyecek ve Win tusunu kullanacak
choice /c EH /m "Devam edilsin mi (E=evet, H=hayir)"
if errorlevel 2 exit /b 0

if not exist "%DEST%" mkdir "%DEST%"
if not exist "%DEST%" goto yetki

set "NEW=%TEMP%\tasky_update"
if not exist "%NEW%" mkdir "%NEW%"
"%FW%\csc.exe" /nologo /target:winexe /codepage:65001 /out:"%NEW%\Tasky.exe" /lib:"%FW%","%FW%\WPF" /r:System.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Management.dll /r:System.Xaml.dll /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll src\*.cs
if errorlevel 1 goto hata

if /i "%~dp0"=="%DEST%\" goto kur
xcopy /y /i /q src "%DEST%\src" >nul
copy /y Kur.bat "%DEST%" >nul
copy /y Stop-Tasky.bat "%DEST%" >nul
copy /y Kaldir.bat "%DEST%" >nul
copy /y OKUBENI.txt "%DEST%" >nul

:kur
rem Bilgisayar acilinca otomatik baslat
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v Tasky /t REG_SZ /d "\"%DEST%\Tasky.exe\"" /f >nul
if errorlevel 1 echo Uyari: otomatik baslatma eklenemedi (antivirus engellemis olabilir).

rem Eski surum varsa: animasyonlu guncelleme
if exist "%DEST%\Tasky.exe" goto guncelle
if exist "%~dp0Tasky.exe" "%~dp0Tasky.exe" --stop
timeout /t 2 /nobreak >nul
copy /y "%NEW%\Tasky.exe" "%DEST%\Tasky.exe" >nul
if errorlevel 1 goto hata
start "" "%DEST%\Tasky.exe"
echo Tasky kuruldu: %DEST%
pause
exit /b 0

:guncelle
start "" "%NEW%\Tasky.exe" --update "%DEST%"
exit /b 0

:yetki
echo %DEST% olusturulamadi. Kur.bat'a sag tikla, "Yonetici olarak calistir" sec.
pause
exit /b 1

:hata
echo.
echo Kurulum basarisiz. Bu penceredeki hatayi kopyalayip Claude'a gonder.
pause
exit /b 1
