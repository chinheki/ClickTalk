$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Force -Path model | Out-Null
$files=@{
    'model.int8.onnx'='C71F0CE00BEC95B07744E116345E33D8CBBE08CEF896382CF907BF4B51A2CD51'
    'tokens.txt'='F449EB28DC567533D7FA59BE34E2ABCA8784F771850C78A47FB731A31429A1DC'
    'zh.wav'='B77F1794FE374A0BA1EE1DC458BFAF9349496CBBFC32780C50BA3C5A7AD8E373'
}
$repo='https://huggingface.co/csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17/resolve/main'
foreach ($name in $files.Keys) {
    $url=if($name -eq 'zh.wav'){"$repo/test_wavs/$name"}else{"$repo/$name"}
    if(!(Test-Path -LiteralPath "model/$name")){
        curl.exe -fsSL --retry 2 $url -o "model/$name"
        if($LASTEXITCODE -ne 0){throw "Missing: $name"}
    }
    if((Get-FileHash -LiteralPath "model/$name").Hash -ne $files[$name]){throw "Invalid hash: $name"}
}
dotnet publish ClickTalk -c Release -o release
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
& '.\release\ClickTalk.exe' --test (Join-Path $PSScriptRoot 'test.txt') | Out-Null
Get-Content -LiteralPath 'test.txt'
if($LASTEXITCODE -ne 0){throw 'Smoke test failed'}
