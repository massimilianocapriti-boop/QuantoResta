@echo off
rem Compila la logica e i test in bin\Test.exe e lo esegue.
rem Lanciare da PowerShell: & .\pc\test\compila-test.cmd
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist bin mkdir bin
"%CSC%" /nologo /target:exe /optimize- /debug+ /out:bin\Test.exe /r:System.Web.Extensions.dll /r:System.Security.dll ..\logica\*.cs *.cs
if errorlevel 1 (echo Compilazione dei test non riuscita. & exit /b 1)
bin\Test.exe "%~dp0..\..\fixtures\calcolo"
exit /b %errorlevel%
