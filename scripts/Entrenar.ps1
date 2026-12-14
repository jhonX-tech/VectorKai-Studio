# Regenera los centros del clasificador en target sin tocar el modelo en uso.
param([string]$Muestras)
$ErrorActionPreference = 'Stop'
$carpeta = $null
if ($Muestras) {
    $carpeta = (Resolve-Path -LiteralPath $Muestras).Path
    $clases = 'logo','poster','photo','pixel','binary'
    $presentes = @($clases | Where-Object {
        $subcarpeta = Join-Path $carpeta $_
        (Test-Path -LiteralPath $subcarpeta -PathType Container) -and
            (Get-ChildItem -LiteralPath $subcarpeta -File | Select-Object -First 1)
    })
    if (!$presentes.Count) { throw 'Usa subcarpetas con ejemplos en logo, poster, photo, pixel o binary.' }
}
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $salida = (New-Item -ItemType Directory -Path 'target\entrenamiento' -Force).FullName
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /codepage:65001 /r:System.Drawing.dll /out:target\entrenamiento\Muestras.exe scripts\Muestras.cs
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar el generador.' }
    & .\target\entrenamiento\Muestras.exe "$salida\disenos"
    if ($LASTEXITCODE -ne 0) { throw 'No se pudieron crear las muestras.' }
    $parametros = @('run' ,'--offline','--locked','--release','-p','vectorkai-cli','--example','train_auto','--','--designs',"$salida\disenos")
    if ($carpeta) { $parametros += @($carpeta) }
    $modelo = & cargo @parametros
    if ($LASTEXITCODE -ne 0 -or !$modelo) { throw 'Fallo del entrenamiento.' }
    $archivo = Join-Path $salida 'auto_model.rs'
    [IO.File]::WriteAllText($archivo,($modelo -join "`n")+"`n",[Text.UTF8Encoding]::new($false))
    Write-Host "Modelo generado en $archivo"
    Write-Host 'El ejecutable actual se conserva. Consulta README.md para integrar el modelo.'
}
finally { Pop-Location }
