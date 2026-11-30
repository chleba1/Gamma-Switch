$ErrorActionPreference = 'Stop'

$dist = Join-Path $PSScriptRoot 'dist'
[void][IO.Directory]::CreateDirectory($dist)
$iconPath = Join-Path $PSScriptRoot 'assets\GammaSwitch.ico'
$icon = [Convert]::ToBase64String([IO.File]::ReadAllBytes($iconPath))
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src\GammaSwitch.cs'))
$source = $source.Replace('__GAMMA_SWITCH_ICON__', $icon)

$header = @(
    'param([switch]$Check)'
    '$ErrorActionPreference = ''Stop'''
    'Add-Type -AssemblyName System.Windows.Forms, System.Drawing'
    ('Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @' + [char]39)
)
$footer = @(
    ([string][char]39 + '@')
    'if ($Check) { exit [GammaSwitch]::Main([string[]]@("--check")) }'
    '[void][GammaSwitch]::Main([string[]]@())'
)
$launcher = Join-Path $dist 'GammaSwitch.ps1'
$body = ($header + $source.TrimEnd() + $footer) -join [Environment]::NewLine
[IO.File]::WriteAllText($launcher, $body, [Text.UTF8Encoding]::new($true))

$silentLauncher = Join-Path $dist 'GammaSwitch.vbs'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GammaSwitch.vbs') -Destination $silentLauncher -Force

$installer = Join-Path $dist 'Install.ps1'
$setup = Join-Path $dist 'Install-GammaSwitch.cmd'
$releaseIcon = Join-Path $dist 'GammaSwitch.ico'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install.ps1') -Destination $installer -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install-GammaSwitch.cmd') -Destination $setup -Force
Copy-Item -LiteralPath $iconPath -Destination $releaseIcon -Force
$license = Join-Path $dist 'LICENSE'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination $license -Force
$archive = Join-Path $dist 'GammaSwitch-Windows.zip'
Compress-Archive -LiteralPath $launcher,$silentLauncher,$installer,$setup,$releaseIcon,$license -DestinationPath $archive -Force
Write-Host "Built $archive"
