@echo off
setlocal
cd /d "%~dp0"
set "UNITY=%UNITY_EXE%"
if not defined UNITY if exist "E:\unity6\Editor\Unity.exe" set "UNITY=E:\unity6\Editor\Unity.exe"
if not defined UNITY set "UNITY=%ProgramFiles%\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo Unity 6000.6.12f1 not found at "%UNITY%".
  exit /b 1
)
if not exist work\Review mkdir work\Review
if not exist work\CheckTemp mkdir work\CheckTemp
set "TEMP=%CD%\work\CheckTemp"
set "TMP=%TEMP%"
set "TMPDIR=%TEMP%"
set "LOG=%CD%\work\Review\GardenPlay.log"
echo Running the RainGarden play checks with graphics and audio...
"%UNITY%" -batchmode -projectPath "%CD%" -executeMethod Ningbo.Rain.Editor.PreviewChecks.RunPlay -logFile "%LOG%"
if errorlevel 1 goto failed
findstr /c:"GARDEN_PASS" "%LOG%" >nul || goto failed
for %%M in (STEM_PCM_PASS STEM_SYNC_PASS STEM_WRAP_PASS MUSIC_PASS ORIGINAL_PASS MIXER_SYNC REEL_PASS EXPLORE_PASS CONCERT_PLANTS_PASS PIPE_REPLAY_PASS) do findstr /c:"%%M " "%LOG%" >nul || goto failed
for %%F in (A0 ALeafTurn ALeafDrop ATitle ALeafSecond AStringDrag ARecoil AWeave AHarpGuide AHarpWind B0 BLift1 BBloom1 BLift2 BBloom2 BLift3 BBloom3 BLift4 BBloom4 BLift5 BBloom5 BLift6 BBloom6 BFlowerSea BWindWave C0 CLightBug CDodge CCentral CSides CArc CChase CResume CLaunch CReverse CFill CCocoon DRainbowRise DInvitation DLift DRibbonSpin DDome DPetalSky DReverence DReturn End EnsembleA EnsembleB) do (
  findstr /c:"SHOT %%F " "%LOG%" >nul || goto failed
  if not exist "work\Review\%%F.jpg" goto failed
)
for %%F in (Transition-Aria Finale-Aria) do if not exist "work\Review\%%F.wav" goto failed
if /i not "%~1"=="full" if /i not "%~1"=="quest" goto done
call :review QuestPointerReview SPATIAL_PASS
if errorlevel 1 goto failed
findstr /c:"XR_ARC_PASS " "%LOG%" >nul || goto failed
for %%F in (XR-Shortcut XR-Overlap XR-Arc) do if not exist "work\Review\%%F.jpg" goto failed
findstr /c:"VR_COPY_PASS " "%LOG%" >nul || goto failed
findstr /c:"UI_PLATE_PASS " "%LOG%" >nul || goto failed
findstr /c:"VR_DISPLAY_PASS " "%LOG%" >nul || goto failed
for %%G in (GardenSans GardenSerif) do findstr /c:"GLYPHS_PASS %%G " "%LOG%" >nul || goto failed
call :review SylphMotionReview COSTUME_PASS
if errorlevel 1 goto failed
findstr /c:"MOTION_AUDIT" "%LOG%" >nul || goto failed
findstr /c:"DANCE_SYNC_PASS " "%LOG%" >nul || goto failed
call :review QuestArtReview ART_PASS -quit
if errorlevel 1 goto failed
call :review GardenCostReview GARDEN_BENCH_PASS
if errorlevel 1 goto failed
findstr /c:"CONCERT_GC_PASS " "%LOG%" >nul || goto failed
if /i "%~1"=="quest" (
  call :apk
  if errorlevel 1 goto failed
)
:done
echo Requested checks passed. See work\Review for the logs.
exit /b 0
:review
set "LOG=%CD%\work\Review\%~1.log"
echo Running %~1 ...
"%UNITY%" -batchmode %~3 -projectPath "%CD%" -executeMethod Ningbo.Rain.Editor.%~1.Run -logFile "%LOG%"
if errorlevel 1 exit /b 1
findstr /c:"%~2" "%LOG%" >nul || exit /b 1
exit /b 0
:apk
set "LOG=%CD%\work\Review\QuestBuild.log"
"%UNITY%" -batchmode -quit -projectPath "%CD%" -buildTarget Android -executeMethod Ningbo.Rain.Editor.QuestGardenBuild.Build -logFile "%LOG%"
if errorlevel 1 exit /b 1
findstr /c:"QUEST_BUILD Succeeded errors=0" "%LOG%" >nul || exit /b 1
for %%I in ("%UNITY%") do set "ANDROID=%%~dpIData\PlaybackEngines\AndroidPlayer"
set "LOG=%CD%\work\Review\Signature.log"
"%ANDROID%\OpenJDK\bin\java.exe" -jar "%ANDROID%\SDK\build-tools\36.0.0\lib\apksigner.jar" verify --verbose --print-certs "Builds\Quest3\AfterRain-Quest3.apk" >"%LOG%" 2>&1
if errorlevel 1 exit /b 1
findstr /c:"Verified using v2 scheme (APK Signature Scheme v2): true" "%LOG%" >nul || exit /b 1
echo QUEST_SIGNATURE_PASS
"%ANDROID%\SDK\build-tools\36.0.0\zipalign.exe" -c 4 "Builds\Quest3\AfterRain-Quest3.apk" >>"%LOG%" 2>&1
if errorlevel 1 exit /b 1
echo ZIPALIGN_PASS>>"%LOG%"
echo ZIPALIGN_PASS
exit /b 0
:failed
echo Check that this project is closed and Unity Hub has an active license.
echo See "%LOG%" for details.
exit /b 1
