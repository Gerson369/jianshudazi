$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$stage=Join-Path ([IO.Path]::GetTempPath()) ('keybuddy-update-test-'+[guid]::NewGuid().ToString('N'))
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
Add-Type -AssemblyName System.IO.Compression.FileSystem
New-Item -ItemType Directory -Path $stage | Out-Null
function Build-Fixture($output,$definitions){
    $sources=@((Join-Path $PSScriptRoot "UpdateFixture.cs"),(Join-Path $root "src/ReleaseUpdate.cs"),(Join-Path $root "src/UpdateInstall.cs")) | ForEach-Object { (Resolve-Path -LiteralPath $_).Path }
    & $compiler /nologo /platform:x64 /target:exe "/out:$output" "/define:$definitions" /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll @sources
    if($LASTEXITCODE){throw '测试程序编译失败'}
}
try {
    $original=Join-Path $stage 'v1.exe'
    Build-Fixture $original 'OLD'
    $changed=Join-Path $stage 'externally-changed.exe'
    Copy-Item -LiteralPath $original -Destination $changed
    & $original --changed-target $changed
    if($LASTEXITCODE){throw '安装前变动的便携程序未保留'}
    Write-Output 'changed-target OK'
    foreach($case in @('normal','corrupt','wrong-host','prerelease','older','broken','changed-stage')){
        $dir=Join-Path $stage $case
        $payload=Join-Path $dir 'source'
        New-Item -ItemType Directory -Path $payload | Out-Null
        $target=Join-Path $dir '桌宠 便携版.exe'
        Copy-Item -LiteralPath $original -Destination $target
        $sidecar=Join-Path $dir 'portable-settings.json'
        $settings='{"skin":"octopus-eight"}'
        [IO.File]::WriteAllText($sidecar,$settings)
        $definitions=if($case -eq 'broken'){'NEW;BROKEN'}else{'NEW'}
        Build-Fixture (Join-Path $payload '键鼠搭子.exe') $definitions
        $zip=Join-Path $dir 'package.zip'
        [IO.Compression.ZipFile]::CreateFromDirectory($payload,$zip)
        $assetName='JianShuDaZi-v2.0.0-windows-x64.zip'
        $url="https://github.com/Gerson369/jianshudazi/releases/download/v2.0.0/$assetName"
        $hash=(Get-FileHash -LiteralPath $zip).Hash
        if($case -eq 'corrupt'){$hash='0'*64}
        if($case -eq 'wrong-host'){$url=$url.Replace('github.com','invalid.test')}
        $tag=if($case -eq 'older'){'v0.1.0'}else{'v2.0.0'}
        $manifest=@{tag_name=$tag;draft=$false;prerelease=($case -eq 'prerelease');assets=@(@{name=$assetName;size=(Get-Item $zip).Length;digest="sha256:$hash";browser_download_url=$url})}
        $meta=Join-Path $dir 'release.json'
        [IO.File]::WriteAllText($meta,($manifest | ConvertTo-Json -Depth 3))
        $fixtureArgs=@(('"' + $zip + '"'),('"' + $meta + '"'))
        if($case -eq 'changed-stage'){$fixtureArgs+='--tamper-staged'}
        $p=Start-Process -FilePath $target -ArgumentList $fixtureArgs -PassThru -Wait -WindowStyle Hidden
        $restartStatus=Join-Path $dir 'restart-status.txt'
        if($case -in @('wrong-host','corrupt','prerelease','older')){
            if($p.ExitCode -eq 0 -or (Test-Path -LiteralPath $restartStatus) -or (Get-FileHash $target).Hash -ne (Get-FileHash $original).Hash){throw "未能拒绝 $case"}
        }else{
            if($p.ExitCode){throw "未能准备更新 $case"}
            $marker=Join-Path $dir 'restarted.txt'
            for($i=0;$i -lt 160;$i++){
                $staged=@(Get-ChildItem -LiteralPath $dir -Directory -Force -Filter '.jianshudazi-update-*')
                if((Test-Path -LiteralPath $marker) -and $staged.Count -eq 0){break}
                Start-Sleep -Milliseconds 100
            }
            $restored=$case -in @('broken','changed-stage')
            $expectedVersion=if($restored){'1.0.0'}else{'2.0.0'}
            $expectedStatus=if($restored){'restored'}else{'updated'}
            if($staged.Count -or [IO.File]::ReadAllText($marker) -ne $expectedVersion -or (Get-Item $target).VersionInfo.ProductVersion -ne $expectedVersion){throw "重启版本异常 $case"}
            if([IO.File]::ReadAllText($restartStatus) -ne $expectedStatus){throw "重启状态异常 $case"}
        }
        if([IO.File]::ReadAllText($sidecar) -ne $settings){throw "便携版设置被修改 $case"}
        Write-Output "$case OK"
    }
}finally{
    $resolved=(Resolve-Path -LiteralPath $stage).Path
    if([IO.Path]::GetDirectoryName($resolved) -eq [IO.Path]::GetTempPath().TrimEnd('\') -and [IO.Path]::GetFileName($resolved) -match '^keybuddy-update-test-[0-9a-f]{32}$'){
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}