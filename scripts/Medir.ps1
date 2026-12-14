param([string]$Anterior, [string]$Actual = ".\vectorkai-cli.exe", [int]$Repeticiones = 5)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$dir = (New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot "..\target\qa") -Force).FullName
function New-ExampleRaster([int]$w,[int]$h,[string]$name,[bool]$gradient) {
    $bmp = [Drawing.Bitmap]::new($w,$h)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $bg = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,$w,$h),[Drawing.Color]::Teal,[Drawing.Color]::Coral,37.0)
    if ($gradient) { $g.FillRectangle($bg,0,0,$w,$h) } else { $g.Clear([Drawing.Color]::White) }
    $g.ScaleTransform(($w / 390.0),($h / 390.0))
    $g.FillEllipse([Drawing.Brushes]::MidnightBlue,28,28,334,334)
    $g.FillEllipse([Drawing.Brushes]::Coral,88,88,214,214)
    $g.FillRectangle([Drawing.Brushes]::White,64,168,262,54)
    $g.FillRectangle([Drawing.Brushes]::MidnightBlue,118,188,154,14)
    $g.Dispose()
    $bg.Dispose()
    $bmp.Save((Join-Path $dir "$name.png"),[Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
New-ExampleRaster 390 390 marca $false
New-ExampleRaster 1122 1402 degradado $true
$cases = @(@("marca","logo",1),@("degradado","poster",1),@("degradado","poster",2),@("degradado","poster",3),@("degradado","poster",4))
if (Test-Path "$dir\logo.png") { $cases += ,@("logo","logo",1) }
$versions = @($Actual)
if ($Anterior) { $versions = @($Anterior,$Actual) }
foreach ($case in $cases) {
    $name,$preset,$levels = $case
    $samples = @{}
    foreach ($version in $versions) { $samples[$version] = @() }
    for ($i=0; $i -le $Repeticiones; $i++) {
        foreach ($version in $versions) {
            $stem = if ($version -eq $Actual) { "actual" } else { "anterior" }
            $svg = "$dir\$($name)_$($levels)_$stem.svg"
            $result = & $version "$dir\$name.png" $svg --preset $preset --levels $levels
            if ($LASTEXITCODE -ne 0 -or $result[0] -notmatch '(\d+) ms') { throw "Fallo en $version" }
            if ($i -gt 0) { $samples[$version] += [int]$Matches[1] }
        }
    }
    foreach ($version in $versions) {
        $t = $samples[$version] | Sort-Object
        [PSCustomObject]@{ Imagen=$name; Niveles=$levels; Motor=$version; Mediana_ms=@($t)[[math]::Floor($Repeticiones/2)]; Tiempos=($t -join ',') }
    }
}
