@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "metadata=%WINDIR%\System32\WinMetadata"
if /i "%~1"=="art" (
    "%compiler%" /nologo /codepage:65001 /target:exe /r:System.Drawing.dll /out:PackPress.exe PackPress.cs
    if errorlevel 1 exit /b 1
    PackPress.exe
    if errorlevel 1 exit /b 1
)
"%compiler%" /nologo /codepage:65001 /target:exe /platform:x64 /define:MAKEICON /r:System.Drawing.dll /out:MakeIcon.exe Brand.cs
if errorlevel 1 exit /b 1
MakeIcon.exe
if errorlevel 1 exit /b 1
set "target=/target:winexe @App.rsp ScrollTests.cs"
if /i "%~1"=="scroll" set "target=/target:exe /out:ScrollCheck71.exe /define:CHECKSCROLL71 /main:ScrollCheck71 ScrollCheck71.cs ScrollMovie71.cs GifExport7.cs ScrollTests.cs"
if /i "%~1"=="test" set "target=/target:exe /out:Verify.exe /define:CHECKLAYERS LayerTests.cs NativeShortcutTests86.cs SessionTests.cs RuntimeTests84.cs RuntimeTests85.cs ScrollTests.cs"
if /i "%~1"=="show" set "target=/target:exe /out:Render8.exe /main:Render8 Render8.cs Identity81.cs GifExport7.cs ScrollTests.cs"
if /i "%~1"=="sim" set "target=/target:exe /out:Simulate.exe /main:Sim3 SimulationTests.cs ResizeTests.cs ScrollTests.cs"
"%compiler%" /nologo /codepage:65001 %target% /unsafe /platform:x64 /optimize+ /warnaserror /win32icon:Quiet.ico /resource:Quiet.ico,Quiet.ico /win32manifest:Quiet.manifest /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.dll /r:System.Security.dll /r:"%metadata%\Windows.Security.winmd" /r:"%metadata%\Windows.Foundation.winmd" /r:"%metadata%\Windows.Graphics.winmd" /resource:Press.png,Press.png /resource:gag.wav,gag.wav Hotkey86.cs HotkeyTests86.cs Shortcuts86.cs Pass85.cs Lifecycle85.cs QuickBind85.cs QuickBindTests85.cs PassEditorTests85.cs Operation84.cs Health84.cs Preferences84.cs ManageTests84.cs PreferencesTests84.cs CaptureTests84.cs PressSound.cs PressLayout.cs PressActors.cs PressInk.cs PressSpeaker.cs PressTests.cs DenseTests.cs SceneTests82.cs PressDemo.cs Scenes82.cs SceneDemo82.cs FollowTests.cs Quiet.cs CowArt.cs CowStage.cs GraveArt.cs DemoScene.cs CowPreview.cs CowTests.cs HitTests.cs Brand.cs Theme.cs EmptyPane.cs Panel.cs Tray.cs TrayTests.cs Remember.cs Picker.cs IconFinder.cs IconFinderTests.cs PointLayout.cs PointLayoutTests.cs CaptureBorder.cs AvatarLibrary.cs ListArchive.cs RegionGrab.cs PhotoPicker.cs PhotoTests.cs ArchiveTests83.cs Desktop.cs Matcher.cs Practice.cs Tests.cs Stability.cs Layer.cs WindowFrames.cs Rooms.cs TitleKey.cs Manage.cs TitleTests.cs RoomTests.cs MatchTests.cs Engine.cs Tracking.cs TrackingTests.cs Geometry.cs Continuation.cs ScrollHistory.cs HandoffTests.cs EdgeScrollTests.cs ContinuationTests.cs
set "result=%errorlevel%"
if errorlevel 1 exit /b 1
popd
exit /b %result%
