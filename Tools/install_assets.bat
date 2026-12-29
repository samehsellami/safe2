@echo off
rem Installation complète en ligne de commande (copie, import, génération des scènes).
rem Adaptez UNITY au chemin de votre éditeur Unity 6000.6.
set UNITY="C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"
set PROJECT=%~dp0..
%UNITY% -batchmode -quit -projectPath "%PROJECT%" -executeMethod SafeGestures.Editor.SetupPipeline.InstallAllBatch -sourceRoot "C:\Users\sameh\Downloads\Nouveau dossier (39)" -logFile "%PROJECT%\Logs\install.log"
echo Code de sortie : %ERRORLEVEL% (rapport : Logs\SafeGesturesSetup.md)
