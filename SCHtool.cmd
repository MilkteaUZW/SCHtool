@echo off
if exist "%~dp0dist-2.8\SCHtool.exe" (
    start "" "%~dp0dist-2.8\SCHtool.exe" %*
    exit /b
)
start "" "%~dp0dist\SCHtool.exe" %*
