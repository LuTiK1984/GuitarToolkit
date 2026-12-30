param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Compiler,
    [Parameter(Mandatory)][string]$Runtime
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$Compiler = (Resolve-Path -LiteralPath $Compiler).Path
$Runtime = (Resolve-Path -LiteralPath $Runtime).Path
$expected = 'E5D9049668425FDF88029005B33B563CD4793D5AFC6841C9B9E1622119A06466536A60CB09708E0B6D58457C1C0C49AC415DECBA47EC7A06EBDF828AFF903F62'
if ((Get-FileHash -LiteralPath $Runtime -Algorithm SHA512).Hash -ne $expected) {
    throw 'Expected Microsoft Windows Desktop Runtime 8.0.34 win-x64.'
}
$signature = Get-AuthenticodeSignature -LiteralPath $Runtime
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
    throw 'Cannot verify the Microsoft signature.'
}
$bin = "$root\artifacts\package"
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
& $Compiler '/Qp' "/DProductVersion=$Version" "/DRuntimeFile=$Runtime" "$PSScriptRoot\GuitarToolkit.iss"
if ($LASTEXITCODE) { throw "ISCC failed ($LASTEXITCODE)" }
