$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$items=@(
    'Install.cmd','Remove.cmd','Voice.cmd','Setup.ps1','Voice.ps1','README.md',
    'SatoneChat/SatoneChat.dll','SatoneChat/聪音.txt','SatoneChat/manage.ps1',
    'SatoneChat/voice/japanese.yaml','SatoneChat/voice/speak.py','SatoneChat/voice/requirements.txt',
    'SatoneChat/voice/asr/listen.py','SatoneChat/voice/asr/requirements.txt'
)
$archive=Join-Path $PSScriptRoot 'SatoneChat-Windows-x64.zip'
foreach($name in $items){
    $path=Join-Path $PSScriptRoot $name
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing $name"}
}
$stream=[IO.File]::Create($archive)
try {
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$false,[Text.Encoding]::UTF8)
    try{
        foreach($name in $items){
            $src=Join-Path $PSScriptRoot $name
            $entry=$zip.CreateEntry($name)
            $entry.LastWriteTime=[DateTimeOffset]::new(2026,1,1,0,0,0,[TimeSpan]::Zero)
            $target=$entry.Open()
            try{$bytes=[IO.File]::ReadAllBytes($src);$target.Write($bytes,0,$bytes.Length)}finally{$target.Dispose()}
        }
    }finally{$zip.Dispose()}
}finally{$stream.Dispose()}
$sum=(Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($archive)
[IO.File]::WriteAllText($archive+'.sha256',$sum+[Environment]::NewLine,[Text.Encoding]::ASCII)
$sum
