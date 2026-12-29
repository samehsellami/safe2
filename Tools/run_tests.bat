@echo off
rem Exécute les tests EditMode puis PlayMode et écrit les résultats NUnit XML dans Logs\.
set UNITY="C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"
set PROJECT=%~dp0..
%UNITY% -batchmode -projectPath "%PROJECT%" -runTests -testPlatform EditMode -testResults "%PROJECT%\Logs\tests-editmode.xml" -logFile "%PROJECT%\Logs\tests-editmode.log"
%UNITY% -batchmode -projectPath "%PROJECT%" -runTests -testPlatform PlayMode -testResults "%PROJECT%\Logs\tests-playmode.xml" -logFile "%PROJECT%\Logs\tests-playmode.log"
