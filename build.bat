@echo off
cd /d "%~dp0"
set CSC="%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set REFS=/r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll
%CSC% /nologo /target:winexe /platform:x64 /optimize+ /unsafe /codepage:65001 /win32icon:assets\fun.ico /out:Fun.exe /resource:assets\studio_small_09_1k.hdr,studio.hdr %REFS% src\*.cs || goto fail
%CSC% /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:assets\fun.ico /out:FunSetup.exe /resource:Fun.exe,Fun.exe %REFS% setup\Setup.cs || goto fail
echo OK: Fun.exe, FunSetup.exe
exit /b 0
:fail
echo BUILD FAILED
pause
exit /b 1
