@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [!] Cannot find the .NET Framework 4 compiler: %CSC%
  echo [!] ??? .NET Framework 4 ????%CSC%
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /nowarn:0169,0414 /codepage:65001 ^
  /win32manifest:"%ROOT%app.manifest" ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:"%ROOT%TouchTab.exe" "%ROOT%TouchTab.cs"
if errorlevel 1 (
  echo [!] Build failed / ????
  exit /b 1
)
echo [OK] TouchTab.exe ??? / built successfully
