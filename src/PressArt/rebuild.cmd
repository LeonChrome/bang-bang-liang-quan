@echo off
setlocal
rem Optional art pipeline. A normal application build uses the shipped Press.png.
rem Run rebuild.cmd with Blender 5.2 on PATH or pass its absolute path as argument 1.
pushd "%~dp0" || exit /b 1
set "blender=blender.exe"
if not "%~1"=="" set "blender=%~1"
"%blender%" -b --factory-startup --disable-autoexec --python-exit-code 9 -P bell.py
if errorlevel 1 goto failed
"%blender%" -b --factory-startup --disable-autoexec --python-exit-code 9 -P bell_act.py
if errorlevel 1 goto failed
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /r:System.Drawing.dll /out:PackPress.exe ..\PackPress.cs
if errorlevel 1 goto failed
PackPress.exe frames
if errorlevel 1 goto failed
copy /Y Press.png ..\Press.png >nul
if errorlevel 1 goto failed
popd
exit /b 0
:failed
popd
exit /b 1
