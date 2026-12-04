# publicar.ps1
# Publica FurSing (autocontenido, win-x64) y, si hay Inno Setup 6, genera el instalador.
#
# Parámetros:
#   -SoloPublicar   Solo publica la app; no busca ni ejecuta Inno Setup.
#   -Portable       Además escribe un .zip portátil para llevar la app a otro equipo.
#
# Deja:
#   installer\publicado\                              La app publicada (se borra y se rehace en cada ejecución).
#   installer\salida\FurSing-<versión>-instalador.exe El instalador (solo si se encontró ISCC.exe).
#   installer\salida\FurSing-<versión>-portable.zip   El paquete portátil (solo con -Portable).
#
# La versión se lee del elemento Version de src\FurSing.App\FurSing.App.csproj.
# El script no abre ventanas, no inicia la app y no ejecuta el instalador que genera.
# Funciona desde cualquier carpeta: todas las rutas parten de la ubicación del script.

param([switch]$SoloPublicar, [switch]$Portable)

$ErrorActionPreference = 'Stop'

$raiz       = Split-Path -Parent $PSScriptRoot
$proyecto   = Join-Path $raiz 'src\FurSing.App\FurSing.App.csproj'
$carpetaPub = Join-Path $PSScriptRoot 'publicado'
$exePub     = Join-Path $carpetaPub 'FurSing.exe'
$guion      = Join-Path $PSScriptRoot 'FurSing.iss'

# --- Versión ---
if (-not (Test-Path -LiteralPath $proyecto)) {
    throw "No se encuentra el proyecto: $proyecto"
}
[xml]$xml = Get-Content -LiteralPath $proyecto -Raw -Encoding UTF8
$version = $null
foreach ($grupo in @($xml.Project.PropertyGroup)) {
    if ($null -ne $grupo -and $null -ne $grupo.Version -and -not [string]::IsNullOrWhiteSpace([string]$grupo.Version)) {
        $version = ([string]$grupo.Version).Trim()
        break
    }
}
if (-not $version) {
    throw "FurSing.App.csproj no tiene el elemento <Version>. Agrégalo (por ejemplo <Version>0.7.0</Version>) y vuelve a ejecutar."
}
Write-Host "Versión: $version"

# --- Publicación ---
if (Test-Path -LiteralPath $carpetaPub) {
    Remove-Item -LiteralPath $carpetaPub -Recurse -Force
}
Write-Host "Publicando FurSing en $carpetaPub ..."
& dotnet publish $proyecto -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=none -p:DebugSymbols=false -o $carpetaPub --nologo
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish terminó con error (código $LASTEXITCODE)."
}
if (-not (Test-Path -LiteralPath $exePub)) {
    throw "La publicación no generó $exePub."
}

# El paquete de SkiaSharp trae los símbolos de depuración de su biblioteca nativa (casi 100 MB):
# no hacen falta para ejecutar la app y no se distribuyen.
Get-ChildItem -LiteralPath $carpetaPub -Recurse -File -Filter '*.pdb' | Remove-Item -Force

# El comprobador de requisitos viaja con la app (instalador y paquete portátil) para que el
# otro equipo pueda instalar lo que le falte.
foreach ($nombre in @('ComprobarRequisitos.ps1', 'Comprobar requisitos.cmd')) {
    $origen = Join-Path $PSScriptRoot $nombre
    if (-not (Test-Path -LiteralPath $origen)) {
        throw "Falta ${origen}: es el comprobador de requisitos que se incluye en la publicación."
    }
    Copy-Item -LiteralPath $origen -Destination (Join-Path $carpetaPub $nombre) -Force
}
Write-Host "Publicación lista: $carpetaPub"

# --- Paquete portátil ---
if ($Portable) {
    $carpetaSalida = Join-Path $PSScriptRoot 'salida'
    New-Item -ItemType Directory -Path $carpetaSalida -Force | Out-Null
    $zip = Join-Path $carpetaSalida "FurSing-$version-portable.zip"
    $parcial = $zip + '.part'
    if (Test-Path -LiteralPath $parcial) { Remove-Item -LiteralPath $parcial -Force }

    $leeme = @(
        "FurSing $version - paquete portátil",
        "",
        "Qué es: FurSing listo para usar sin instalador. Lleva .NET incluido.",
        "",
        "Primero: extrae TODO el zip (clic derecho > Extraer todo). No abras nada desde dentro del zip.",
        "Si el zip vino de internet o del correo: clic derecho en el .zip > Propiedades > Desbloquear, ANTES de extraer.",
        "Si Windows muestra «Windows protegió su PC»: pulsa Más información > Ejecutar de todas formas.",
        "",
        "Antes de empezar: abre «Comprobar requisitos» (doble clic en 'Comprobar requisitos.cmd').",
        "Revisa el equipo e instala lo que falte (por ejemplo FFmpeg, que hace falta para exportar el video,",
        "o el runtime de Visual C++, que hace falta para transcribir canciones automáticamente).",
        "",
        "Para usar la app: abre FurSing.exe. No lo ejecutes como administrador.",
        "",
        "Tus datos: los ajustes se guardan en %AppData%\FurSing; no están en esta carpeta.",
        "",
        "Para quitarlo: borra esta carpeta. (Si quieres borrar también los ajustes, borra %AppData%\FurSing.)"
    ) -join "`r`n"

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $fs = [System.IO.File]::Open($parcial, [System.IO.FileMode]::Create)
    try {
        $arc = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            $baseLen = (Resolve-Path -LiteralPath $carpetaPub).Path.TrimEnd([char]92).Length + 1
            foreach ($f in (Get-ChildItem -LiteralPath $carpetaPub -Recurse -File)) {
                # Con barras normales: así lo exige el formato zip y no depende de la versión de PowerShell.
                $rel = $f.FullName.Substring($baseLen).Replace([char]92, [char]47)
                [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($arc, $f.FullName, "FurSing/$rel", [System.IO.Compression.CompressionLevel]::Optimal)
            }
            $entrada = $arc.CreateEntry('FurSing/LEEME.txt', [System.IO.Compression.CompressionLevel]::Optimal)
            $sw = New-Object System.IO.StreamWriter($entrada.Open(), (New-Object System.Text.UTF8Encoding($true)))
            try { $sw.Write($leeme) } finally { $sw.Dispose() }
        } finally {
            $arc.Dispose()
        }
    } finally {
        $fs.Dispose()
    }
    Move-Item -LiteralPath $parcial -Destination $zip -Force
    $tam = [math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 1)
    Write-Host "Paquete portátil: $zip ($tam MB)"
}

if ($SoloPublicar) {
    Write-Host "Se pidió -SoloPublicar: no se genera el instalador."
    return
}

# --- Búsqueda de ISCC.exe ---
$candidatos = @()
if (${env:ProgramFiles(x86)}) { $candidatos += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe') }
if ($env:ProgramFiles)        { $candidatos += (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe') }
if ($env:LOCALAPPDATA)        { $candidatos += (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe') }

$iscc = $null
foreach ($c in $candidatos) {
    if (Test-Path -LiteralPath $c) { $iscc = $c; break }
}
if (-not $iscc) {
    $cmd = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

if (-not $iscc) {
    Write-Host ""
    Write-Host "La app publicada está lista en: $carpetaPub"
    Write-Host "Para generar el instalador hace falta Inno Setup 6:"
    Write-Host "  https://jrsoftware.org/isdl.php"
    Write-Host "  o: winget install JRSoftware.InnoSetup"
    Write-Host "Después vuelve a ejecutar este script."
    return
}

# --- Instalador ---
Write-Host "Generando el instalador con $iscc ..."
& $iscc /Qp "/DAppVersion=$version" $guion
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe terminó con error (código $LASTEXITCODE)."
}
$instalador = Join-Path $PSScriptRoot "salida\FurSing-$version-instalador.exe"
Write-Host ""
Write-Host "Instalador generado: $instalador"
