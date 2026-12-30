param(
    [string]$Version = "",
    [string]$Configuration = "Release",
    [string]$CertificateThumbprint = "",
    [string]$InnoCompiler = "",
    [string]$DesktopRuntime = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($Version)) {
    $props = [xml](Get-Content -Raw -LiteralPath (Join-Path $root "Directory.Build.props"))
    $Version = $props.Project.PropertyGroup.Version
}
$artifacts = Join-Path $root "artifacts"
$releaseDir = Join-Path $artifacts "release"
$packageDir = Join-Path $artifacts "package"
$desktopPackage = Join-Path $packageDir "desktop"
$pluginPackage = Join-Path $packageDir "vst3"
$trainerPackage = Join-Path $packageDir "ml-trainer"

$desktopOut = Join-Path $root "GuitarToolkit.Desktop\bin\x64\$Configuration\net8.0-windows"
$pluginOut = Join-Path $root "GuitarToolkit.Plugin\bin\x64\$Configuration\net8.0-windows"
$trainerOut = Join-Path $root "tools\ml\GuitarToolkit.MLTrainer\bin\x64\$Configuration\net8.0-windows"

$desktopZip = Join-Path $releaseDir "GuitarToolkit_DESKTOP_v.$Version.zip"
$pluginZip = Join-Path $releaseDir "GuitarToolkit_VST3_v.$Version.zip"
$trainerZip = Join-Path $releaseDir "GuitarToolkit_ML_TRAINER_v.$Version.zip"

$releaseDocs = @(
    "README.md",
    "LICENSE",
    "CHANGELOG.md",
    "THIRD_PARTY_NOTICES.md",
    "docs\README.md",
    "docs\images\v2\cover.svg",
    "docs\images\v2\practice.png",
    "docs\images\v2\circle.png",
    "docs\images\v2\tuner.png",
    "docs\images\v2\voices.png",
    "docs\images\v2\metronome.png",
    "GuitarToolkit.UI\Fonts\Inter-OFL.txt",
    "GuitarToolkit.UI\Fonts\Manrope-OFL.txt",
    "docs\user\QUICK_START.md",
    "docs\user\SUPPORTED_DAWS.md",
    "docs\user\FL_STUDIO.md",
    "docs\user\REAPER.md",
    "docs\user\KNOWN_TAB_IMPORT_ISSUES.md"
)

$mlTrainerToolFiles = @(
    "evaluate_checkpoint.py",
    "eval_prompts.jsonl",
    "eval_prompts_full.jsonl",
    "export_onnx.py",
    "generate_synthetic_dataset.py",
    "inspect_checkpoint.py",
    "model.py",
    "README.md",
    "requirements.txt",
    "sample_dataset.jsonl",
    "train.py",
    "validate_dataset.py",
    "vocab.json"
)

$melodyTransformerToolFiles = @(
    "context_v3.py",
    "evaluate_checkpoint.py",
    "evolve_generation.py",
    "export_onnx.py",
    "generate_preview.py",
    "generate_synthetic_dataset.py",
    "inspect_checkpoint.py",
    "model.py",
    "README.md",
    "requirements.txt",
    "sample_dataset.jsonl",
    "train.py",
    "validate_dataset.py",
    "vocab.json",
    "vocab_v2.json",
    "vocab_v3.json"
)

Write-Host "== GuitarToolkit release build v$Version =="
Write-Host "Configuration: $Configuration"
Write-Host

if (Test-Path $releaseDir) {
    Remove-Item -LiteralPath $releaseDir -Recurse -Force
}
if (Test-Path $packageDir) {
    Remove-Item -LiteralPath $packageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $releaseDir | Out-Null
New-Item -ItemType Directory -Path $desktopPackage | Out-Null
New-Item -ItemType Directory -Path $pluginPackage | Out-Null
New-Item -ItemType Directory -Path $trainerPackage | Out-Null

Write-Host "Building solution..."
dotnet build (Join-Path $root "GuitarToolkit.sln") --configuration $Configuration --no-restore -p:Platform=x64
if ($LASTEXITCODE -ne 0) { throw "Solution build failed." }

Write-Host
Write-Host "Running tests..."
dotnet test (Join-Path $root "GuitarToolkit.sln") --configuration $Configuration --no-build -p:Platform=x64
if ($LASTEXITCODE -ne 0) { throw "Release tests failed." }

function Assert-File {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        throw "Required file was not found: $Path"
    }
}

function Find-SignTool {
    $kitsRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    if (Test-Path -LiteralPath $kitsRoot) {
        $candidate = Get-ChildItem -LiteralPath $kitsRoot -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -like "*\x64\signtool.exe" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($candidate) {
            return $candidate.FullName
        }
    }

    $command = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    return $null
}

function Sign-ReleaseFile {
    param(
        [string]$Path,
        [string]$SignTool
    )

    if ([string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
        return
    }

    Write-Host "Signing $Path"
    & $SignTool sign /fd SHA256 /sha1 $CertificateThumbprint /tr $TimestampUrl /td SHA256 $Path
    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed for $Path"
    }
}

function Sign-ReleaseDirectory {
    param([string]$Path)

    if ([string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
        return
    }

    $signTool = Find-SignTool
    if (-not $signTool) {
        throw "CertificateThumbprint was provided, but signtool.exe was not found."
    }

    Get-ChildItem -LiteralPath $Path -Recurse -File |
        Where-Object { $_.Extension -in ".exe", ".dll", ".vst3" } |
        ForEach-Object { Sign-ReleaseFile -Path $_.FullName -SignTool $signTool }
}

# The NuGet output also contains native binaries for mobile, Unix and other CPUs.
# Keep the entire Windows x64 runtime tree plus architecture-independent Windows files.
function Copy-WindowsPayload {
    param([string]$Source, [string]$Destination)
    Get-ChildItem -LiteralPath $Source | Where-Object { $_.Name -ne 'runtimes' } |
        Copy-Item -Destination $Destination -Recurse -Force
    $runtimeDir = Join-Path $Destination "runtimes"
    New-Item -ItemType Directory -Path $runtimeDir -Force | Out-Null
    foreach ($rid in @('win', 'win-x64')) {
        $path = Join-Path $Source "runtimes\$rid"
        if (Test-Path -LiteralPath $path) {
            Copy-Item -LiteralPath $path -Destination $runtimeDir -Recurse -Force
        }
    }
    Assert-File (Join-Path $runtimeDir "win-x64\native\libalphaskia.dll")
    Assert-File (Join-Path $runtimeDir "win-x64\native\onnxruntime.dll")
}

function Copy-ReleaseDocs {
    param([string]$Destination)

    foreach ($relativePath in $releaseDocs) {
        $source = Join-Path $root $relativePath
        if (Test-Path -LiteralPath $source) {
            if ($relativePath -like "docs\*") {
                $target = Join-Path $Destination $relativePath
                $targetDir = Split-Path -Parent $target
                New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
                Copy-Item -LiteralPath $source -Destination $target -Force
            }
            else {
                Copy-Item -LiteralPath $source -Destination $Destination -Force
            }
        }
        else {
            Write-Warning "Optional release document not found: $relativePath"
        }
    }
}

Write-Host
Write-Host "Checking desktop output..."
Assert-File (Join-Path $desktopOut "GuitarToolkit.Desktop.exe")
Assert-File (Join-Path $desktopOut "GuitarToolkit.Core.dll")
Assert-File (Join-Path $desktopOut "GuitarToolkit.UI.dll")
Assert-File (Join-Path $desktopOut "models\ProgressionNextTokenModel.onnx")
Assert-File (Join-Path $desktopOut "models\MelodyPhraseTransformer.onnx")
Assert-File (Join-Path $desktopOut "models\MelodyPhraseTransformer.vocab.json")

Write-Host "Checking VST3 output..."
Assert-File (Join-Path $pluginOut "GuitarToolkit.Plugin.dll")
Assert-File (Join-Path $pluginOut "GuitarToolkit.Core.dll")
Assert-File (Join-Path $pluginOut "GuitarToolkit.UI.dll")
Assert-File (Join-Path $pluginOut "AudioPlugSharp.dll")
Assert-File (Join-Path $pluginOut "AudioPlugSharpWPF.dll")
Assert-File (Join-Path $pluginOut "GuitarToolkit.PluginBridge.vst3")
Assert-File (Join-Path $pluginOut "GuitarToolkit.PluginBridge.runtimeconfig.json")
Assert-File (Join-Path $pluginOut "Ijwhost.dll")
Assert-File (Join-Path $pluginOut "models\ProgressionNextTokenModel.onnx")
Assert-File (Join-Path $pluginOut "models\MelodyPhraseTransformer.onnx")
Assert-File (Join-Path $pluginOut "models\MelodyPhraseTransformer.vocab.json")

Write-Host "Checking ML Trainer output..."
Assert-File (Join-Path $trainerOut "GuitarToolkit.MLTrainer.exe")

Write-Host
Write-Host "Creating desktop archive..."
Copy-WindowsPayload -Source $desktopOut -Destination $desktopPackage
Copy-ReleaseDocs -Destination $desktopPackage
Sign-ReleaseDirectory -Path $desktopPackage
Compress-Archive -Path (Join-Path $desktopPackage "*") -DestinationPath $desktopZip -Force

Write-Host "Creating VST3 archive..."
Copy-WindowsPayload -Source $pluginOut -Destination $pluginPackage
Copy-ReleaseDocs -Destination $pluginPackage
Sign-ReleaseDirectory -Path $pluginPackage
Compress-Archive -Path (Join-Path $pluginPackage "*") -DestinationPath $pluginZip -Force

Write-Host "Creating ML Trainer archive..."
Copy-Item -Path (Join-Path $trainerOut "*") -Destination $trainerPackage -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root "tools\ml\GuitarToolkit.MLTrainer\README.md") -Destination (Join-Path $trainerPackage "ML-TRAINER.md") -Force
$trainerToolsPackage = Join-Path $trainerPackage "progression_next_token"
New-Item -ItemType Directory -Path $trainerToolsPackage -Force | Out-Null
foreach ($fileName in $mlTrainerToolFiles) {
    $source = Join-Path $root "tools\ml\progression_next_token\$fileName"
    if (Test-Path -LiteralPath $source) {
        Copy-Item -LiteralPath $source -Destination $trainerToolsPackage -Force
    }
    else {
        Write-Warning "Optional ML Trainer tool file not found: $fileName"
    }
}
$melodyToolsPackage = Join-Path $trainerPackage "melody_phrase_transformer"
New-Item -ItemType Directory -Path $melodyToolsPackage -Force | Out-Null
foreach ($fileName in $melodyTransformerToolFiles) {
    $source = Join-Path $root "tools\ml\melody_phrase_transformer\$fileName"
    if (Test-Path -LiteralPath $source) {
        Copy-Item -LiteralPath $source -Destination $melodyToolsPackage -Force
    }
    else {
        Write-Warning "Optional Melody Transformer tool file not found: $fileName"
    }
}
Copy-ReleaseDocs -Destination $trainerPackage
Sign-ReleaseDirectory -Path $trainerPackage
Compress-Archive -Path (Join-Path $trainerPackage "*") -DestinationPath $trainerZip -Force

Write-Host
$packages = @(Get-Item $desktopZip, $pluginZip, $trainerZip)
if ($InnoCompiler -or $DesktopRuntime) {
    if (!$InnoCompiler -or !$DesktopRuntime) { throw 'Specify both InnoCompiler and DesktopRuntime.' }
    & "$root\tools\installer\Build-Installer.ps1" -Compiler $InnoCompiler -Runtime $DesktopRuntime -Version $Version
    $setup = Join-Path $releaseDir "GuitarToolkit-Setup-$Version-x64.exe"
    if ($CertificateThumbprint) { Sign-ReleaseFile -Path $setup -SignTool (Find-SignTool) }
    $packages += Get-Item -LiteralPath $setup
}
Write-Host "Release artifacts:"
$packages | Format-Table Name, Length, LastWriteTime

$checksumsPath = Join-Path $releaseDir "SHA256SUMS.txt"
$hashLines = foreach ($artifact in $packages) {
    $hash = Get-FileHash -Algorithm SHA256 -LiteralPath $artifact.FullName
    "{0}  {1}" -f $hash.Hash.ToLowerInvariant(), $artifact.Name
}
$hashLines | Set-Content -LiteralPath $checksumsPath -Encoding utf8

foreach ($artifact in $packages) {
    $hash = Get-FileHash -Algorithm SHA256 -LiteralPath $artifact.FullName
    $sidecar = "$($artifact.FullName).sha256"
    "{0}  {1}" -f $hash.Hash.ToLowerInvariant(), $artifact.Name | Set-Content -LiteralPath $sidecar -Encoding utf8
}

Write-Host
Write-Host "SHA-256 checksums:"
Get-Content -LiteralPath $checksumsPath

Write-Host
Write-Host "Done."
