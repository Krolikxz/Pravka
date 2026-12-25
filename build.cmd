@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not "%~3"=="" goto usage
if /i "%~1"=="clean" if "%~2"=="" goto clean
if not "%~1"=="" if /i not "%~1"=="test" goto usage
set "output=bin"
if not "%~2"=="" (
    if /i not "%~1"=="test" goto usage
    if /i not "%~2"=="stage" goto usage
    set "output=obj"
)
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%fx%\csc.exe" (
    echo Microsoft .NET Framework 4.8 is required.
    goto failed
)
if not exist "obj\" mkdir "obj" || goto failed
if not exist "%output%\" mkdir "%output%" || goto failed
set "flags=/nologo /codepage:65001 /optimize+ /warn:4 /platform:anycpu"
set "sources=/recurse:src\*.cs"
set "references=/reference:UIAutomationClient.dll /reference:UIAutomationTypes.dll /reference:WindowsBase.dll /reference:System.IO.Compression.dll"
set "resources=/resource:src\ru.txt,ru.txt /resource:src\Morphology\ru.bin.gz,ru.bin.gz /resource:src\Morphology\NOTICE.txt,Morphology.NOTICE.txt /resource:obj\Paused.ico,Paused.ico /win32icon:obj\Pravka.ico /win32manifest:src\app.manifest"
"%fx%\csc.exe" %flags% /target:exe /out:obj\MakeIcon.exe tools\MakeIcon.cs
if errorlevel 1 goto failed
obj\MakeIcon.exe
if errorlevel 1 goto failed
if /i "%~1"=="test" (
    "%fx%\csc.exe" %flags% /target:exe /main:Pravka.Tests /out:obj\Tests.exe /lib:"%fx%\WPF" %references% %resources% /reference:PresentationFramework.dll /reference:PresentationCore.dll /reference:System.Xaml.dll %sources% tests\*.cs
    if errorlevel 1 goto failed
    obj\Tests.exe
    if errorlevel 1 goto failed
)
"%fx%\csc.exe" %flags% /target:winexe "/out:%output%\Pravka.exe" /lib:"%fx%\WPF" %references% %resources% %sources%
if errorlevel 1 goto failed
echo Built "%CD%\%output%\Pravka.exe"
popd
exit /b 0

:clean
rem Only generated files. Keep the installed copy, archives and local backups.
for %%F in (MakeIcon.exe BuildMorphology.exe Pravka.ico Paused.ico Tests.exe Pravka.exe Main.png Applications.png Updates.png Exclusions.png PersonalReplacements.png WordAnalysis.png SentenceAnalysis.png ClausePunctuation.png LongSentence.png Live.png) do (
    if exist "obj\%%F\" goto failed
    if exist "obj\%%F" (
        del /q "obj\%%F"
        if exist "obj\%%F" goto failed
    )
)
popd
exit /b 0

:usage
echo Usage: build.cmd [test [stage]] ^| clean
:failed
popd
exit /b 1
