param([ValidateSet("Install","Remove")][string]$Mode="Install")
$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
if(Get-Process -Name 'Chill With You' -ErrorAction SilentlyContinue|Where-Object {!$_.Path -or $_.Path -eq (Join-Path $root 'Chill With You.exe')}){throw "Exit Chill With You first."}
$data=Join-Path $root 'Chill With You_Data'
$list=Join-Path $data 'ScriptingAssemblies.json'
$boot=Join-Path $data 'RuntimeInitializeOnLoads.json'
$dll=Join-Path $data 'Managed\SatoneChat.dll'
$source=Join-Path $PSScriptRoot 'SatoneChat.dll'
$backup=Join-Path $root 'SatoneChat\backup'
$enc=New-Object System.Text.UTF8Encoding($false)
function Write-SatoneFile([string]$file,[byte[]]$bytes) {
    $tmp=$file+"."+[guid]::NewGuid().ToString()
    [IO.File]::WriteAllBytes($tmp,$bytes)
    if(Test-Path -LiteralPath $file) { [IO.File]::Replace($tmp,$file,$tmp+".old"); [IO.File]::Delete($tmp+".old") }
    else { [IO.File]::Move($tmp,$file) }
}
function Get-SatoneBytes($object) { return $enc.GetBytes(($object|ConvertTo-Json -Depth 20 -Compress)) }
function Read-SatoneOriginal($file,$obj) {
    $base=Join-Path $backup ([IO.Path]::GetFileName($file))
    if(Test-Path -LiteralPath $base){
        $orig=[IO.File]::ReadAllText($base)|ConvertFrom-Json
        if(($orig|ConvertTo-Json -Depth 20 -Compress) -ceq ($obj|ConvertTo-Json -Depth 20 -Compress)){return [IO.File]::ReadAllBytes($base)}
    }
    return Get-SatoneBytes $obj
}
$oldList=[IO.File]::ReadAllBytes($list)
$oldBoot=[IO.File]::ReadAllBytes($boot)
$a=[IO.File]::ReadAllText($list)|ConvertFrom-Json
$b=[IO.File]::ReadAllText($boot)|ConvertFrom-Json
if(!$a.names -or $a.names.Count -ne $a.types.Count -or !$b.root){throw "Unsupported Unity version."}
$names=@()
$types=@()
for($i=0;$i -lt $a.names.Count;$i++){
    if($a.names[$i] -ne 'SatoneChat.dll'){$names+=$a.names[$i];$types+=$a.types[$i]}
}
$entries=@($b.root|Where-Object {$_.assemblyName -ne 'SatoneChat'})
if($Mode -eq 'Install'){
    if(!(Test-Path -LiteralPath $source) -or !(Test-Path -LiteralPath "$root\SatoneChat\聪音.txt")){throw "Missing plugin files."}
    New-Item -ItemType Directory -Force $backup|Out-Null
    if($names.Count -eq $a.names.Count){[IO.File]::WriteAllBytes("$backup\ScriptingAssemblies.json",$oldList)}
    if($entries.Count -eq $b.root.Count){[IO.File]::WriteAllBytes("$backup\RuntimeInitializeOnLoads.json",$oldBoot)}
    $a.names=$names+@('SatoneChat.dll')
    $a.types=$types+@(16)
    $b.root=$entries+@([ordered]@{assemblyName="SatoneChat";nameSpace="SatoneChat";className="Panel";methodName="Boot";loadTypes=0;isUnityClass=$false})
    $newList=Get-SatoneBytes $a
    $newBoot=Get-SatoneBytes $b
    Write-SatoneFile $dll ([IO.File]::ReadAllBytes($source))
} else {
    $a.names=$names;$a.types=$types;$b.root=$entries
    $newList=Read-SatoneOriginal $list $a
    $newBoot=Read-SatoneOriginal $boot $b
}
try{
    Write-SatoneFile $list $newList
    Write-SatoneFile $boot $newBoot
    if($Mode -eq "Remove" -and (Test-Path -LiteralPath $dll)){
        if((Get-FileHash -LiteralPath $dll).Hash -eq (Get-FileHash -LiteralPath $source).Hash){[IO.File]::Delete($dll)}
    }
} catch {
    Write-SatoneFile $list $oldList
    Write-SatoneFile $boot $oldBoot
    throw
}
Write-Output "SatoneChat $Mode OK"

