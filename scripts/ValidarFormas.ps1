# Ninguna de estas 192 imágenes entra en el ajuste de los centroides o del umbral.
param([string]$Motor)
$ErrorActionPreference = 'Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Motor){$Motor=Join-Path $root 'vectorkai-cli.exe'}
$data=Join-Path $root 'target\entrenamiento\disenos'
$dest=(New-Item -Force -ItemType Directory -Path (Join-Path $root 'target\entrenamiento\control04')).FullName
$ref=@{}
foreach($line in (Get-Content (Join-Path $data 'control04.txt'))){
    $key,$values=$line.Split(' ')
    $ref[$key]=[double[]]$values
}
function Get-GeometryDistance([double]$dx,[double]$dy){[math]::Sqrt($dx*$dx+$dy*$dy)}
$rows=foreach($bucket in 'triangulo','triangulo-lineal','triangulo-radial','circulo-plano','circulo-lineal','circulo-radial'){
    $triangle=$bucket.StartsWith('triangulo')
    $radial=$bucket.EndsWith('radial')
    $linear=$bucket.EndsWith('lineal')
    $kind=if($linear -or $radial){'poster'}else{'logo'}
    foreach($i in 64..95){
        $src=Join-Path $data "$bucket\$i.png"
        $out=Join-Path $dest "$bucket-$i.svg"
        $log=& $Motor $src $out --preset auto --editable
        if ($LASTEXITCODE -ne 0){throw $src}
        [xml]$xml=Get-Content $out -Encoding UTF8 -Raw
        $groups=@($xml.GetElementsByTagName('g')|Where-Object {$_.GetAttribute('id') -notmatch '^Fondo-'})
        $item=$groups[0].FirstChild
        $shape=$groups.Count -eq 1 -and $(if($triangle){
            $item.LocalName -eq 'polygon' -and $item.GetAttribute('points').Split(' ').Count -eq 3
        }else{$item.LocalName -eq 'circle'})
        $fill=$xml.GetElementsByTagName('linearGradient').Count -eq [int]$linear -and
            $xml.GetElementsByTagName('radialGradient').Count -eq [int]$radial -and
            $groups.Count -eq 1 -and (($item.GetAttribute('fill') -like 'url(*') -eq ($linear -or $radial))
        $expected=$ref["$bucket-$i"]
        $delta=[double]::PositiveInfinity
        if($shape -and $triangle){
            $actual=[double[]]($item.GetAttribute('points') -split '[ ,]+')
            $delta=0.0
            # Distancia máxima al vértice de referencia más próximo, sin imponer orientación.
            foreach($j in 0,2,4){
                $best=[double]::PositiveInfinity
                foreach($k in 0,2,4){
                    $d=Get-GeometryDistance ($actual[$k]-$expected[$j]) ($actual[$k+1]-$expected[$j+1])
                    $best=[math]::Min($best,$d)
                }
                $delta=[math]::Max($delta,$best)
            }
        }elseif($shape){
            $pos=Get-GeometryDistance ([double]$item.cx-$expected[0]) ([double]$item.cy-$expected[1])
            $delta=[math]::Max($pos,[math]::Abs([double]$item.r-$expected[2]))
        }
        [pscustomobject]@{ErrorPx=[math]::Round($delta,4);Serie=$bucket;ID=$i;Perfil=[bool]($log -match "^Auto \| $kind \|");Figura=$shape;Relleno=$fill}
    }
}
$rows|Export-Csv (Join-Path $dest 'resultados.csv') -Encoding UTF8 -NoTypeInformation
foreach($serie in ($rows|Group-Object Serie)){
    $q=$serie.Group
    "$($serie.Name) $($q.Count) | Perfil $(@($q | Where-Object Perfil).Count) | Figura $(@($q|Where-Object Figura).Count) | Relleno $(@($q|Where-Object Relleno).Count) | Error máx. $(($q | Measure-Object ErrorPx -Maximum).Maximum) px"
}

if($rows.Count -ne 192 -or ($rows | Where-Object {!$_.Figura -or !$_.Relleno -or !$_.Perfil -or $_.ErrorPx -gt 2})){throw "Revisa los resultados de control04."}
