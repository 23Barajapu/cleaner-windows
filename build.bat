@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe

if not exist "%CSC%" (
    echo [ERROR] C# compiler not found at "%CSC%"
    exit /b 1
)

if not exist dist mkdir dist

echo Compiling CleanerWindows.exe...
"%CSC%" /nologo /optimize+ /target:winexe /win32manifest:src\app.manifest /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.ServiceProcess.dll /reference:Microsoft.VisualBasic.dll /out:dist\CleanerWindows.exe src\Models.cs src\SafetyGuards.cs src\AppScanner.cs src\ResidualScanner.cs src\UninstallRunner.cs src\CleanerExecutor.cs src\Theme.cs src\KasperskyAuthDialog.cs src\ResidualDialog.cs src\MainForm.cs src\Program.cs
if errorlevel 1 exit /b %errorlevel%

echo Compiling CleanerGui.Tests.exe...
"%CSC%" /nologo /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.ServiceProcess.dll /reference:Microsoft.VisualBasic.dll /out:dist\CleanerGui.Tests.exe src\Models.cs src\SafetyGuards.cs src\AppScanner.cs src\ResidualScanner.cs src\UninstallRunner.cs src\CleanerExecutor.cs src\Theme.cs src\KasperskyAuthDialog.cs src\ResidualDialog.cs src\MainForm.cs tests\CleanerGui.Tests.cs
if errorlevel 1 exit /b %errorlevel%

echo Running CleanerGui.Tests.exe...
dist\CleanerGui.Tests.exe
exit /b %errorlevel%
