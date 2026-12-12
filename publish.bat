@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1

set "ARTIFACTS=%CD%\artifacts"
set "OUTPUT=%ARTIFACTS%\win-x64"
set "STAGE=%ARTIFACTS%\.publish-%RANDOM%-%RANDOM%"
if exist "%STAGE%" goto :failed
mkdir "%STAGE%" || goto :failed
set "OWN_STAGE=1"

set "PUBLISH_OPTIONS=-c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -p:PublishTrimmed=false -p:DebugType=None -p:ClipboardNarratorCompactPublish=true"

dotnet publish "ClipboardNarrator.WinForms\ClipboardNarrator.WinForms.csproj" %PUBLISH_OPTIONS% -o "%STAGE%\desktop"
if errorlevel 1 goto :failed

dotnet publish "ClipboardNarrator.Console\ClipboardNarrator.Console.csproj" %PUBLISH_OPTIONS% -o "%STAGE%\console"
if errorlevel 1 goto :failed

rem Both launchers use the same runtime and ClipboardNarrator.Core.dll.
for %%F in (exe dll deps.json runtimeconfig.json) do (
    copy /b /y "%STAGE%\console\ClipboardNarrator.Console.%%F" "%STAGE%\desktop\ClipboardNarrator.Console.%%F" >nul
    if errorlevel 1 goto :failed
)

if exist "%OUTPUT%" (
    move "%OUTPUT%" "%STAGE%\previous" >nul
    if errorlevel 1 goto :failed
)

move "%STAGE%\desktop" "%OUTPUT%" >nul
if errorlevel 1 goto :restore_previous

rmdir /s /q "%STAGE%"
echo Published both Windows x64 apps to "%OUTPUT%".
popd
exit /b 0

:restore_previous
if not exist "%STAGE%\previous" goto :failed
move "%STAGE%\previous" "%OUTPUT%" >nul
if not errorlevel 1 goto :failed
echo Previous publish is available at "%STAGE%\previous".
popd
exit /b 1

:failed
if defined OWN_STAGE rmdir /s /q "%STAGE%"
echo Publish failed. See the messages above.
popd
exit /b 1
