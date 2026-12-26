param([string]$GamePath=(Split-Path $PSScriptRoot))
$ErrorActionPreference="Stop"
$managed=Join-Path $GamePath 'Chill With You_Data\Managed'
$csc=Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName | Select-Object -Last 1
if(!$csc){throw 'Install .NET SDK 8 or newer to rebuild'}
$refs=@('mscorlib','netstandard','System','System.Core','Newtonsoft.Json','UnityEngine','UnityEngine.UI','UnityEngine.CoreModule','UnityEngine.TextRenderingModule','UnityEngine.UIModule','UnityEngine.AudioModule','UnityEngine.InputLegacyModule','UnityEngine.ImageConversionModule','UnityEngine.UnityWebRequestModule')
$argsList=@('/nologo','/nostdlib','/target:library','/optimize+','/deterministic','/utf8output')
$refs+=@('Assembly-CSharp','UnityEngine.AnimationModule','DOTween','AudioManager','Unity.TextMeshPro','R3')
foreach($r in $refs){$argsList+="/r:$managed\$r.dll"}
$out=Join-Path $PSScriptRoot 'SatoneChat.dll'
$argsList+="/out:$out"
$argsList+=(Get-ChildItem "$PSScriptRoot\src\*.cs").FullName
dotnet $csc.FullName @argsList
if($LASTEXITCODE){throw "Compile failed"}

