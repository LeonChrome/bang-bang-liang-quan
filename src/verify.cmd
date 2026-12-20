@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "runtime=/layers"
if /i "%~1"=="soak" set "runtime=/soak"
call build.cmd || goto :failed
call build.cmd test || goto :failed
Verify.exe /selftest || goto :failed
Verify.exe %runtime% || goto :failed
call build.cmd sim || goto :failed
Simulate.exe || goto :failed
call build.cmd scroll || goto :failed
ScrollCheck71.exe || goto :failed
call build.cmd show || goto :failed
Render8.exe || goto :failed
echo PASS clean build, functional, runtime, simulation, scrolling and UI checks
popd
exit /b 0
:failed
echo FAIL regression suite
popd
exit /b 1
