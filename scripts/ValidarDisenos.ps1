# Verifica la salida real de la CLI. Los índices 60 a 67 y 148 a 155 no se usan en el entrenador.
param([string]$Motor, [switch]$IncluirValidacion, [switch]$Nuevos, [switch]$Control)
$ErrorActionPreference='Stop'
$base = Split-Path -Parent $PSScriptRoot
if (!$Motor) { $Motor = Join-Path $base 'vectorkai-cli.exe' }
$datos = Join-Path $base 'target\entrenamiento\disenos'
if (!(Test-Path -LiteralPath (Join-Path $datos 'texto\67.png'))) { throw 'Primero ejecuta scripts\Entrenar.ps1.' }
$destino = (New-Item -ItemType Directory -Path (Join-Path $base 'target\entrenamiento\resultados') -Force).FullName
$inicio = if ($IncluirValidacion) {48} else {60}
$fin=67
if ($Nuevos) {
    $inicio=if ($IncluirValidacion) {132} else {148}
    $fin=155
}
if ($Control) { $inicio=156; $fin=171 }
$perfiles = 0
$formas = 0
$aciertos = 0
$total = 0
$categorias='texto','tinta','circulo','cuadrado','hexagono','lineal','radial','sombra'
foreach ($tipo in $categorias) {
    $gradiente = $tipo -in 'lineal','radial','sombra'
    $perfil = if ($tipo -eq 'tinta') {'binary'} elseif ($gradiente) {'poster'} else {'logo'}
    foreach ($i in $inicio..$fin) {
        $nombre = '{0:D2}' -f $i
        $entrada = Join-Path $datos "$tipo\$nombre.png"
        $ruta = Join-Path $destino "$tipo-$nombre.svg"
        $log = & $Motor $entrada $ruta --preset auto --editable
        if ($LASTEXITCODE -ne 0) { throw "Error con $entrada" }
        $total++
        if ($log -match "^Auto \| $perfil \|") { $perfiles++ } else { Write-Warning "Revisar perfil $tipo $nombre" }
        [xml]$doc = Get-Content -Raw -Encoding UTF8 -LiteralPath $ruta
        $grupos = $doc.GetElementsByTagName('g')
        $ids = @($grupos | ForEach-Object { $_.GetAttribute('id') })
        $lineales = $doc.GetElementsByTagName('linearGradient').Count
        $radiales = $doc.GetElementsByTagName('radialGradient').Count
        $correcto = $grupos.Count -gt 0 -and ($log -match '^Editable \| [0-9]+$') -and
            $lineales -eq [int]($tipo -eq 'lineal') -and $radiales -eq [int]($tipo -in 'radial','sombra')
        if ($tipo -eq 'sombra') { $correcto = $correcto -and ($ids -match '^Sombra-') }
        if ($correcto) { $aciertos++ } else { Write-Warning "Revisar relleno $tipo $nombre" }
        if ($tipo -notin 'texto','tinta') {
            $esperada = if ($gradiente) { @('cuadrado','hexagono','circulo')[$i % 3] } else { $tipo }
            if ($ids -match "^$esperada-") { $formas++ } else { Write-Warning "Revisar tipo de figura en $tipo $nombre" }
        }
    }
}
"Perfil $perfiles de $total. Relleno $aciertos de $total. Geometría $formas de $(6*($fin+1-$inicio))."
"Revisar los SVG en $destino"
