param(
    [string]$Version = "",
    [ValidateSet('Debug', 'Release')][string]$Configuration = "Release",
    [string]$CertificateThumbprint = "",
    [string]$InnoCompiler = "",
    [string]$DesktopRuntime = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$props = [xml](Get-Content -Raw -LiteralPath (Join-Path $root "Directory.Build.props"))
$checkOnly = $Version -eq 'ci'
if ($Version -and !$checkOnly -and $Version -ne $props.Project.PropertyGroup.Version) {
    throw 'Set Version in Directory.Build.props. File names must match the assemblies.'
}
$Version = [string]$props.Project.PropertyGroup.Version
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a numeric major.minor.patch version.' }
if ($DesktopRuntime -and !$InnoCompiler) { throw 'Specify InnoCompiler with DesktopRuntime.' }
$artifacts = Join-Path $root 'artifacts'
$stage = Join-Path $artifacts ('.stage-' + [guid]::NewGuid().ToString('N'))
$releaseDir = Join-Path $stage 'release'
$packageDir = Join-Path $stage 'package'
$desktopPackage = Join-Path $packageDir 'desktop'
$pluginPackage = Join-Path $packageDir 'vst3'
$trainerPackage = Join-Path $packageDir 'ml-trainer'
$build = Join-Path $stage 'build'
$desktopOut = "$build\bin\GuitarToolkit.Desktop\$Configuration"
$pluginOut = "$build\bin\GuitarToolkit.Plugin\$Configuration"
$trainerOut = "$build\bin\GuitarToolkit.MLTrainer\$Configuration"

$desktopZip = Join-Path $releaseDir "Guitar-Toolkit_DESKTOP_v.$Version.zip"
$pluginZip = Join-Path $releaseDir "Guitar-Toolkit_VST3_v.$Version.zip"
$trainerZip = Join-Path $releaseDir "Guitar-Toolkit_ML_TRAINER_v.$Version.zip"

$releaseDocs = @(
    "README.md",
    "LICENSE",
    "CHANGELOG.md",
    "docs\SUPPORT.md",
    "docs\SECURITY.md",
    "THIRD_PARTY_NOTICES.md",
    "docs\README.md",
    "docs\user\README.md",
    "docs\images\v2\cover.svg",
    "docs\images\v2\practice.png",
    "docs\images\v2\jam.png",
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
            throw "Release document not found: $relativePath"
        }
    }

    # Keep user help offline. Point source-only references in the two indexes at GitHub.
    $repo = 'https://github.com/SaLiePi/Guitar-Toolkit/blob/master/'
    foreach ($index in 'README.md', 'docs\README.md') {
        $file = Join-Path $Destination $index
        $text = [IO.File]::ReadAllText($file)
        $prefix = if ($index -eq 'README.md') { '' } else { 'docs/' }
        $text = [regex]::Replace($text, '\]\(((?:maintainer|releases|docs/maintainer|docs/releases|tools/ml)/[^)]+)\)', "]($repo$prefix" + '$1)')
        $text = [regex]::Replace($text, '\]\((?:\.\./)?((?:AGENTS|\.github/(?:CODE_OF_CONDUCT|CONTRIBUTING))\.md)\)', "]($repo" + '$1)')
        [IO.File]::WriteAllText($file, $text)
    }
}

function Build-Packages {
    Write-Host "== Guitar-Toolkit release build v$Version =="
    Write-Host "Configuration: $Configuration"
    Write-Host

    New-Item -ItemType Directory -Path $releaseDir | Out-Null
    New-Item -ItemType Directory -Path $desktopPackage | Out-Null
    New-Item -ItemType Directory -Path $pluginPackage | Out-Null
    New-Item -ItemType Directory -Path $trainerPackage | Out-Null

    Write-Host "Building solution..."
    dotnet build (Join-Path $root "GuitarToolkit.sln") --configuration $Configuration --artifacts-path $build -p:Platform=x64
    if ($LASTEXITCODE -ne 0) { throw "Solution build failed." }

    Write-Host
    Write-Host "Running tests..."
    dotnet test (Join-Path $root "GuitarToolkit.sln") --configuration $Configuration --no-build --artifacts-path $build -p:Platform=x64
    if ($LASTEXITCODE -ne 0) { throw "Release tests failed." }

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
    foreach ($name in 'AudioPlugSharpWPF.dll','GuitarToolkit.PluginBridge.vst3','GuitarToolkit.PluginBridge.runtimeconfig.json','Ijwhost.dll') {
        $built = Join-Path $pluginOut $name
        $reference = Join-Path $root "GuitarToolkit.Plugin\Bridge\$name"
        Assert-File $built
        Assert-File $reference
        if ((Get-FileHash -LiteralPath $built).Hash -ne (Get-FileHash -LiteralPath $reference).Hash) {
            throw "Unexpected VST3 bridge file: $name. Check the restored package and the reference files in GuitarToolkit.Plugin\Bridge."
        }
    }
    Assert-File (Join-Path $pluginOut "models\ProgressionNextTokenModel.onnx")
    Assert-File (Join-Path $pluginOut "models\MelodyPhraseTransformer.onnx")
    Assert-File (Join-Path $pluginOut "models\MelodyPhraseTransformer.vocab.json")

    Write-Host "Checking ML Trainer output..."
    Assert-File (Join-Path $trainerOut "GuitarToolkit.MLTrainer.exe")

    Write-Host
    foreach ($file in @("$desktopOut\GuitarToolkit.Desktop.dll", "$pluginOut\GuitarToolkit.Plugin.dll", "$trainerOut\GuitarToolkit.MLTrainer.dll")) {
        if ((Get-Item -LiteralPath $file).VersionInfo.ProductVersion.Split('+')[0] -ne $Version) { throw "Version mismatch: $file" }
    }
    foreach ($file in @("$desktopOut\GuitarToolkit.Desktop.runtimeconfig.json", "$pluginOut\GuitarToolkit.PluginBridge.runtimeconfig.json", "$trainerOut\GuitarToolkit.MLTrainer.runtimeconfig.json")) {
        $config = (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json).runtimeOptions
        if ($config.tfm -ne 'net10.0' -or $config.frameworks.name -notcontains 'Microsoft.WindowsDesktop.App' -or
            ($config.frameworks | Where-Object { $_.version -notlike '10.0.*' })) { throw "Unexpected runtime: $file" }
    }
    Write-Host "Creating desktop archive..."
    Copy-WindowsPayload -Source $desktopOut -Destination $desktopPackage
    Rename-Item -LiteralPath (Join-Path $desktopPackage "GuitarToolkit.Desktop.exe") -NewName "Guitar-Toolkit.exe"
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
    if ($InnoCompiler) {
        & "$root\tools\installer\Build-Installer.ps1" -Compiler $InnoCompiler -Runtime $DesktopRuntime -Version $Version -Stage $stage
        $setup = Join-Path $releaseDir "Guitar-Toolkit-Setup-$Version-x64.exe"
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
}

function Test-ReleaseArchive {
    param([string]$Archive, [string]$Source)
    $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
    try {
        $files = @(Get-ChildItem -LiteralPath $Source -File -Recurse)
        $entries = @($zip.Entries | Where-Object { $_.Name })
        if ($entries.Count -ne $files.Count) { throw "File count mismatch in $Archive" }
        foreach ($entry in $entries) {
            $inputStream = $entry.Open()
            try { $actual = (Get-FileHash -InputStream $inputStream -Algorithm SHA256).Hash }
            finally { $inputStream.Dispose() }
            $original = Get-FileHash -LiteralPath (Join-Path $Source $entry.FullName) -Algorithm SHA256
            if ($actual -ne $original.Hash) { throw "Bad archive entry: $($entry.FullName)" }
        }
    }
    finally { $zip.Dispose() }
}

# Build beside the last verified output. Restore both directories if either rename fails.
function Publish-VerifiedPackages {
    param([string]$Destination)
    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    $previous = @()
    $installed = @()
    try {
        foreach ($name in 'package','release') {
            $target = Join-Path $Destination $name
            if (Test-Path -LiteralPath $target) {
                if ((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                    throw "Refusing to replace linked directory $target"
                }
                [IO.Directory]::Move($target, "$stage\prior-$name")
                $previous += $name
            }
            [IO.Directory]::Move("$stage\$name", $target)
            $installed += $name
        }
    }
    catch {
        foreach ($name in $installed) { [IO.Directory]::Move("$Destination\$name", "$stage\$name") }
        foreach ($name in $previous) { [IO.Directory]::Move("$stage\prior-$name", "$Destination\$name") }
        throw
    }
}

$destination = if ($checkOnly) { "$artifacts\check" } elseif (!$InnoCompiler) { "$artifacts\zip-only" } else { $artifacts }
$published = $false
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    Build-Packages
    Test-ReleaseArchive $desktopZip $desktopPackage
    Test-ReleaseArchive $pluginZip $pluginPackage
    Test-ReleaseArchive $trainerZip $trainerPackage
    Publish-VerifiedPackages $destination
    $published = $true
    Write-Host "Verified output: $destination\release"
}
finally {
    $directory = Get-Item -LiteralPath $stage
    $recovery = !$published -and (Test-Path -Path "$stage\prior-*")
    if ($recovery) { Write-Warning "Previous packages preserved in $stage" }
    elseif ($directory.Parent.FullName -eq $artifacts -and $directory.Name -match '^\.stage-[a-f0-9]{32}$' -and
            !($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $directory.FullName -Recurse -Force
    }
}
