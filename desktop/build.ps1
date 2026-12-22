param(
    [switch]$Test,
    [string]$Preview = "",
    [string]$Clip = ""
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path $compiler)) { throw "The 64-bit .NET Framework compiler is missing." }
$bin = Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($bin)
$app = Join-Path $bin 'Gridiron.exe'
# Render the vector G into the executable's Windows icon, with no external assets.
Add-Type -AssemblyName System.Drawing
$ico = Join-Path $bin 'Gridiron.ico'
$bitmap = [Drawing.Bitmap]::new(64, 64)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$accent = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(128, 243, 189))
$memory = [IO.MemoryStream]::new()
try {
    $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([Drawing.Color]::FromArgb(14, 23, 32))
    $graphics.TranslateTransform(5, 9)
    $graphics.ScaleTransform(1.5, 1.5)
    $vertices = '9,0 36,0 33,7 13,7 7,23 21,23 23,18 16,18 18.5,12 34,12 27,30 0,30'
    $points = foreach ($pair in $vertices.Split(' ')) {
        $x, $y = $pair.Split(',')
        [Drawing.PointF]::new([float]$x, [float]$y)
    }
    $graphics.FillPolygon($accent, [Drawing.PointF[]]$points)
    $bitmap.Save($memory, [Drawing.Imaging.ImageFormat]::Png)
    $writer = [IO.BinaryWriter]::new([IO.File]::Create($ico))
    try {
        $writer.Write([byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0))
        $writer.Write([int]$memory.Length)
        $writer.Write([int]22)
        $writer.Write($memory.ToArray())
    } finally { $writer.Dispose() }
} finally {
    $memory.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
    $accent.Dispose()
}

$options = @("/win32icon:$ico",'/nologo','/optimize+','/platform:x64','/codepage:65001','/warn:4',"/lib:$framework\WPF",
    '/reference:System.Core.dll,System.Xaml.dll,System.Net.Http.dll,System.Web.Extensions.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll',
    "/resource:$PSScriptRoot\Room.xaml,Room.xaml")
$files = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
& $compiler @options '/target:winexe' "/out:$app" @files
if ($LASTEXITCODE -ne 0) { throw 'Gridiron build failed.' }
Write-Output "Built $app"
if ($Test) {
    $spec = Join-Path $bin 'Tests.exe'
    & $compiler @options '/target:exe' '/main:Gridiron.Tests' "/out:$spec" @files "$PSScriptRoot\tests\Tests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & $spec "preview=$Preview" "clip=$Clip"
    if ($LASTEXITCODE -ne 0) { throw 'Desktop tests failed.' }
}
