# Original SoundType keycap mark. Regenerate the checked-in assets on Windows:
# powershell -NoProfile -STA -ExecutionPolicy Bypass -File .\tools\draw-app-icon.ps1
# No runtime generation or external image libraries are needed.
# The compact artwork is redrawn at each size to keep the five bars legible.
param([string]$OutputDirectory = (Join-Path $PSScriptRoot '..\src\SoundType.App\Assets'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$drawing = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'SoundTypeMark.xaml')
$destination = [IO.Directory]::CreateDirectory($OutputDirectory).FullName

function New-SoundTypeMark([int]$Size) {
    $canvas = [Windows.Markup.XamlReader]::Parse($drawing)
    $wave = $canvas.FindName('Wave')
    $bars = [Windows.Media.GeometryGroup]::new()

    # [width, pitch, outside height, inner height, center height] in output pixels.
    # Fit each bar to its own pixel boundaries at small sizes.
    $dimensions = switch ($Size) {
        16 { 2, 3, 3, 6, 8 }
        20 { 2, 3, 4, 7, 10 }
        24 { 2, 4, 5, 9, 13 }
        28 { 3, 4, 6, 10, 15 }
        32 { 3, 5, 6, 11, 17 }
        40 { 4, 6, 8, 14, 21 }
        default { 19, 33, 46, 86, 126 }
    }
    $width, $pitch, $low, $mid, $high = $dimensions
    $scale = if ($Size -le 40) { 256.0 / $Size } else { 1 }
    $heights = $high, $mid, $low
    foreach ($index in -2..2) {
        $height = $heights[[Math]::Abs($index)]
        $left = 128 / $scale + $index * $pitch - $width / 2
        $top = 100 / $scale - $height / 2
        if ($Size -le 40) {
            $left = [Math]::Floor($left + 0.5)
            $top = [Math]::Floor($top + 0.5)
        }
        $barWidth = $width
        if ($Size -eq 16 -and [Math]::Abs($index) -eq 2) {
            # Reserve one dark pixel between the outer bars and the bevel.
            $barWidth = 1
            if ($index -lt 0) { $left++ }
        }
        $rect = [Windows.Rect]::new(($left*$scale), ($top*$scale), ($barWidth*$scale), ($height*$scale))
        $radius = $barWidth * $scale / 2
        [void]$bars.Children.Add([Windows.Media.RectangleGeometry]::new($rect, $radius, $radius))
    }

    if ($Size -gt 32) {
        $glow = [Windows.Shapes.Path]::new()
        $glow.Data = $bars
        $glow.Fill = $canvas.Resources['Bars']
        $glow.Opacity = 0.35
        $glow.Effect = [Windows.Media.Effects.BlurEffect]::new()
        $glow.Effect.Radius = 18
        [void]$wave.Children.Add($glow)
    }
    $shape = [Windows.Shapes.Path]::new()
    $shape.Data = $bars
    $shape.Fill = $canvas.Resources['Bars']
    [void]$wave.Children.Add($shape)

    # Render with supersampling, then write a 96 dpi PNG at the exact target size.
    $canvas.Measure([Windows.Size]::new(256, 256))
    $canvas.Arrange([Windows.Rect]::new(0, 0, 256, 256))
    $canvas.UpdateLayout()
    $samples = if ($Size -lt 128) { 8 } elseif ($Size -lt 512) { 4 } else { 2 }
    $pixels = $Size * $samples
    $dpi = 96 * $pixels / 256
    $format = [Windows.Media.PixelFormats]::Pbgra32
    $frame = [Windows.Media.Imaging.RenderTargetBitmap]::new($pixels, $pixels, $dpi, $dpi, $format)
    $frame.Render($canvas)
    $reduction = [Windows.Media.ScaleTransform]::new((1/$samples), (1/$samples))
    $smaller = [Windows.Media.Imaging.TransformedBitmap]::new($frame, $reduction)
    $bytes = [byte[]]::new($Size * $Size * 4)
    $smaller.CopyPixels($bytes, ($Size * 4), 0)
    $result = [Windows.Media.Imaging.BitmapSource]::Create($Size, $Size, 96, 96, $format, $null, $bytes, ($Size * 4))
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($result))
    $stream = [IO.MemoryStream]::new()
    try {
        $png.Save($stream)
        return ,$stream.ToArray()
    } finally {
        $stream.Dispose()
    }
}

$frames = [ordered]@{}
foreach ($size in 16, 20, 24, 28, 32, 40, 48, 64, 96, 128, 256) {
    $data = New-SoundTypeMark $size
    $frames.Add("$size", $data)
    if ($size -in 16, 24, 32, 48, 64, 128, 256) {
        [IO.File]::WriteAllBytes((Join-Path $destination "SoundTypeLogo-$size.png"), $data)
    }
}
[IO.File]::WriteAllBytes((Join-Path $destination 'SoundTypeLogo.png'), (New-SoundTypeMark 1024))

# An ICO stores a six-byte header, a 16-byte directory entry per size, then the PNGs.
$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $destination 'SoundType.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($entry in $frames.GetEnumerator()) {
        $dimension = [byte]([int]$entry.Key % 256)
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$entry.Value.Length)
        $writer.Write([uint32]$offset)
        $offset += $entry.Value.Length
    }
    foreach ($data in $frames.Values) { $writer.Write([byte[]]$data) }
} finally {
    $writer.Dispose()
}
# Verify all frames through the same WPF decoder used by the application.
$inputStream = [IO.File]::OpenRead((Join-Path $destination 'SoundType.ico'))
try {
    $decoder = [Windows.Media.Imaging.IconBitmapDecoder]::new($inputStream,
        [Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,
        [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
    $sizes = $decoder.Frames | ForEach-Object { $_.PixelWidth }
    if (($sizes -join ',') -ne ($frames.Keys -join ',')) {
        throw 'The generated icon is missing one or more of its intended sizes.'
    }
} finally {
    $inputStream.Dispose()
}

Write-Output "Wrote the SoundType logo family and $($frames.Count)-size icon to $destination."
