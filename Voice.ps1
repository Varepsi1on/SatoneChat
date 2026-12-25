param([Parameter(Mandatory=$true)][string]$VoicePath)
$ErrorActionPreference='Stop'
$env:UV_HTTP_TIMEOUT='240'
$env:UV_LINK_MODE='copy'
$env:UV_PYTHON_DOWNLOADS='automatic'
function Get-SatoneFile([string[]]$Urls,[string]$Out,[string]$Hash){
    if((Test-Path -LiteralPath $Out) -and (Get-FileHash -LiteralPath $Out).Hash -eq $Hash){return}
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Out))|Out-Null
    $part=$Out+'.partial'
    foreach($url in $Urls){
        Write-Host "下载 $url"
        try{
            if(Get-Command curl.exe -ErrorAction SilentlyContinue){
                & curl.exe -fL --progress-bar --proto '=https' --proto-redir '=https' --connect-timeout 15 --speed-time 45 --speed-limit 256 -o $part $url
                if($LASTEXITCODE){throw '下载连接失败'}
            }else{
                Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $part -TimeoutSec 600
            }
            if((Get-FileHash -LiteralPath $part).Hash -ne $Hash){throw '文件校验失败'}
            [IO.File]::Copy($part,$Out,$true)
            [IO.File]::Delete($part)
            return
        }catch{Write-Warning $_.Exception.Message}
    }
    throw "无法获取或校验 $Out"
}
$uv=(Get-Command uv.exe -ErrorAction SilentlyContinue|Select-Object -First 1).Source
if(!$uv){
    $tools=Join-Path $VoicePath 'tools'
    $wheel=Join-Path $tools 'uv.zip'
    Get-SatoneFile 'https://files.pythonhosted.org/packages/7c/9d/714523188aea3054644d8e69ae8089aac70325a3cee2d3d05509d4f23398/uv-0.13.6-py3-none-win_amd64.whl' $wheel '7c9bc35ccb65932d8dc10a0669f9c805eaa3c9827ce18ecbecb1bd67944b2cdf'
    Expand-Archive -LiteralPath $wheel -DestinationPath "$tools\uv" -Force
    $uv=(Get-ChildItem -LiteralPath "$tools\uv" -Filter uv.exe -Recurse|Select-Object -First 1).FullName
    if(!$uv){throw '未找到 uv.exe'}
}
function Install-SatoneEnv([string]$Folder){
    $venv=Join-Path $Folder 'runtime'
    $python=Join-Path $venv 'Scripts\python.exe'
    if(!(Test-Path -LiteralPath $python)){
        & $uv venv --python 3.11 $venv
        if($LASTEXITCODE){throw '无法准备 Python 3.11，请检查网络或安装 Python 3.11 x64。'}
    }
    & $uv pip install --python $python --only-binary :all: -r "$Folder\requirements.txt"
    if($LASTEXITCODE){throw "语音依赖安装失败，请检查网络并重试。$venv"}
}
function Get-SatoneModel($Repo,$File,$Dest,$Hash){
    $urls=@("https://huggingface.co/$Repo/$File","https://hf-mirror.com/$Repo/$File")
    Get-SatoneFile $urls (Join-Path $VoicePath $Dest) $Hash
}
Write-Host '[1/5] 准备日语朗读和中文识别环境'
Install-SatoneEnv $VoicePath
Install-SatoneEnv "$VoicePath\asr"
Write-Host '[2/5] 校验日语朗读模型'
$ja='takuma104/pocket-tts-ja-cc/resolve/6bfc869a67f0a58fef45349d7f24c741c7ebb58c'
Get-SatoneModel $ja 'japanese/model.safetensors' 'model.safetensors' '308ED24B21023046D89529E9E6148CAE7D1532BA66FC426134C02C9D664D96AF'
Get-SatoneModel $ja 'tokenizer.model' 'tokenizer.model' 'C30E3BC60DA1F8BD0A320E518B945FE0E6195B7052DAE09FCACB9B48C8C14841'
Get-SatoneModel $ja 'voices/female_02.wav' 'default.wav' 'FD1CC48A9CB629A207A2822ACD3C352FE1D9384A5C7F8B97A782F71BD138AEC6'
Write-Host '[3/5] 下载并校验默认聪音音色'
Get-SatoneFile @('https://github.com/Varepsi1on/SatoneChat/releases/download/v1.0.2/satone.safetensors') (Join-Path $VoicePath 'satone.safetensors') '633C0D01D0A9124E4BFC211BB5D2CB478195F51C48831EEEA1983615C827AFEA'
Write-Host '[4/5] 校验中文识别模型'
$asr='Systran/faster-whisper-small/resolve/536b0662742c02347bc0e980a01041f333bce120'
Get-SatoneModel $asr 'model.bin' 'asr\model\model.bin' '3E305921506D8872816023E4C273E75D2419FB89B24DA97B4FE7BCE14170D671'
Get-SatoneModel $asr 'config.json' 'asr\model\config.json' 'B55496AC7940A7AE47D2C01EAB40EDFD8701FEEC1229D9CCE3B40014383FB828'
Get-SatoneModel $asr 'tokenizer.json' 'asr\model\tokenizer.json' 'FB7B63191E9BB045082C79FD742A3106A12C99513AB30DF4A0D47FA6CB6FD0AB'
Get-SatoneModel $asr 'vocabulary.txt' 'asr\model\vocabulary.txt' '34CE3FE1C5041027B3F8D42912270993F986DBC4BB34CF27F951E34A1E453913'
Write-Host '[5/5] 本机自检，不打开麦克风'
Push-Location -LiteralPath $VoicePath
try{
    $result='44GT44KT44Gr44Gh44Gv44CC' | & '.\runtime\Scripts\python.exe' -I -X utf8 speak.py
    if($LASTEXITCODE -or $result[0] -ne 'READY' -or $result[1].Length -lt 100){throw '日语朗读测试失败，请检查语音环境和音色文件。'}
    & '.\asr\runtime\Scripts\python.exe' -I -X utf8 -c "from faster_whisper import WhisperModel;from faster_whisper.vad import get_vad_model;import sounddevice;get_vad_model();WhisperModel('./asr/model',device='cpu',compute_type='int8',local_files_only=True)"
    if($LASTEXITCODE){throw '中文识别测试失败，请检查语音环境。'}
}finally{Pop-Location}
Write-Host '日语与麦克风组件已就绪。若之前使用过基础版，请在省略号菜单里打开日语。' -ForegroundColor Green
