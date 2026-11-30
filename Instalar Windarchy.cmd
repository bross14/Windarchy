@echo off
rem Instalador de Windarchy: doble clic en este archivo.
rem Ejecuta Windarchy.ps1 (en esta misma carpeta) sin cambiar la directiva de ejecucion del sistema.
title Instalar Windarchy
cd /d "%~dp0"
echo.
echo   Windarchy - escritorio en mosaico para Windows
echo   ----------------------------------------------
echo   Se va a instalar Windarchy para tu usuario. Mas adelante Windows
echo   pedira permiso (UAC) una vez para el modo accesibilidad.
echo   Para deshacerlo: %%LOCALAPPDATA%%\Mosaico\restaurar.ps1
echo.
pause
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Windarchy.ps1" %*
echo.
pause
