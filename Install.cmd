@echo off
setlocal
set "appdir=%LOCALAPPDATA%\SteamVRAppRest"
if not exist "%appdir%" mkdir "%appdir%" || goto fail
if /i not "%~dp0SteamVRAppRest.exe"=="%appdir%\SteamVRAppRest.exe" (
  copy /y "%~dp0SteamVRAppRest.exe" "%appdir%\SteamVRAppRest.exe" >nul || goto fail
)
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v SteamVRAppRest /t REG_SZ /d "\"%appdir%\SteamVRAppRest.exe\"" /f >nul || goto fail
start "" "%appdir%\SteamVRAppRest.exe"
exit /b 0
:fail
echo Installation failed. If the app is already running, exit it from the tray and retry.
pause
exit /b 1
