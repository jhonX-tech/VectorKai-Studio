@echo off
setlocal DisableDelayedExpansion
set "failed=0"
if "%~1"=="" (
    if not exist "%~dp0VectorKai.exe" goto missing
    start "" "%~dp0VectorKai.exe"
    exit /b 0
)
if not exist "%~dp0vectorkai-cli.exe" goto missing
:next
if "%~1"=="" exit /b %failed%
if /i "%~x1"==".vkp" (
    if not exist "%~dp0VectorKai.exe" goto missing
    start "" "%~dp0VectorKai.exe" "%~f1"
) else if exist "%~dpn1.svg" (
    echo Ya existe "%~dpn1.svg". Se conserva el archivo.
) else (
    if exist "%LOCALAPPDATA%\VectorKai Studio\pausado" (
        "%~dp0vectorkai-cli.exe" "%~f1" --preset auto --editable
    ) else (
        "%~dp0vectorkai-cli.exe" "%~f1" --preset auto --editable --preferences "%LOCALAPPDATA%\VectorKai Studio\ejemplos-v1.txt"
    )
    if errorlevel 1 set "failed=1"
)
shift /1
goto next
:missing
echo Faltan los ejecutables de VectorKai. Revisa los archivos de la carpeta.
exit /b 1
