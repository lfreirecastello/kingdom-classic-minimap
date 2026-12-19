@echo off
setlocal
set "GAME=%~1"
if defined GAME goto run
set "GAME=%ProgramFiles(x86)%\Steam\steamapps\common\Kingdom"
echo Close Kingdom Classic before uninstalling.
echo Enter the Kingdom game folder, or press Enter to use:
echo %GAME%
set /p "GAME=Game folder: "
:run
"%~dp0ClassicMinimapInstaller.exe" uninstall "%GAME%"
set "RESULT=%ERRORLEVEL%"
pause
exit /b %RESULT%
