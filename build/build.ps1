param(
    [switch]$SkipTests,
    [switch]$SkipInstaller
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# Tools are resolved from PATH. Override with environment variables if needed:
#   $env:JINGJIE_DOTNET = 'C:\path\to\dotnet.exe'
#   $env:JINGJIE_ISCC   = 'C:\path\to\ISCC.exe'
$dotnet = if ($env:JINGJIE_DOTNET) { $env:JINGJIE_DOTNET } else { 'dotnet' }
$iscc = if ($env:JINGJIE_ISCC) { $env:JINGJIE_ISCC } else { 'iscc' }
if (-not (Get-Command $dotnet -ErrorAction SilentlyContinue)) { throw "找不到 dotnet，请安装 .NET 8 SDK" }
$publish = Join-Path $root 'dist\portable-publish'
$portableDir = Join-Path $root 'dist\绿色版'
$installerDir = Join-Path $root 'dist'

Write-Host '== 构建净界工具箱 ==' -ForegroundColor Cyan

if (-not $SkipTests) {
    Write-Host '[1/4] 运行核心测试...' -ForegroundColor Yellow
    & $dotnet run --project (Join-Path $root 'tests\JingJie.Tests\JingJie.Tests.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw '核心测试失败' }
}

Write-Host '[2/4] 发布自包含单文件...' -ForegroundColor Yellow
if (Test-Path -LiteralPath $publish) { Remove-Item -LiteralPath $publish -Recurse -Force }
& $dotnet publish (Join-Path $root 'src\JingJie.App\JingJie.App.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:PublishReadyToRun=false -p:DebugType=None -p:DebugSymbols=false -o $publish
if ($LASTEXITCODE -ne 0) { throw '发布失败' }

Write-Host '[3/4] 组装绿色版...' -ForegroundColor Yellow
if (Test-Path -LiteralPath $portableDir) { Remove-Item -LiteralPath $portableDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $portableDir | Out-Null
Copy-Item -LiteralPath (Join-Path $publish 'JingJieToolbox.exe') -Destination $portableDir
$assetsDest = Join-Path $portableDir 'Assets'
New-Item -ItemType Directory -Force -Path $assetsDest | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'src\JingJie.App\Assets\app.ico') -Destination $assetsDest -Force
Copy-Item -LiteralPath (Join-Path $root 'src\JingJie.App\Assets\logo.png') -Destination $assetsDest -Force
New-Item -ItemType File -Force -Path (Join-Path $portableDir 'portable.flag') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $portableDir -Force
Copy-Item -LiteralPath (Join-Path $root '使用说明.txt') -Destination $portableDir -Force
$zip = Join-Path $root 'dist\JingJieToolbox-Portable-1.0.2.zip'
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $portableDir '*') -DestinationPath $zip -CompressionLevel Optimal -Force

if (-not $SkipInstaller) {
    Write-Host '[4/4] 编译安装包...' -ForegroundColor Yellow
    & $iscc (Join-Path $root 'installer\JingJieToolbox.iss')
    if ($LASTEXITCODE -ne 0) { throw '安装包编译失败' }
}

Write-Host '完成：' -ForegroundColor Green
Get-ChildItem -LiteralPath $installerDir | Where-Object { $_.Name -match 'JingJieToolbox-(Portable|Setup)' } |
    Select-Object Name, @{Name='SizeMB';Expression={[math]::Round($_.Length/1MB,2)}}
