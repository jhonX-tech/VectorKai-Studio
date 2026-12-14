# Reabre el resultado de Compilar.ps1 -Pruebas desde una copia editable, sin usar la interfaz.
param([string]$Conversor = $env:VECTORKAI_TEST_CONVERTER)
$ErrorActionPreference='Stop'
if (!$Conversor -or !(Test-Path -LiteralPath $Conversor -PathType Leaf)) {throw 'Indica -Conversor con la ruta de vectorcraft-cli.exe.'}
$Conversor=(Resolve-Path -LiteralPath $Conversor).Path
$base=Join-Path (Split-Path -Parent $PSScriptRoot) 'target\qa'
$safe=$env:VECTORCRAFT_NO_PREFS
try {
    $env:VECTORCRAFT_NO_PREFS='1'
    foreach($name in @(('Dise'+[char]241+'o'),'Capas visibles','Geometria','Pluma')){
        $complex=$name -like 'Dise*'
        $layers=if($name -eq 'Pluma'){8}elseif($complex){19}elseif($name -eq 'Geometria'){7}else{4}
        $ramps=if($name -eq 'Pluma'){4}elseif($complex){6}elseif($name -eq 'Geometria'){4}else{3}
        foreach($suffix in @('','-AI7')){
            $source=Join-Path $base ($name+$suffix+'.ai')
            if(!(Test-Path -LiteralPath $source)) {throw "Falta $source"}
            $out=Join-Path $base ($name+$suffix+'-control.svg')
            $stats=& $Conversor --safe-mode info $source | ConvertFrom-Json
            if($LASTEXITCODE -ne 0 -or $stats.kinds.Layer -ne $layers -or $stats.info.artboards -ne 1){throw "Capas incorrectas en $source"}
            if($complex -and $stats.kinds.'Compound Path' -ne 5){throw "Trazados compuestos incorrectos en $source"}
            $log=& $Conversor --safe-mode convert $source $out --editing-data
            if($LASTEXITCODE -ne 0){throw "No se pudo reabrir $source"}
            [xml]$xml=Get-Content -LiteralPath $out -Raw -Encoding UTF8
            if(($xml.GetElementsByTagName('linearGradient').Count+$xml.GetElementsByTagName('radialGradient').Count) -ne $ramps){throw "Degradados incorrectos en $source"}
            if($name -eq 'Pluma'){
                $lines=@($xml.GetElementsByTagName('path') | Where-Object {
                    $_.GetAttribute('fill') -eq 'none' -and $_.GetAttribute('stroke') -eq '#c71585' -and
                    $_.GetAttribute('stroke-width') -eq '8' -and $_.GetAttribute('d') -cmatch 'C' -and
                    $_.GetAttribute('d') -notmatch 'z'
                })
                if($lines.Count -ne 1){throw "Trazo de pluma incorrecto en $source"}
            }
            if($complex){
                $ids=@($xml.GetElementsByTagName('g')|ForEach-Object {$_.GetAttribute('id')})
                if($ids -notcontains 'Sol' -or $ids -notcontains ('Hex'+[char]225+'gono')){throw "Nombres incorrectos en $source"}
                if(!$suffix -and $xml.GetElementsByTagName('stop').GetAttribute('stop-opacity') -notcontains '0'){throw "Sombra sin transparencia en $source"}
            }elseif($name -eq 'Capas visibles' -and !$suffix -and $xml.OuterXml -notmatch 'opacity="0\.55"'){throw "Opacidad incorrecta en $source"}
            Write-Output "$name$suffix.ai OK ($layers capas, $ramps degradados)"
        }
    }
    $textFile=Join-Path $base 'Texto.ai'
    if(Test-Path -LiteralPath $textFile){
        $stats=& $Conversor --safe-mode info $textFile | ConvertFrom-Json
        if($LASTEXITCODE -ne 0 -or $stats.kinds.Layer -ne 8 -or $stats.kinds.Type -ne 1){throw 'Falta el texto editable de Texto.ai'}
        $out=Join-Path $base 'Texto-control.svg'
        $log=& $Conversor --safe-mode convert $textFile $out --editing-data
        if($LASTEXITCODE -ne 0){throw 'Error al reabrir Texto.ai'}
        [xml]$xml=Get-Content -LiteralPath $out -Raw -Encoding UTF8
        if($xml.GetElementsByTagName('text')[0].InnerText -ne 'VectorKai 08'){throw 'Contenido OCR incorrecto'}
        Write-Output 'Texto.ai OK (8 capas, 1 texto editable)'
    }
}finally{$env:VECTORCRAFT_NO_PREFS=$safe}
