# 从仓库根目录构建独立副本。传入新目录可以并排核对版本，避免覆盖先前运行过的资料库。
[CmdletBinding()]
param(
    [ValidateSet('All','Desk32','Book70','AngelREAPER20')]
    [string]$Component='All',
    [string]$Output=(Join-Path $PSScriptRoot 'out')
)
$ErrorActionPreference='Stop'
$Output=[IO.Path]::GetFullPath($Output)
$parts=if($Component -eq 'All'){@('Desk32','Book70','AngelREAPER20')}else{@($Component)}
foreach($part in $parts){
    $dest=Join-Path $Output $part
    if(Test-Path -LiteralPath $dest){throw "目标已存在，请用 -Output 指定另一个目录。$dest"}
}

# 只复制仓库列出的资源。开发机即使在源码目录旁测试过，也不能把缓存或用户库带入构建。
function Copy-TrackedFiles([string]$Part,[string]$Match,[string]$Destination) {
    $names=git -C $PSScriptRoot -c core.quotePath=false ls-files -- "$Part/"
    if($LASTEXITCODE -ne 0 -or !$names){throw '请在完整 Git 克隆中运行。'}
    foreach($name in $names){
        $rel=$name.Substring($Part.Length+1)
        if($rel -notmatch $Match){continue}
        $file=Join-Path $Destination $rel
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $file
    }
}
foreach($part in $parts){
    $dest=Join-Path $Output $part
    [void][IO.Directory]::CreateDirectory($dest)
    $src=Join-Path $PSScriptRoot "$part/Source"
    if($part -eq 'AngelREAPER20'){
        # 复用书房的宿主路径验证器，只编译启动器。本脚本不启动 REAPER，也不下载或注册扩展。
        $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
        & $compiler /nologo /target:winexe /platform:x64 /debug- /optimize+ /codepage:65001 "/out:$dest\启动安格尔.exe" "$src\Entry.cs" "$src\ReaperLocation.cs"
        if($LASTEXITCODE -ne 0){throw '启动器编译失败'}
        Copy-TrackedFiles $part '^(Profile/|Open\.lua$)' $dest
        [void][IO.Directory]::CreateDirectory((Join-Path $dest 'Profile/UserPlugins'))
    }else{
        $project=if($part -eq 'Book70'){'Study.csproj'}else{'AngelDesk.csproj'}
        & dotnet publish (Join-Path $src $project) -c Release -r win-x64 --self-contained true -p:DebugType=None -o $dest --nologo
        if($LASTEXITCODE -ne 0){throw "$part 编译失败"}
        if($part -eq 'Book70'){
            Copy-TrackedFiles $part '^(Profile/|[^/]+\.md$)' $dest
            # 书房与工作台使用同一套角色动画和色板。只复制书房读取的内容，不捎带掌机脚本。
            Copy-TrackedFiles 'AngelREAPER20' '^Profile/Scripts/AngelStage/assets/(anim/|angel_char\.png$|card_.*\.png$|theme_tokens\.lua$)' $dest
            Copy-Item -LiteralPath "$src/NAudio-LICENSE.txt" -Destination $dest
        }else{
            Copy-TrackedFiles $part '^[^/]+\.cmd$' $dest
        }
    }
    foreach($item in @('LICENSE','NOTICE.md','licenses')){
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $item) -Destination $dest -Recurse
    }
    Write-Host "构建完成 $dest"
}
