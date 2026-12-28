# Windows x64. -Offline usa los paquetes ya descargados por Cargo.
param([switch]$Offline, [switch]$Pruebas)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $csc)) { throw "Instala .NET Framework 4.x para Windows." }
    $options = @('--locked')
    if ($Offline) { $options += '--offline' }
    foreach ($app in @('VectorKai','vectorkai-cli')) {
        $running = Get-Process -Name $app -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$PSScriptRoot\$app.exe" }
        if ($running) { throw "Cierra $app antes de compilar." }
    }
    if ($Pruebas) {
        cargo fmt --all -- --check
        if ($LASTEXITCODE -ne 0) { throw "Revisa rustfmt." }
        cargo test --workspace @options
        if ($LASTEXITCODE -ne 0) { throw "Error en las pruebas del motor." }
        cargo clippy --workspace --all-targets @options -- -D warnings
        if ($LASTEXITCODE -ne 0) { throw "Error en Clippy." }
    }
    # Evitar que los mensajes internos de Rust publiquen rutas locales del equipo de compilación.
    $originalFlags=$env:CARGO_ENCODED_RUSTFLAGS
    try {
        $sep=[char]31
        $flagsRust=if($originalFlags){@($originalFlags)}elseif($env:RUSTFLAGS){@($env:RUSTFLAGS -split '\s+' | Where-Object {$_})}else{@()}
        $remap=@("--remap-path-prefix=$PSScriptRoot=./vectorkai")
        if($env:USERPROFILE){$remap+="--remap-path-prefix=$env:USERPROFILE=./usuario"}
        if($env:CARGO_HOME){$remap+="--remap-path-prefix=$env:CARGO_HOME=./cargo"}
        $env:CARGO_ENCODED_RUSTFLAGS=(@($flagsRust | Where-Object {$_})+$remap) -join $sep
        cargo build --release -p vectorkai-cli @options
    } finally {
        $env:CARGO_ENCODED_RUSTFLAGS=$originalFlags
    }
    if ($LASTEXITCODE -ne 0) { throw "No se pudo compilar el motor." }
    $flags = @('/nologo','/codepage:65001','/warnaserror+','/optimize+','/r:System.dll',
        '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Xml.Linq.dll','/r:System.Xml.dll','/win32icon:assets\vectorkai.ico','/resource:assets\Portada.png,VectorKai.Marca','/resource:gui\Idiomas.tsv,VectorKai.Idiomas')
    foreach($doc in 'LICENSE-MIT','LICENSE-APACHE','THIRD-PARTY-NOTICES.txt'){
        $flags += "/resource:$doc,VectorKai.$doc"
    }
    $flags += @('System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime') | ForEach-Object {
        '/r:' + (Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\$_\*\$_.dll" | Select-Object -First 1).FullName
    }
    $metadata = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1
    if (!$metadata) {throw "Instala Windows 10/11 SDK con Windows.winmd para compilar el OCR."}
    $flags += '/r:' + $metadata.FullName
    $sources = @('gui\LayerModel.cs','gui\Recognition.cs','gui\LocalOcr.cs','gui\TextEditor.cs','gui\ReviewText.cs','gui\AiClassic.cs','gui\AiExport.cs','gui\Studio.cs','gui\Production.cs','gui\ProductionWindow.cs','gui\CutPlan.cs','gui\Centerline.cs','gui\Project.cs','gui\LayerTools.cs','gui\Simplify.cs','gui\Idioma.cs','gui\Transformar.cs','gui\Mascot.cs','gui\Glyph.cs','gui\StudioMark.cs','gui\Brand.cs','gui\Inspector.cs','gui\UiKit.cs','gui\MainShell.cs','gui\Licenses.cs','gui\VectorCanvas.cs','gui\SvgPreview.cs','gui\Edits.cs','gui\PenGeometry.cs','gui\PenTool.cs','gui\Nodes.cs','gui\ColorEditor.cs','gui\HostHelpers.cs','gui\Learning.cs','gui\VectorKaiHost.cs')
    $sources += Get-ChildItem -Path 'KaiEngire_for_vector\*.cs' | ForEach-Object FullName
    & $csc /target:winexe /out:target\release\VectorKai.exe @flags @sources
    if ($LASTEXITCODE -ne 0) { throw "No se pudo compilar la interfaz." }
    & $csc /target:exe /main:VectorKai.Ui.SvgPreview /out:target\release\EntrenarCapas.exe @flags @sources scripts\EntrenarCapas.cs
    if ($LASTEXITCODE -ne 0) { throw "No se pudo compilar el entrenador de capas." }
    if ($Pruebas) {
        & .\scripts\Medir.ps1 -Actual .\target\release\vectorkai-cli.exe -Repeticiones 1
        if ($LASTEXITCODE -ne 0) { throw "Fallo al crear ejemplos." }
        Copy-Item -LiteralPath .\target\release\vectorkai-cli.exe -Destination .\target\qa\vectorkai-cli.exe
        & $csc /target:exe /main:UiSmoke /out:target\qa\UiSmoke.exe @flags @sources tests\UiSmoke.cs
        if ($LASTEXITCODE -ne 0) { throw "No se pudieron compilar las pruebas de interfaz." }
        & .\target\qa\UiSmoke.exe
        if ($LASTEXITCODE -ne 0) { throw "Error de interfaz." }
    }
    Copy-Item -LiteralPath .\target\release\VectorKai.exe,.\target\release\vectorkai-cli.exe -Destination .
    Write-Host "VectorKai listo en $PSScriptRoot"
}
finally { Pop-Location }
