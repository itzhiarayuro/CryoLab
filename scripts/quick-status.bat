@echo off
set "cli=%~dp0CryoCore.exe"
if not exist "%cli%" set "cli=C:\CryoLab\Omni\CryoCore.exe"
"%cli%" --status
pause
