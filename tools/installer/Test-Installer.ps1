param(
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$Package
)
$ErrorActionPreference = 'Stop'
if ((Split-Path -Leaf $Setup) -ne 'GuitarToolkit-InstallerTest.exe') {
    throw 'Only use the isolated TestRoot build for this check.'
}
$testDir = Split-Path -Parent $Setup
$desktop = Join-Path $testDir 'Desktop'
$vst = Join-Path $testDir 'VST3\GuitarToolkit'
$plugin = "$vst\GuitarToolkit.Plugin.dll"
$app = "$desktop\GuitarToolkit.Desktop.dll"
$marker = "$desktop\unmanaged.txt"
$uninstall = "$desktop\unins000.exe"

function Invoke-TestSetup([string]$Mode, [switch]$Reject) {
    $log = "$testDir\setup-$Mode.log"
    $process = Start-Process -FilePath $Setup -PassThru -Wait -WindowStyle Hidden -ArgumentList @(
        '/VERYSILENT','/NORESTART','/SUPPRESSMSGBOXES','/LANG=en',"/TYPE=$Mode","/LOG=""$log"""
    )
    if ($Reject) {
        if ($process.ExitCode -eq 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'A newer Guitar-Toolkit version' -Quiet)) {
            throw 'The installer did not reject a newer component.'
        }
    } elseif ($process.ExitCode -ne 0) {
        Get-Content -LiteralPath $log -Tail 12
        throw "Setup failed for $Mode ($($process.ExitCode))"
    }
}

function Assert-Component([string]$Name, [string]$Target) {
    $source = Join-Path $Package $Name
    foreach ($item in Get-ChildItem -LiteralPath $source -Recurse -File) {
        $path = $Target + $item.FullName.Substring($source.Length)
        if ((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash) {
            throw "Incorrect installed file $path"
        }
    }
}

function Remove-TestInstallation {
    $process = Start-Process -FilePath $uninstall -WindowStyle Hidden -PassThru -Wait -ArgumentList '/VERYSILENT /NORESTART /SUPPRESSMSGBOXES'
    if ($process.ExitCode -or (Test-Path $app) -or (Test-Path $plugin) -or !(Test-Path $marker)) {
        throw 'Uninstall failed or removed an unmanaged file.'
    }
}

New-Item -ItemType Directory -Path $desktop | Out-Null
Set-Content -LiteralPath $marker -Value 'preserve'
foreach ($mode in 'desktop','vst','full') {
    Invoke-TestSetup $mode
    if ((Test-Path $app) -ne ($mode -ne 'vst') -or (Test-Path $plugin) -ne ($mode -ne 'desktop')) {
        throw "Incorrect clean installation: $mode"
    }
    if ($mode -ne 'vst') { Assert-Component desktop $desktop }
    if ($mode -ne 'desktop') { Assert-Component vst3 $vst }
    Write-Host "Clean install verified: $mode"
    if ($mode -ne 'full') { Remove-TestInstallation }
}

# A deselected component must survive. Simulate a newer version using the SDK host.
Invoke-TestSetup desktop
Assert-Component vst3 $vst
Invoke-TestSetup vst
Assert-Component desktop $desktop
Invoke-TestSetup full
Copy-Item -LiteralPath (Get-Command dotnet.exe).Source -Destination $plugin -Force
Invoke-TestSetup full -Reject
Remove-TestInstallation
Write-Host 'Component changes, reinstall, downgrade check and uninstall passed.'
