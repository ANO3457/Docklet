[CmdletBinding()]
param([string]$Preview)
# Regenerates src\Docklet.ico from tools\IconGen.cs. Pass -Preview <png> to also write a 512 px picture.
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$wpf = @('WindowsBase', 'PresentationCore', 'PresentationFramework', 'System.Xaml') |
    ForEach-Object { if ($_ -eq 'System.Xaml') { "/reference:System.Xaml.dll" } else { "/reference:$(Join-Path $framework "WPF/$_.dll")" } }
$tmp = Join-Path ([IO.Path]::GetTempPath()) "DockIconGen-$PID"
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
try {
    $exe = Join-Path $tmp 'IconGen.exe'
    & $compiler /nologo /target:exe "/out:$exe" $wpf (Join-Path $PSScriptRoot 'IconGen.cs')
    if ($LASTEXITCODE -ne 0) { throw 'IconGen compilation failed.' }
    $ico = Join-Path $PSScriptRoot '..\src\Docklet.ico'
    if ($Preview) { & $exe $ico $Preview } else { & $exe $ico }
    if ($LASTEXITCODE -ne 0) { throw 'IconGen failed.' }
    Write-Output (Resolve-Path $ico)
}
finally { Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue }
