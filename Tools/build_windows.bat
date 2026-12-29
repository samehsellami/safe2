@echo off
rem Build Windows x64 (S00_Boot en premier, 1920x1080 fenêtré).
set UNITY="C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"
set PROJECT=%~dp0..
%UNITY% -batchmode -quit -projectPath "%PROJECT%" -executeMethod SafeGestures.Editor.BuildScript.BuildWindows -buildOutput "%PROJECT%\Builds\Windows" -logFile "%PROJECT%\Logs\build.log"
echo Code de sortie : %ERRORLEVEL% (journal : Logs\build.log)
