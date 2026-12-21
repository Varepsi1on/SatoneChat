param(
    [ValidateSet('Menu','Basic','Voice','Remove')][string]$Mode='Menu',
    [string]$GamePath
)
$ErrorActionPreference='Stop'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
function Find-SatoneGame {
    $folder='Chill with You Lo-Fi Story'
    $steam=(Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    $roots=@()
    if($steam){
        $roots+=$steam
        $vdf=Join-Path $steam 'steamapps\libraryfolders.vdf'
        if(Test-Path -LiteralPath $vdf){
            foreach($line in [IO.File]::ReadAllLines($vdf)){
                if($line -match '^\s*"path"\s*"([^"]+)"'){$roots+=$Matches[1].Replace('\\','\')}
            }
        }
    }
    foreach($library in ($roots|Select-Object -Unique)){
        $candidate=Join-Path $library "steamapps\common\$folder"
        if(Test-Path -LiteralPath (Join-Path $candidate 'Chill With You.exe')){return $candidate}
    }
    Add-Type -AssemblyName System.Windows.Forms
    $picker=New-Object System.Windows.Forms.OpenFileDialog
    $picker.Title='选择游戏文件 Chill With You.exe'
    $picker.Filter='Chill With You|Chill With You.exe'
    if($picker.ShowDialog() -ne 'OK'){throw '没有选择游戏。'}
    return (Split-Path $picker.FileName)
}
if(!$GamePath){$GamePath=Find-SatoneGame}
$game=(Resolve-Path -LiteralPath $GamePath).Path
$data=Join-Path $game 'Chill With You_Data'
$plugin=Join-Path $game 'SatoneChat'
$source=Join-Path $PSScriptRoot 'SatoneChat'
foreach($part in 'Chill With You.exe','Chill With You_Data\Managed\Assembly-CSharp.dll','Chill With You_Data\ScriptingAssemblies.json','Chill With You_Data\RuntimeInitializeOnLoads.json'){
    if(!(Test-Path -LiteralPath (Join-Path $game $part) -PathType Leaf)){throw "游戏版本或路径不支持，缺少 $part"}
}
Write-Host "游戏目录   $game" -ForegroundColor Cyan
if(Get-Process -Name 'Chill With You' -ErrorAction SilentlyContinue|Where-Object {!$_.Path -or $_.Path -eq (Join-Path $game 'Chill With You.exe')}){throw '请先退出游戏，再运行安装程序。'}
if($Mode -eq 'Menu'){
    Write-Host "1  安装聊天和动作（无需下载语音）"
    Write-Host "2  安装聊天、动作和本地语音（需联网，建议预留 6 GB）"
    Write-Host "3  停用插件（保留设置、记忆和语音环境）"
    $Mode=switch(Read-Host '输入编号后按回车，直接回车退出'){'1'{'Basic'} '2'{'Voice'} '3'{'Remove'} default{return}}
    if(!$Mode){return}
}
if($Mode -eq 'Remove'){
    if(!(Test-Path -LiteralPath "$plugin\manage.ps1")){throw '未找到已安装的插件。'}
    & "$plugin\manage.ps1" -Mode Remove
    Write-Host '已停用。聊天数据和语音组件仍在本机。' -ForegroundColor Green
    return
}
if(!(Test-Path -LiteralPath "$source\SatoneChat.dll")){throw '缺少插件 DLL。请下载 Releases 中的 Windows 安装包，解压后再运行。'}
if($source -ieq $plugin){throw '请将安装包解压在游戏目录以外的位置。'}
$files=@('SatoneChat.dll','聪音.txt','manage.ps1','voice\japanese.yaml','voice\requirements.txt','voice\speak.py','voice\asr\listen.py','voice\asr\requirements.txt')
foreach($file in $files){
    if(!(Test-Path -LiteralPath (Join-Path $source $file) -PathType Leaf)){throw "请完整解压安装包，缺少 $file"}
}
foreach($file in $files){
    $target=Join-Path $plugin $file
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))|Out-Null
    if($file -eq '聪音.txt' -and (Test-Path -LiteralPath $target)){
        if((Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath "$source\$file").Hash){
            Copy-Item -LiteralPath "$source\$file" -Destination "$target.new" -Force
            Write-Host '已保留现有人设，新人设写入 聪音.txt.new'
        }
        continue
    }
    [IO.File]::Copy((Join-Path $source $file),$target,$true)
}
& "$plugin\manage.ps1" -Mode Install
Write-Host '聊天与动作已安装。进入房间后按 F8，自行填写 DeepSeek 密钥。' -ForegroundColor Green
if($Mode -eq 'Voice'){
    try { & "$PSScriptRoot\Voice.ps1" -VoicePath "$plugin\voice" }
    catch { Write-Warning '语音未装完，文字聊天仍可用。稍后重新运行 Voice.cmd 会检查并复用已下载的文件。';throw }
}
