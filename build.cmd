@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:LocalShot.ico /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /out:LocalShot.exe LocalShot.cs
if errorlevel 1 exit /b 1
makensis /INPUTCHARSET UTF8 setup.nsi
