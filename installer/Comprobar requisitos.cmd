@echo off
rem Lanza el comprobador de requisitos que esta junto a este archivo.
rem -ExecutionPolicy Bypass vale solo para esta ejecucion: asi funciona aunque Windows bloquee scripts.
rem %~dp0 ya termina en barra invertida y va entre comillas por si la ruta tiene espacios.
if not exist "%~dp0ComprobarRequisitos.ps1" (
    echo No se encuentra ComprobarRequisitos.ps1 junto a este archivo.
    echo Extrae TODA la carpeta del zip antes de abrir este archivo.
    echo.
    pause
    exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0ComprobarRequisitos.ps1" %*
set "CODIGO=%ERRORLEVEL%"
echo.
pause
exit /b %CODIGO%
