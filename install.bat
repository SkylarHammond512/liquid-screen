@echo off
setlocal
title Liquid Screen setup
echo.
echo  Installing Liquid Screen...
if not exist "%~dp0src\App.cs" (
  echo  Could not find the src folder next to this file.
  echo  If you downloaded a zip, extract all of it first, then run install.bat again.
  pause
  exit /b 1
)
set "DIR=%LOCALAPPDATA%\LiquidScreen"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo  Could not find the .NET Framework 4 compiler that normally ships with Windows.
  pause
  exit /b 1
)
if not exist "%DIR%" mkdir "%DIR%"
if exist "%DIR%\LiquidScreen.exe" echo  Replacing the old version. Your saved box is kept.
set TRIES=0
:remove
taskkill /f /im LiquidScreen.exe >nul 2>nul
taskkill /f /im ScreenFence.exe >nul 2>nul
ping -n 2 127.0.0.1 >nul
if exist "%DIR%\LiquidScreen.exe" del /f /q "%DIR%\LiquidScreen.exe" >nul 2>nul
set /a TRIES+=1
if exist "%DIR%\LiquidScreen.exe" if %TRIES% LSS 6 goto remove
rem Move over from the old name, ScreenFence: keep the saved box, remove the old copy.
set "OLD=%LOCALAPPDATA%\ScreenFence"
if exist "%OLD%\config.txt" if not exist "%DIR%\config.txt" copy /y "%OLD%\config.txt" "%DIR%\config.txt" >nul
if exist "%DIR%\config.txt" if exist "%OLD%\config.txt" del /q "%OLD%\config.txt"
if exist "%OLD%\ScreenFence.exe" del /f /q "%OLD%\ScreenFence.exe" >nul 2>nul
if exist "%OLD%" rd "%OLD%" >nul 2>nul
"%CSC%" /nologo /optimize /target:winexe /out:"%DIR%\LiquidScreen.exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0src\*.cs"
if errorlevel 1 (
  echo.
  echo  Build failed. The text above says why.
  pause
  exit /b 1
)
start "" "%DIR%\LiquidScreen.exe"
echo  Done. If this is your first install, draw a box over the good part of the
echo  broken screen, then press Enter. Otherwise your saved box is still in use.
ping -n 5 127.0.0.1 >nul
exit /b 0
