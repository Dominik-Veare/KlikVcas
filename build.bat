@echo off
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /utf8output /codepage:65001 /win32icon:"%~dp0KlikVcas.ico" /resource:"%~dp0KlikVcas.ico",KlikVcas.ico /out:"%~dp0KlikVcas.exe" /r:System.dll /r:Accessibility.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0KlikVcas.cs"
if errorlevel 1 (
    echo Build FAILED!
    pause
    exit /b 1
)
echo Build OK: KlikVcas.exe
