@echo off
setlocal
cd /d "%~dp0"
set "TARGET=Starfolio"
set "FLAGS="
if /i "%~1"=="v031" (set "TARGET=Starfolio-0.3.1"& set "FLAGS=/define:V031")
set "F=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set SOURCES=App.cs Archive.cs Store.cs Features.cs Profiles.cs Bridge.cs Relay.cs Memory.cs MemoryHook.cs MemoryWindow.cs Quota.cs QuotaPanel.cs Appearance.cs AppearanceWindow.cs CloudFace.cs Companions.cs Dragon.cs Sky.cs DragonScene.cs Courtyard.cs DeskData.cs Dashboard.cs ProjectTools.cs Desktop.cs
set REFS=/r:"%F%\WPF\WindowsBase.dll" /r:"%F%\WPF\PresentationCore.dll" /r:"%F%\WPF\PresentationFramework.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Security.dll /r:System.IO.Compression.dll
if /i "%~1"=="testsetup" goto testsetup
if not exist "obj" mkdir "obj"
if errorlevel 1 exit /b 1
"%F%\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /out:obj\IconBuild.exe %REFS% IconBuild.cs
if errorlevel 1 exit /b 1
"obj\IconBuild.exe"
if errorlevel 1 exit /b 1
set "MEMORY="
if /i "%~1"=="v031" goto desktop
"%F%\csc.exe" /nologo /target:exe /main:MemoryHook /platform:x64 /codepage:65001 %FLAGS% /define:MEMORY_HELPER /out:%TARGET%.Memory.exe %REFS% %SOURCES%
if errorlevel 1 exit /b 1
set "MEMORY=/resource:%TARGET%.Memory.exe,Starfolio.Memory.exe"
:desktop
"%F%\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 %FLAGS% /out:%TARGET%.exe /win32icon:obj\star.ico %REFS% %MEMORY% /resource:obj\lettering.resources,%TARGET%.g.resources /resource:Main.xaml /resource:Pro.png /resource:ProBody.png /resource:Plus.png /resource:PlusBody.png %SOURCES%
if errorlevel 1 exit /b 1
if /i not "%~1"=="setup" exit /b 0
"%F%\csc.exe" /nologo /target:winexe /define:INSTALLER /platform:x64 /codepage:65001 /out:Setup.exe /win32icon:obj\star.ico %REFS% /r:Microsoft.CSharp.dll /resource:Starfolio.exe,payload Setup.cs Desktop.cs
exit /b %ERRORLEVEL%
:testsetup
"%F%\csc.exe" /nologo /target:exe /define:INSTALLER;TEST_INSTALL /platform:x64 /codepage:65001 /out:SetupCheck.exe %REFS% /r:Microsoft.CSharp.dll /resource:Starfolio.exe,payload Setup.cs Desktop.cs
exit /b %ERRORLEVEL%
