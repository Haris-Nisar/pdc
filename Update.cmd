@echo off
cd /d "%~dp0"
git pull --ff-only || (echo Update failed. Local edits were preserved. & pause & exit /b 1)
call Run.cmd
