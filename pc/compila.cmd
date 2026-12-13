@echo off
rem Compila Quanto Resta con il compilatore C# incluso in Windows (.NET Framework 4).
rem La versione nuova va in bin\aggiornamento\ con data e ora come numero di versione.
rem Se il programma e' chiuso viene copiata subito in bin\QuantoResta.exe;
rem se e' aperto, in alto nella finestra compare il pulsante "Aggiorna ora".
rem Lanciare da PowerShell: & .\pc\compila.cmd
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe

powershell -NoProfile -Command "$d=Get-Date; $v='1.{0}.{1}.{2}' -f $d.Year,($d.Month*100+$d.Day),[int][math]::Floor(($d.Hour*3600+$d.Minute*60+$d.Second)/2); Set-Content -Encoding ASCII -Path app\Versione.cs -Value ('[assembly: System.Reflection.AssemblyVersion(\"'+$v+'\")]','[assembly: System.Reflection.AssemblyFileVersion(\"'+$v+'\")]','[assembly: System.Reflection.AssemblyTitle(\"Quanto Resta\")]','[assembly: System.Reflection.AssemblyProduct(\"Quanto Resta\")]'); Write-Output ('Versione '+$v)"
if errorlevel 1 (echo Non riesco a creare Versione.cs. & exit /b 1)

if not exist bin\aggiornamento mkdir bin\aggiornamento
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
  /out:bin\aggiornamento\QuantoResta.exe ^
  /win32icon:app\icona.ico ^
  /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  /resource:web\pagina.html,pagina.html ^
  /resource:web\stile.css,stile.css ^
  /resource:web\formato.js,formato.js ^
  /resource:web\qrcode.js,qrcode.js ^
  /resource:web\app.js,app.js ^
  app\*.cs logica\*.cs
if errorlevel 1 (echo Compilazione non riuscita. & exit /b 1)

copy /y bin\aggiornamento\QuantoResta.exe bin\QuantoResta.exe >nul 2>&1
if errorlevel 1 (
  echo Quanto Resta e' aperto: nella finestra comparira' il pulsante "Aggiorna ora".
) else (
  echo Quanto Resta aggiornato: pc\bin\QuantoResta.exe
)
