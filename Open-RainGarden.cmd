@echo off
setlocal
set "UNITY=%UNITY_EXE%"
if not defined UNITY if exist "E:\unity6\Editor\Unity.exe" set "UNITY=E:\unity6\Editor\Unity.exe"
if not defined UNITY set "UNITY=%ProgramFiles%\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo Open this folder with Unity 6000.6.12f1 through Unity Hub.
  pause
  exit /b 1
)
start "" "%UNITY%" -projectPath "%~dp0." -executeMethod Ningbo.Rain.Editor.Exhibition.Open
endlocal
