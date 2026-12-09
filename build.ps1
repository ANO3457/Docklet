[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x compiler not found.' }
$source = Join-Path $PSScriptRoot 'src'
$output = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$references = @('System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions', 'System.Xaml', 'Microsoft.CSharp', 'System.IO.Compression', 'System.IO.Compression.FileSystem') |
    ForEach-Object { "/reference:$_.dll" }
$references += @('WindowsBase','PresentationCore','PresentationFramework') |
    ForEach-Object { "/reference:$(Join-Path $framework "WPF/$_.dll")" }
$files = Get-ChildItem -LiteralPath $source -Filter '*.cs' | Select-Object -ExpandProperty FullName
$icon = Join-Path $source 'Docklet.ico'
& $compiler /nologo /optimize+ /target:winexe "/win32icon:$icon" "/out:$output\Docklet.exe" $references $files
if ($LASTEXITCODE -ne 0) { throw 'Docklet compilation failed.' }
$helper = Join-Path $source 'helper\GlobalToggle.cs'
& $compiler /nologo /optimize+ /target:winexe "/win32icon:$icon" /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll "/out:$output\DockletHotkey.exe" $helper (Join-Path $source 'Localization.cs') (Join-Path $source 'AssemblyInfo.cs')
if ($LASTEXITCODE -ne 0) { throw 'Hotkey helper compilation failed.' }
Write-Output $output
