@echo off
setlocal
if "%~1"=="" (
    if not exist "%~dp0VectorKai.exe" goto missing
    start "" "%~dp0VectorKai.exe"
    exit /b 0
)
if not exist "%~dp0vectorkai-cli.exe" goto missing
:next
if "%~1"=="" exit /b 0
if /i "%~x1"==".vkp" (
    if not exist "%~dp0VectorKai.exe" goto missing
    start "" "%~dp0VectorKai.exe" "%~f1"
) else if exist "%~dpn1.svg" (
    echo Ya existe "%~dpn1.svg". Se conserva el archivo.
) else (
    if exist "%LOCALAPPDATA%\VectorKai Studio\pausado" (
        "%~dp0vectorkai-cli.exe" "%~f1" "%~dpn1.svg" --preset auto --editable
    ) else (
        "%~dp0vectorkai-cli.exe" "%~f1" "%~dpn1.svg" --preset auto --editable --preferences "%LOCALAPPDATA%\VectorKai Studio\ejemplos-v1.txt"
    )
    if errorlevel 1 pause
)
shift
goto next
:missing
echo Faltan los ejecutables de VectorKai. Consulta README.md.
pause
exit /b 1
