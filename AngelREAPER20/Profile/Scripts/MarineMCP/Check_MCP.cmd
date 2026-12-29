@echo off
setlocal DisableDelayedExpansion
rem Catalog only by default. Never forward demo arguments from a shortcut.
set "mode=--catalog"
if /I "%~1"=="--inspect" set "mode=--inspect"
if not exist "%~dp0.venv\Scripts\python.exe" (
    echo Run Setup_MCP.cmd first.
    if not defined MARINE_BATCH pause
    exit /b 1
)
"%~dp0.venv\Scripts\python.exe" -E -s -B -X utf8 "%~dp0probe.py" --profile "%~dp0..\.." %mode%
set "result=%errorlevel%"
if not defined MARINE_BATCH pause
exit /b %result%
