@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%fx%\csc.exe" (
    echo Microsoft .NET Framework 4.8 is required.
    goto failed
)
if not exist "obj" mkdir "obj"
set "flags=/nologo /codepage:65001 /optimize+ /warn:4 /platform:anycpu"
set "references=/reference:UIAutomationClient.dll /reference:UIAutomationTypes.dll /reference:WindowsBase.dll /reference:System.IO.Compression.dll"
set "resources=/resource:src\ru.txt,ru.txt /resource:obj\Paused.ico,Paused.ico /win32icon:obj\Pravka.ico /win32manifest:src\app.manifest"
"%fx%\csc.exe" %flags% /target:exe /out:obj\MakeIcon.exe tools\MakeIcon.cs
if errorlevel 1 goto failed
obj\MakeIcon.exe
if errorlevel 1 goto failed
if /i "%~1"=="test" (
    "%fx%\csc.exe" %flags% /target:exe /main:Pravka.Tests /out:obj\Tests.exe /lib:"%fx%\WPF" %references% %resources% /reference:PresentationFramework.dll /reference:PresentationCore.dll /reference:System.Xaml.dll src\*.cs tests\*.cs
    if errorlevel 1 goto failed
    obj\Tests.exe
    if errorlevel 1 goto failed
)
set "output=Pravka.exe"
if /i "%~2"=="stage" set "output=obj\Pravka.exe"
"%fx%\csc.exe" %flags% /target:winexe "/out:%output%" /lib:"%fx%\WPF" %references% %resources% src\*.cs
if errorlevel 1 goto failed
echo Built %CD%\%output%
popd
exit /b 0

:failed
popd
exit /b 1
