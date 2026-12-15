param(
 [Parameter(Mandatory)][string]$Csc,
 [Parameter(Mandatory)][string]$Cecil,
 [Parameter(Mandatory)][string]$MonoGame,
 [Parameter(Mandatory)][string]$Il2CppGame
)
# Run only inside the isolated Windows development VM. No game is launched.
$ErrorActionPreference='Stop'
if ($env:COMPUTERNAME -ne 'GAMELAB' -or (Get-CimInstance Win32_ComputerSystem).Model -notlike '*VirtualBox*'){throw 'Use the GAMELAB VM'}
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Path dist -Force|Out-Null
Copy-Item -LiteralPath $Cecil -Destination dist\Mono.Cecil.dll
Copy-Item -LiteralPath README.md,FieldView-9.csv,FieldView-9.html,FieldViewLive.gd,CecilLicense.txt -Destination dist
& $Csc /nologo /target:winexe /r:Microsoft.VisualBasic.dll /out:dist\FieldViewLive.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:dist\Mono.Cecil.dll /main:Live /platform:x64 /win32icon:FV.ico Live.cs Studio.cs Shell.cs
if($LASTEXITCODE){throw 'Desktop compilation failed'}
$u=(Get-ChildItem -LiteralPath $MonoGame -Directory -Filter '*_Data'|Select-Object -First 1).FullName+'\Managed'
& $Csc /nologo /target:library /out:dist\FieldViewMono.dll "/r:$MonoGame\BepInEx\core\BepInEx.dll" "/r:$u\UnityEngine.CoreModule.dll" "/r:$u\UnityEngine.dll" "/r:$u\netstandard.dll" Bridge.cs
if($LASTEXITCODE){throw 'Mono compilation failed'}
$g=$Il2CppGame;$u="$g\BepInEx\interop";$b="$g\BepInEx\core";$d="$g\dotnet"
$refs=@("$d\System.Text.RegularExpressions.dll","$d\System.Private.CoreLib.dll","$d\System.Runtime.dll","$d\System.Collections.dll","$d\netstandard.dll","$u\UnityEngine.CoreModule.dll","$u\Il2Cppmscorlib.dll","$b\BepInEx.Core.dll","$b\BepInEx.Unity.IL2CPP.dll","$b\Il2CppInterop.Runtime.dll","$b\Il2CppInterop.Common.dll")|ForEach-Object {"/r:$_"}
& $Csc /nologo /noconfig /nostdlib /define:IL /target:library /out:dist\FieldViewIL.dll $refs Bridge.cs
if($LASTEXITCODE){throw 'IL2CPP compilation failed'}


Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$guest=New-Item -ItemType Directory -Path "$stage\Guest"
foreach($f in 'FieldViewLive.exe','FieldViewIL.dll','FieldViewMono.dll','Mono.Cecil.dll','CecilLicense.txt','FieldViewLive.gd','FieldView-9.csv','FieldView-9.html'){
 Copy-Item -LiteralPath "dist\$f" -Destination $guest.FullName
}
$zip="$stage.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($stage.FullName,$zip)
& $Csc /nologo /target:winexe /platform:x64 /win32icon:FV.ico /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll "/resource:$zip,core" /out:dist\FieldView-Setup-0.11.1.exe Setup.cs
if($LASTEXITCODE){throw 'Installer compilation failed'}
