@echo off
rem Full build playthrough (~29 min, headless). CSV -> Acceptance_20261202\logs, log -> _simshots\autoplay_r182.log
cd /d "%~dp0.."
"Builds\Windows\第十一日.exe" -batchmode -nographics -autoplay -autostrategy defense -autorun _r182 -logFile _simshots\autoplay_r182.log
echo.
echo Exit code: %ERRORLEVEL%
pause
