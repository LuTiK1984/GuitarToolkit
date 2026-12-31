param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$Stage,
    [string]$Runtime
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$runtimeVersion = '10.0.16'
$expected = '1E4789B5CAE57483BF4F2F1E8FE7580E0FEC466FB440EEFD39230765B2EED77F32BCBE661CA3BC68450446FFB082798C3E628A0388F53096A738A464BF13D58D'
if (!$Runtime) {
    $file = "windowsdesktop-runtime-$runtimeVersion-win-x64.exe"
    $Runtime = Join-Path $Stage $file
    Invoke-WebRequest "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/$runtimeVersion/$file" -UseBasicParsing -OutFile $Runtime
}
$Runtime = (Resolve-Path -LiteralPath $Runtime).Path
if ((Get-FileHash -LiteralPath $Runtime -Algorithm SHA512).Hash -ne $expected) {
    throw "Expected Microsoft Windows Desktop Runtime $runtimeVersion win-x64."
}
$signature = Get-AuthenticodeSignature -LiteralPath $Runtime
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
    throw 'Cannot verify the Microsoft signature.'
}
$bin = "$Stage\package"
foreach ($path in @('desktop\GuitarToolkit.Desktop.exe','vst3\GuitarToolkit.Plugin.dll')) {
    $product = (Get-Item "$bin\$path").VersionInfo.ProductVersion.Split('+')[0]
    if ($product -ne $Version) { throw "Version mismatch for $path ($product)" }
}
# Render the application mark at the wizard's two native aspect ratios.
Add-Type -AssemblyName PresentationCore,WindowsBase
$icon = [Windows.Media.Imaging.BitmapImage]::new([Uri]"$root\GuitarToolkit.Desktop\Assets\GuitarToolkit_icon.png")
$brush = [Windows.Media.BrushConverter]::new()
foreach ($name in @('side','badge')) {
    $w = 116; $h = 116; $size = 84
    $v = [Windows.Media.DrawingVisual]::new()
    $dc = $v.RenderOpen()
    if ($name -eq 'side') {
        $w = 328; $h = 628; $size = 156
        $bg = [Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#302047'), [Windows.Media.ColorConverter]::ConvertFromString('#100d1b'), 90)
        $dc.DrawRectangle($bg,$null,[Windows.Rect]::new(0,0,$w,$h))
        foreach ($i in 0..5) {
            $pen = [Windows.Media.Pen]::new($brush.ConvertFromString('#564269'), 1+$i*.34)
            $dc.DrawLine($pen,[Windows.Point]::new(0,462+$i*22),[Windows.Point]::new($w,462+$i*22))
            $x = 40+48*$i
            $dc.DrawEllipse($brush.ConvertFromString(@('#cfacff','#72dfc4')[$i%2]),$null,[Windows.Point]::new($x,462+(5-$i)*22),9,9)
        }
    } else {
        $dc.DrawRectangle($brush.ConvertFromString('#171222'),$null,[Windows.Rect]::new(0,0,$w,$h))
    }
    $dc.DrawImage($icon,[Windows.Rect]::new(($w-$size)/2,($h-$size)*.38,$size,$size))
    $dc.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($w,$h,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($v)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $file = [IO.File]::Create("$bin\$name.png")
    try { $encoder.Save($file) } finally { $file.Dispose() }
}
$options = @("/DProductVersion=$Version", "/DRuntimeFile=$Runtime", "/DRuntimePatch=$(([version]$runtimeVersion).Build)", "/DPackage=$bin")
& $Compiler /Q @options "/DOutput=$Stage\release" "$PSScriptRoot\GuitarToolkit.iss"
if ($LASTEXITCODE) { throw "ISCC failed ($LASTEXITCODE)" }
$setup = Get-Item -LiteralPath "$Stage\release\GuitarToolkit-Setup-$Version-x64.exe"
$info = $setup.VersionInfo
if ("$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart)" -ne $Version -or $info.FilePrivatePart -ne 0) {
    throw "Setup version mismatch: $($info.FileVersion)"
}

# Same payload, no elevated writes or system runtime installation during tests.
$test = New-Item -ItemType Directory -Path "$Stage\test"
& $Compiler /Q @options "/DOutput=$test" "/DTestRoot=$test" "$PSScriptRoot\GuitarToolkit.iss"
if ($LASTEXITCODE) { throw "Test setup compilation failed ($LASTEXITCODE)" }
& "$PSScriptRoot\Test-Installer.ps1" -Setup "$test\GuitarToolkit-InstallerTest.exe" -Package $bin
