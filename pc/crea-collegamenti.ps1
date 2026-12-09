# Crea il collegamento "Quanto Resta" nel menu Start e sul desktop.
# Basta lanciarlo una volta, dopo la prima compilazione: powershell -ExecutionPolicy Bypass -File .\pc\crea-collegamenti.ps1
$exe = Join-Path $PSScriptRoot 'bin\QuantoResta.exe'
if (-not (Test-Path $exe)) { Write-Output "Manca $exe : prima lancia pc\compila.cmd"; exit 1 }
$shell = New-Object -ComObject WScript.Shell
$cartelle = @(
  [Environment]::GetFolderPath('Programs'),
  [Environment]::GetFolderPath('Desktop')
)
foreach ($c in $cartelle) {
  $lnk = $shell.CreateShortcut((Join-Path $c 'Quanto Resta.lnk'))
  $lnk.TargetPath = $exe
  $lnk.WorkingDirectory = Split-Path $exe
  $lnk.IconLocation = "$exe,0"
  $lnk.Description = 'Quanto Resta: quanto ti resta fino a fine mese'
  $lnk.Save()
  Write-Output "Collegamento creato in $c"
}
