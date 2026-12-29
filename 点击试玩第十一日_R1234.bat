@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "EXE=%~dp0Builds\Windows_Unity6\第十一日.exe"
if not exist "%EXE%" (
  echo 找不到 Builds\Windows_Unity6\第十一日.exe
  pause
  exit /b 1
)
call "%~dp0Builds\Windows_Unity6\00_全新开始_R1234.bat" %*
