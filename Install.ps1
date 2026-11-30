$ErrorActionPreference = 'Stop'

$release = $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $release 'GammaSwitch.ps1') -PathType Leaf)) {
    $release = Join-Path $PSScriptRoot 'dist'
}

$scriptSource = Join-Path $release 'GammaSwitch.ps1'
$launcherSource = Join-Path $release 'GammaSwitch.vbs'
$iconSource = Join-Path $release 'GammaSwitch.ico'
foreach ($source in @($scriptSource, $launcherSource, $iconSource)) {
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Missing $source. Extract the complete release or run Build.ps1 first."
    }
}

$appDirectory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'GammaSwitch'
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$shortcutPath = Join-Path $desktop 'GammaSwitch.lnk'
$installedScript = Join-Path $appDirectory 'GammaSwitch.ps1'
$installedLauncher = Join-Path $appDirectory 'GammaSwitch.vbs'
$installedIcon = Join-Path $appDirectory 'GammaSwitch.ico'

[void][IO.Directory]::CreateDirectory($appDirectory)
Copy-Item -LiteralPath $scriptSource -Destination $installedScript -Force
Copy-Item -LiteralPath $launcherSource -Destination $installedLauncher -Force
Copy-Item -LiteralPath $iconSource -Destination $installedIcon -Force

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = Join-Path $env:SystemRoot 'System32\wscript.exe'
$shortcut.Arguments = '"{0}"' -f $installedLauncher
$shortcut.WorkingDirectory = $appDirectory
$shortcut.IconLocation = "$installedIcon,0"
$shortcut.Description = 'Open Gamma Switch'
$shortcut.Save()

Write-Host "Installed Gamma Switch. Open $shortcutPath"
