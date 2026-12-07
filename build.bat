@echo off
setlocal
cd /d "%~dp0"

set CSC=
if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" (
  set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
) else if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" (
  set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)

if "%CSC%"=="" (
  echo [ERROR] csc.exe not found. Need .NET Framework 4.x Developer Pack / Windows with netfx.
  exit /b 1
)

if not exist release mkdir release

echo Building with:
echo   %CSC%
"%CSC%" /nologo /optimize+ /target:exe /out:release\fiximports.exe fiximports.cs
if errorlevel 1 exit /b 1

echo.
echo OK: release\fiximports.exe
dir release\fiximports.exe
endlocal
