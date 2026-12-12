param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# 版本号散落在 6 个文件里，任何一处漏改都会导致安装包名、关于页或 csproj 版本不一致，
# 所以统一用这个脚本改。
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
$changes = @()

function Read-Text([string]$path) {
    [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8)
}

function Save-Text([string]$path, [string]$text, [bool]$bom) {
    $encoding = if ($bom) { $utf8Bom } else { $utf8NoBom }
    [IO.File]::WriteAllText($path, $text, $encoding)
}

function Replace-Version([string]$relative, [string]$oldValue, [string]$newValue, [bool]$bom, [string]$note) {
    $path = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $path)) { throw "找不到文件: $relative" }
    $text = Read-Text $path
    if (-not $text.Contains($oldValue)) { throw "$relative 里找不到 '$oldValue'，请手动检查" }
    Save-Text $path ($text.Replace($oldValue, $newValue)) $bom
    $script:changes += "$relative  $note"
}

# 1. 程序集版本（csproj 需要四段，补一个 .0）
$csproj = Join-Path $root 'src\JingJie.App\JingJie.App.csproj'
$csprojText = Read-Text $csproj
$oldFile = [regex]::Match($csprojText, '<FileVersion>([^<]+)</FileVersion>').Groups[1].Value
$oldAsm = [regex]::Match($csprojText, '<AssemblyVersion>([^<]+)</AssemblyVersion>').Groups[1].Value
if (-not $oldFile -or -not $oldAsm) { throw 'csproj 里没找到 FileVersion / AssemblyVersion' }
$newFour = "$Version.0"
$csprojText = $csprojText.Replace("<FileVersion>$oldFile</FileVersion>", "<FileVersion>$newFour</FileVersion>")
$csprojText = $csprojText.Replace("<AssemblyVersion>$oldAsm</AssemblyVersion>", "<AssemblyVersion>$newFour</AssemblyVersion>")
Save-Text $csproj $csprojText $false
$script:changes += "src\JingJie.App\JingJie.App.csproj  FileVersion/AssemblyVersion -> $newFour"

# 1b. Directory.Build.props 的 Version（影响 ProductVersion / 安装包显示版本）
$props = Join-Path $root 'Directory.Build.props'
$propsText = Read-Text $props
$oldProps = [regex]::Match($propsText, '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $oldProps) { throw 'Directory.Build.props 里没找到 <Version>' }
Save-Text $props ($propsText.Replace("<Version>$oldProps</Version>", "<Version>$Version</Version>")) $false
$script:changes += "Directory.Build.props  Version -> $Version"

# 2. 安装包版本（它同时决定 Setup 的文件名）
$iss = Join-Path $root 'installer\JingJieToolbox.iss'
$issText = Read-Text $iss
$oldIss = [regex]::Match($issText, '#define MyAppVersion "([^"]+)"').Groups[1].Value
if (-not $oldIss) { throw '.iss 里没找到 MyAppVersion' }
Save-Text $iss ($issText.Replace("#define MyAppVersion ""$oldIss""", "#define MyAppVersion ""$Version""")) $false
$script:changes += "installer\JingJieToolbox.iss  MyAppVersion -> $Version"

# 3. 绿色版 zip 文件名
Replace-Version 'build\build.ps1' "JingJieToolbox-Portable-$oldIss.zip" "JingJieToolbox-Portable-$Version.zip" $true 'Portable zip 文件名'

# 4. README
$readme = Join-Path $root 'README.md'
$readmeText = Read-Text $readme
$readmeText = $readmeText.Replace("- 版本：$oldIss", "- 版本：$Version")
$readmeText = $readmeText.Replace("JingJieToolbox-Portable-$oldIss.zip", "JingJieToolbox-Portable-$Version.zip")
$readmeText = $readmeText.Replace("JingJieToolbox-Setup-$oldIss.exe", "JingJieToolbox-Setup-$Version.exe")
Save-Text $readme $readmeText $false
$script:changes += "README.md  版本 / 成品文件名 -> $Version"

# 5. 使用说明
$manual = Join-Path $root '使用说明.txt'
$manualText = Read-Text $manual
$manualText = $manualText.Replace("净界工具箱 $oldIss", "净界工具箱 $Version")
$manualText = $manualText.Replace("JingJieToolbox-Setup-$oldIss.exe", "JingJieToolbox-Setup-$Version.exe")
Save-Text $manual $manualText $false
$script:changes += "使用说明.txt  版本 / 安装包文件名 -> $Version"

# 6. 关于页
Replace-Version 'src\JingJie.App\Views\MainWindow.xaml' "净界工具箱 $oldIss" "净界工具箱 $Version" $false '关于页版本'

Write-Host "版本号已更新：$oldIss -> $Version" -ForegroundColor Green
$changes | ForEach-Object { Write-Host "  $_" }
Write-Host ''
Write-Host '下一步：' -ForegroundColor Yellow
Write-Host "  powershell -ExecutionPolicy Bypass -File 'build\build.ps1'"
Write-Host "  git add . ; git commit -m 'release: $Version' ; git tag v$Version ; git push ; git push origin v$Version"