# Paquete de distribución. No se recorre la carpeta de usuario ni se incluyen modelos personales.
param([switch]$Probar)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $out=(New-Item -ItemType Directory -Path 'target\distribucion042' -Force).FullName
    $qa=(New-Item -ItemType Directory -Path 'target\qa' -Force).FullName
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $zip=Join-Path $out 'VectorKai-0.4.2-portatil-x64.zip'
    $exe=Join-Path $out 'VectorKai-0.4.2-Setup-x64.exe'
    $files=@('VectorKai.exe','vectorkai-cli.exe','VectorKai.bat','assets/vectorkai.ico','assets/vectorkai_icon.png',
        'pruebas/Geometria.png','pruebas/Diseno.png','pruebas/Degradados.png',
        'scripts/CapasIllustrator.jsx','scripts/vectorkai_ai.py','workflows/vectorkai_ai_preprocess.json',
        'workflows/vectorkai_ai_upscale_model.json','instalador/LEEME.txt',
        'LICENSE-MIT','LICENSE-APACHE','THIRD-PARTY-NOTICES.txt')
    if((Get-Item VectorKai.exe).VersionInfo.FileVersion -ne '0.4.2.0'){throw 'Primero ejecuta Compilar.ps1.'}
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $stream=[IO.File]::Open($zip,'Create','Write')
    try {
        $pkg=[IO.Compression.ZipArchive]::new($stream,'Create')
        try {
            foreach($f in $files){
                $name=$f.Replace('instalador/','')
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($pkg,(Resolve-Path -LiteralPath $f).Path,$name)
            }
        } finally {$pkg.Dispose()}
    } finally {$stream.Dispose()}
    $flags=@('/nologo','/target:winexe','/platform:x64','/optimize+','/warnaserror+','/codepage:65001',
        '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll','/r:System.IO.Compression.dll',
        '/win32icon:assets\vectorkai.ico',"/out:$exe","/resource:$zip,VectorKai.Package",
        '/resource:assets\Portada.png,VectorKai.Cover')
    & $csc @flags gui\Mascot.cs gui\StudioMark.cs instalador\Asistente.cs instalador\Paquete.cs
    if($LASTEXITCODE -ne 0){throw 'Error al compilar el asistente.'}
    if($Probar){
        $p=Start-Process -FilePath $exe -ArgumentList '--probar' -WorkingDirectory $qa -WindowStyle Hidden -Wait -PassThru
        if($p.ExitCode -ne 0){
            if(Test-Path "$qa\instalador-error.log"){Get-Content "$qa\instalador-error.log" -Encoding UTF8}
            throw 'Error al probar el asistente.'
        }
        Write-Host 'Instalación, accesos, protección de archivos y desinstalación en carpeta temporal OK.'
    }
    Get-FileHash $zip,$exe | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $(Split-Path -Leaf $_.Path)" } |
        Set-Content -LiteralPath "$out\SHA256SUMS.txt" -Encoding ASCII
    Get-Item $exe,$zip | Select-Object Name,Length
} finally {Pop-Location}
