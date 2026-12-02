[CmdletBinding()]
param(
    [string]$Version = '1.0.0'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Root = $PSScriptRoot
$WebViewVersion = '1.0.2903.40'
$PackageName = "Microsoft.Web.WebView2.$WebViewVersion"
$PackageCache = Join-Path $Root '.packages'
$PackagePath = Join-Path $PackageCache "$PackageName.nupkg"
$ExtractRoot = Join-Path $PackageCache "$PackageName.extracted"
$OutputDirectory = Join-Path $Root 'artifacts\DanmakuOverlay'
$ReleaseDirectory = Join-Path $Root 'release'

New-Item -ItemType Directory -Path $PackageCache -Force | Out-Null
New-Item -ItemType Directory -Path $ReleaseDirectory -Force | Out-Null

if (-not (Test-Path -LiteralPath $PackagePath)) {
    $NuGetUrl = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$WebViewVersion/microsoft.web.webview2.$WebViewVersion.nupkg"
    Write-Host "正在从 NuGet 官方源下载 WebView2 SDK $WebViewVersion ……"
    Invoke-WebRequest -Uri $NuGetUrl -OutFile $PackagePath -UseBasicParsing
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
New-Item -ItemType Directory -Path $ExtractRoot -Force | Out-Null

$Archive = [System.IO.Compression.ZipFile]::OpenRead($PackagePath)
try {
    $Entries = @(
        'lib/net462/Microsoft.Web.WebView2.Core.dll',
        'lib/net462/Microsoft.Web.WebView2.Wpf.dll',
        'runtimes/win-x64/native/WebView2Loader.dll',
        'LICENSE.txt',
        'NOTICE.txt'
    )
    foreach ($EntryName in $Entries) {
        $Entry = $Archive.GetEntry($EntryName)
        if ($null -eq $Entry) {
            throw "WebView2 包中缺少文件：$EntryName"
        }
        $Destination = Join-Path $ExtractRoot $EntryName
        $Parent = Split-Path -Parent $Destination
        New-Item -ItemType Directory -Path $Parent -Force | Out-Null
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($Entry, $Destination, $true)
    }
}
finally {
    $Archive.Dispose()
}

# 保留第三方许可原文在源码仓库中，同时复制到成品目录。
$RepositoryLicenses = Join-Path $Root 'licenses'
New-Item -ItemType Directory -Path $RepositoryLicenses -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $ExtractRoot 'LICENSE.txt') -Destination (Join-Path $RepositoryLicenses 'Microsoft.Web.WebView2-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $ExtractRoot 'NOTICE.txt') -Destination (Join-Path $RepositoryLicenses 'Microsoft.Web.WebView2-NOTICE.txt') -Force

if (Test-Path -LiteralPath $OutputDirectory) {
    Remove-Item -LiteralPath $OutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$Source = Get-Content -LiteralPath (Join-Path $Root 'src\DanmakuOverlay.cs') -Raw
$References = @(
    'PresentationCore',
    'PresentationFramework',
    'WindowsBase',
    'System.Xaml',
    'System.Drawing',
    'System.Core',
    (Join-Path $ExtractRoot 'lib\net462\Microsoft.Web.WebView2.Core.dll'),
    (Join-Path $ExtractRoot 'lib\net462\Microsoft.Web.WebView2.Wpf.dll')
)

$ExePath = Join-Path $OutputDirectory 'DanmakuOverlay.exe'
Write-Host '正在编译透明弹幕姬……'
Add-Type -TypeDefinition $Source -ReferencedAssemblies $References -OutputAssembly $ExePath -OutputType WindowsApplication

Copy-Item -LiteralPath (Join-Path $ExtractRoot 'lib\net462\Microsoft.Web.WebView2.Core.dll') -Destination $OutputDirectory -Force
Copy-Item -LiteralPath (Join-Path $ExtractRoot 'lib\net462\Microsoft.Web.WebView2.Wpf.dll') -Destination $OutputDirectory -Force
Copy-Item -LiteralPath (Join-Path $ExtractRoot 'runtimes\win-x64\native\WebView2Loader.dll') -Destination $OutputDirectory -Force
Copy-Item -LiteralPath (Join-Path $Root 'src\启动弹幕姬.cmd') -Destination $OutputDirectory -Force
Copy-Item -LiteralPath (Join-Path $Root 'src\使用说明.txt') -Destination $OutputDirectory -Force

$OutputLicenses = Join-Path $OutputDirectory 'licenses'
New-Item -ItemType Directory -Path $OutputLicenses -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $RepositoryLicenses 'Microsoft.Web.WebView2-LICENSE.txt') -Destination $OutputLicenses -Force
Copy-Item -LiteralPath (Join-Path $RepositoryLicenses 'Microsoft.Web.WebView2-NOTICE.txt') -Destination $OutputLicenses -Force

$ZipPath = Join-Path $ReleaseDirectory "TransparentDanmakuOverlay-v$Version-win-x64.zip"
if (Test-Path -LiteralPath $ZipPath) {
    Remove-Item -LiteralPath $ZipPath -Force
}
[System.IO.Compression.ZipFile]::CreateFromDirectory($OutputDirectory, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host ''
Write-Host "构建完成：$OutputDirectory" -ForegroundColor Green
Write-Host "发布包：$ZipPath" -ForegroundColor Green
