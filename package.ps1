[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$build = & (Join-Path $PSScriptRoot 'build.ps1')
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$exe = Join-Path $build 'Docklet.exe'
# The version comes from src/AssemblyInfo.cs through the built executable.
$version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
if ([string]::IsNullOrWhiteSpace($version)) { throw 'Docklet.exe has no product version.' }
$files = @(
    $exe,
    (Join-Path $build 'DockletHotkey.exe'),
    (Join-Path $PSScriptRoot 'src/Docklet.ico'),
    (Join-Path $PSScriptRoot 'README.md'),
    (Join-Path $PSScriptRoot 'LICENSE')
) | Where-Object { Test-Path -LiteralPath $_ }
$zip = Join-Path $dist "Docklet-v$version-windows.zip"
Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
Get-FileHash -Algorithm SHA256 -LiteralPath $zip
