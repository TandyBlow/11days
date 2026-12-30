@echo off
chcp 936 >nul
cd /d "%~dp0"
if not exist "C:\11days_R1236\Windows_Unity6\第十一日.exe" (
  echo 找不到构建: C:\11days_R1236\Windows_Unity6
  pause
  exit /b 1
)
call "C:\11days_R1236\Windows_Unity6\05_密集街区与状态图标_R1236.bat" %*
