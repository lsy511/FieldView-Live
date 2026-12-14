@echo off
setlocal
set "FVHOST=%~dp0Translate-FieldView.ps1"
powershell.exe -NoLogo -NoProfile -Command "$ErrorActionPreference='Stop';$pkg=Get-AppxPackage OpenAI.Codex | Select-Object -First 1;if($pkg){$env:Path=(Join-Path $pkg.InstallLocation 'app\resources')+';'+$env:Path};$p=(Get-Command pwsh.exe -ErrorAction SilentlyContinue).Source;if(!$p){$p=Get-AppxPackage 'OpenAI.CodexPrimaryRuntime*' | Sort-Object Version -Descending | ForEach-Object {Join-Path $_.InstallLocation 'dependencies\native\powershell\pwsh.exe'} | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1};if(!$p){throw 'PowerShell 7 is required'}; & $p -NoLogo -NoProfile -File $env:FVHOST"
pause
