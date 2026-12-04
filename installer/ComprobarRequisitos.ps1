# ComprobarRequisitos.ps1
# Comprueba que este equipo tiene lo que FurSing necesita y, si falta algo que se puede
# instalar, lo instala.
#
# Parámetros:
#   -SoloComprobar   Solo informa: no instala, no descarga y no cambia nada.
#   -CarpetaApp      Carpeta donde está FurSing.exe (por defecto, la de este script).
#
# Códigos de salida: 0 si al final no queda nada en [FALTA] ni en [ERROR]; 1 en otro caso.
#
# Se ejecuta como usuario normal. Solo pide permisos de administrador para el único paso
# que lo necesita (instalar .NET, el Media Feature Pack o el runtime de Visual C++), y solo
# para ese paso.
# Nunca toca el PATH ni el registro por su cuenta y no borra nada que no haya creado él.
# Compatible con Windows PowerShell 5.1 (el que trae Windows 10 y 11).

param(
    [switch]$SoloComprobar,
    [string]$CarpetaApp
)

$ErrorActionPreference = 'Stop'

# --- Estado compartido ---
$script:Registro = Join-Path $env:TEMP 'FurSing-requisitos.log'
$script:ReinicioPendiente = $false

# Dirección de FFmpeg: compilación oficial enlazada desde ffmpeg.org. Se verifica con su SHA-256.
$script:UrlFfmpeg = 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip'
$script:UrlFfmpegSha = 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip.sha256'

# Bibliotecas que carga el motor de transcripción (whisper.cpp): las instala el runtime de
# Visual C++ 2015-2022 x64. La dirección es el enlace permanente de Microsoft a su instalador.
$script:DllVisualCpp = @('MSVCP140.dll', 'VCRUNTIME140.dll', 'VCRUNTIME140_1.dll', 'VCOMP140.dll')
$script:UrlVisualCpp = 'https://aka.ms/vs/17/release/vc_redist.x64.exe'

# =====================================================================
# Salida
# =====================================================================

# Escribe en pantalla y en el registro a la vez: el usuario puede mandar el archivo si algo falla.
function Write-Linea {
    param([string]$Texto, [string]$Color = 'Gray')
    Write-Host $Texto -ForegroundColor $Color
    try {
        Add-Content -LiteralPath $script:Registro -Value $Texto -Encoding UTF8
    } catch {
        # Sin registro el comprobador sigue funcionando.
    }
}

function Write-Resultado {
    param($Resultado)
    $etiqueta = switch ($Resultado.Estado) {
        'OK'    { '[ OK ]' }
        'FALTA' { '[FALTA]' }
        'AVISO' { '[AVISO]' }
        default { '[ERROR]' }
    }
    $color = switch ($Resultado.Estado) {
        'OK'    { 'Green' }
        'AVISO' { 'Yellow' }
        default { 'Red' }
    }
    Write-Linea ("{0} {1}. {2}" -f $etiqueta, $Resultado.Nombre, $Resultado.Detalle) $color
}

function New-Resultado {
    param([string]$Nombre, [string]$Estado, [string]$Detalle)
    [pscustomobject]@{ Nombre = $Nombre; Estado = $Estado; Detalle = $Detalle }
}

# =====================================================================
# Utilidades
# =====================================================================

function Get-VersionWindows {
    # CIM da el número de compilación real aunque PowerShell no tenga manifiesto de Windows 10.
    $so = Get-CimInstance -ClassName Win32_OperatingSystem
    $ver = [version]$so.Version
    [pscustomobject]@{
        Mayor    = $ver.Major
        Build    = [int]$so.BuildNumber
        Nombre   = [string]$so.Caption
        EsWin11  = ([int]$so.BuildNumber -ge 22000)
    }
}

function Get-ArquitecturaSistema {
    # PROCESSOR_ARCHITEW6432 existe solo si este PowerShell es de 32 bits sobre un Windows de 64.
    if ($env:PROCESSOR_ARCHITEW6432) { return $env:PROCESSOR_ARCHITEW6432 }
    return $env:PROCESSOR_ARCHITECTURE
}

function Test-Elevado {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($id)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Get-Winget {
    $cmd = Get-Command -Name 'winget.exe' -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

# Ejecuta un programa pidiendo administrador (una sola ventana de UAC) y devuelve su código de salida.
# Devuelve $null si el usuario cancela la petición de permisos.
function Invoke-Elevado {
    param([string]$Programa, [string]$Argumentos)
    try {
        $p = Start-Process -FilePath $Programa -ArgumentList $Argumentos -Verb RunAs -Wait -PassThru -WindowStyle Hidden
        return [int]$p.ExitCode
    } catch {
        Write-Linea "      No se obtuvieron permisos de administrador: $($_.Exception.Message)" 'Yellow'
        return $null
    }
}

# Descarga a un archivo temporal y solo al terminar lo deja en su sitio: una descarga cortada no deja nada.
function Get-ArchivoDescargado {
    param([string]$Url, [string]$Destino)
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $parcial = $Destino + '.part'
    $anterior = $ProgressPreference
    # La barra de progreso de Invoke-WebRequest hace la descarga muchísimo más lenta en PowerShell 5.1.
    $ProgressPreference = 'SilentlyContinue'
    try {
        Invoke-WebRequest -Uri $Url -OutFile $parcial -UseBasicParsing -TimeoutSec 1800
        Move-Item -LiteralPath $parcial -Destination $Destino -Force
    } catch {
        if (Test-Path -LiteralPath $parcial) { Remove-Item -LiteralPath $parcial -Force -ErrorAction SilentlyContinue }
        throw
    } finally {
        $ProgressPreference = $anterior
    }
}

# =====================================================================
# FFmpeg: búsqueda (igual que la app) y prueba del codificador
# =====================================================================

# Misma regla que FfmpegLocator.cs: carpeta ffmpeg junto a la app, junto al exe y después el PATH.
# Con -IncluirWinget mira además donde winget deja sus enlaces, que el PATH de este proceso aún no ve.
function Find-Ffmpeg {
    param([string]$Carpeta, [switch]$IncluirWinget)
    $candidatos = @(
        (Join-Path (Join-Path $Carpeta 'ffmpeg') 'ffmpeg.exe'),
        (Join-Path $Carpeta 'ffmpeg.exe')
    )
    foreach ($c in $candidatos) {
        if (Test-Path -LiteralPath $c -PathType Leaf) { return $c }
    }
    $entradas = @()
    if ($env:PATH) { $entradas += $env:PATH.Split(';') }
    if ($IncluirWinget -and $env:LOCALAPPDATA) {
        $entradas += (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Links')
    }
    foreach ($e in $entradas) {
        $entrada = $e.Trim().Trim('"')
        if ($entrada.Length -eq 0) { continue }
        # La app ignora las entradas relativas del PATH, así que aquí tampoco cuentan.
        if (-not [System.IO.Path]::IsPathRooted($entrada)) { continue }
        try {
            $c = Join-Path $entrada 'ffmpeg.exe'
            if (Test-Path -LiteralPath $c -PathType Leaf) { return $c }
        } catch {
            # Entrada del PATH con caracteres no válidos: se ignora, como hace la app.
        }
    }
    return $null
}

# Ejecuta «ffmpeg -hide_banner -encoders» y devuelve libx264, h264_mf o $null. Sin ventana y con límite de 10 s.
function Get-CodificadorH264 {
    param([string]$RutaFfmpeg)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $RutaFfmpeg
    $psi.Arguments = '-hide_banner -encoders'
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.RedirectStandardInput = $true
    $p = New-Object System.Diagnostics.Process
    $p.StartInfo = $psi
    try {
        [void]$p.Start()
        $p.StandardInput.Close()
        $salida = $p.StandardOutput.ReadToEndAsync()
        $errores = $p.StandardError.ReadToEndAsync()
        if (-not $p.WaitForExit(10000)) {
            try { $p.Kill() } catch { }
            $p.WaitForExit()
            return $null
        }
        $texto = $salida.Result
        [void]$errores.Result
        $nombres = @()
        foreach ($linea in ($texto -split "`n")) {
            $partes = @($linea -split '\s+' | Where-Object { $_ })
            if ($partes.Count -ge 2) { $nombres += $partes[1] }
        }
        if ($nombres -contains 'libx264') { return 'libx264' }
        if ($nombres -contains 'h264_mf') { return 'h264_mf' }
        return $null
    } catch {
        return $null
    } finally {
        $p.Dispose()
    }
}

# =====================================================================
# Requisitos: una función Test-Req* por requisito (comprueba y devuelve el resultado)
# =====================================================================

function Test-ReqWindows {
    $n = 'Windows 10 o 11'
    try {
        $w = Get-VersionWindows
        if ($w.Mayor -lt 10) {
            return New-Resultado $n 'ERROR' "$($w.Nombre) es anterior a Windows 10 y FurSing no funciona en él. Usa un equipo con Windows 10 (22H2) o Windows 11."
        }
        if ($w.EsWin11 -or $w.Build -ge 19045) {
            return New-Resultado $n 'OK' "$($w.Nombre) (compilación $($w.Build))."
        }
        return New-Resultado $n 'AVISO' "$($w.Nombre) (compilación $($w.Build)) es anterior a Windows 10 22H2, que es la mínima admitida; puede funcionar. Conviene actualizar Windows."
    } catch {
        return New-Resultado $n 'AVISO' "No se pudo leer la versión de Windows ($($_.Exception.Message)); se continúa."
    }
}

function Test-ReqArquitectura {
    $n = 'Sistema de 64 bits'
    try {
        $a = Get-ArquitecturaSistema
        if ($a -eq 'AMD64') { return New-Resultado $n 'OK' 'Procesador x64.' }
        if ($a -eq 'ARM64') {
            if ((Get-VersionWindows).EsWin11) {
                return New-Resultado $n 'AVISO' 'Procesador ARM64: Windows 11 ejecuta FurSing emulado (x64); irá más lento pero funciona.'
            }
            return New-Resultado $n 'ERROR' 'Procesador ARM64 con Windows 10: no ejecuta aplicaciones x64. Usa Windows 11 o un equipo x64.'
        }
        return New-Resultado $n 'ERROR' "Arquitectura '$a': FurSing necesita un Windows de 64 bits (x64)."
    } catch {
        return New-Resultado $n 'AVISO' "No se pudo determinar la arquitectura ($($_.Exception.Message)); se continúa."
    }
}

function Test-ReqArchivos {
    $n = 'Archivos de la aplicación'
    try {
        $necesarios = @('FurSing.exe', 'FurSing.dll', 'FurSing.Core.dll', 'FurSing.Rendering.dll',
                        'FurSing.Media.dll', 'libSkiaSharp.dll', 'FurSing.runtimeconfig.json')
        $faltan = @()
        foreach ($f in $necesarios) {
            if (-not (Test-Path -LiteralPath (Join-Path $script:CarpetaApp $f) -PathType Leaf)) { $faltan += $f }
        }
        if ($faltan.Count -eq 0) { return New-Resultado $n 'OK' "Completos en $script:CarpetaApp" }
        return New-Resultado $n 'ERROR' ("La copia está incompleta o la carpeta no es la de FurSing ({1}). Faltan: {0}. Vuelve a copiar la carpeta entera de FurSing." -f ($faltan -join ', '), $script:CarpetaApp)
    } catch {
        return New-Resultado $n 'ERROR' "No se pudo revisar la carpeta de la aplicación: $($_.Exception.Message)"
    }
}

# Devuelve la versión mayor del runtime de escritorio que pide la app, o $null si va incluido.
function Get-RuntimeRequerido {
    $ruta = Join-Path $script:CarpetaApp 'FurSing.runtimeconfig.json'
    $json = Get-Content -LiteralPath $ruta -Raw -Encoding UTF8 | ConvertFrom-Json
    $opciones = $json.runtimeOptions
    if ($opciones.PSObject.Properties.Name -contains 'includedFrameworks') {
        return [pscustomobject]@{ Incluido = $true; Mayor = $null }
    }
    $lista = @()
    if ($opciones.PSObject.Properties.Name -contains 'frameworks') { $lista += @($opciones.frameworks) }
    if ($opciones.PSObject.Properties.Name -contains 'framework') { $lista += @($opciones.framework) }
    $elegido = $lista | Where-Object { $_.name -eq 'Microsoft.WindowsDesktop.App' } | Select-Object -First 1
    if (-not $elegido) { $elegido = $lista | Select-Object -First 1 }
    if (-not $elegido) { throw 'FurSing.runtimeconfig.json no indica ni .NET incluido ni un framework.' }
    $mayor = ([version]([string]$elegido.version)).Major
    return [pscustomobject]@{ Incluido = $false; Mayor = $mayor }
}

function Test-ReqDotNet {
    $n = '.NET'
    try {
        $req = Get-RuntimeRequerido
        if ($req.Incluido) { return New-Resultado $n 'OK' 'Incluido en la aplicación; no hay que instalar nada.' }
        $bases = @()
        if ($env:DOTNET_ROOT) { $bases += $env:DOTNET_ROOT }
        if ($env:ProgramFiles) { $bases += (Join-Path $env:ProgramFiles 'dotnet') }
        foreach ($b in $bases) {
            $escritorio = Join-Path $b 'shared\Microsoft.WindowsDesktop.App'
            if (Test-Path -LiteralPath $escritorio) {
                $hay = Get-ChildItem -LiteralPath $escritorio -Directory -Filter "$($req.Mayor).*" -ErrorAction SilentlyContinue
                if ($hay) { return New-Resultado $n 'OK' ".NET Desktop Runtime $($req.Mayor) instalado ($($hay[0].Name))." }
            }
        }
        return New-Resultado $n 'FALTA' "Falta el .NET Desktop Runtime $($req.Mayor) (x64)."
    } catch {
        return New-Resultado $n 'ERROR' "No se pudo leer FurSing.runtimeconfig.json ($($_.Exception.Message)). Vuelve a copiar la carpeta de FurSing."
    }
}

function Test-ReqMediaFoundation {
    $n = 'Media Foundation (leer audio)'
    try {
        $sys = Join-Path $env:windir 'System32'
        $faltan = @()
        foreach ($d in @('mfplat.dll', 'mfreadwrite.dll')) {
            if (-not (Test-Path -LiteralPath (Join-Path $sys $d) -PathType Leaf)) { $faltan += $d }
        }
        if ($faltan.Count -eq 0) { return New-Resultado $n 'OK' 'Presente.' }
        return New-Resultado $n 'FALTA' ("Windows no tiene {0}: es una edición N de Windows y falta el Media Feature Pack." -f ($faltan -join ' ni '))
    } catch {
        return New-Resultado $n 'AVISO' "No se pudo comprobar Media Foundation ($($_.Exception.Message))."
    }
}

function Test-ReqFfmpeg {
    param([switch]$IncluirWinget)
    $n = 'FFmpeg con codificador H.264 (exportar video)'
    try {
        $ruta = Find-Ffmpeg -Carpeta $script:CarpetaApp -IncluirWinget:$IncluirWinget
        if (-not $ruta) {
            return New-Resultado $n 'FALTA' 'No se encontró ffmpeg.exe (ni junto a la app ni en el PATH). Sin él se puede usar FurSing, pero no exportar el video.'
        }
        $cod = Get-CodificadorH264 -RutaFfmpeg $ruta
        if ($cod) {
            # Un ffmpeg visto solo en los enlaces de winget aún no está en el PATH que heredará la app.
            $carpetaRuta = (Split-Path -Parent $ruta).TrimEnd('\')
            $enPath = $false
            foreach ($e in ($env:PATH -split ';')) {
                if ($e.Trim().Trim('"').TrimEnd('\') -ieq $carpetaRuta) { $enPath = $true }
            }
            # Comparación literal: -like trataría los corchetes de una ruta como comodines.
            $local = $carpetaRuta.StartsWith($script:CarpetaApp, [System.StringComparison]::OrdinalIgnoreCase)
            if (-not $enPath -and -not $local) {
                return New-Resultado $n 'AVISO' "FFmpeg instalado en $ruta, pero FurSing solo lo verá tras cerrar sesión de Windows y volver a entrar."
            }
            return New-Resultado $n 'OK' "$ruta ($cod)."
        }
        return New-Resultado $n 'FALTA' "El ffmpeg.exe de $ruta no tiene el codificador libx264 ni h264_mf (o no se pudo ejecutar)."
    } catch {
        return New-Resultado $n 'FALTA' "No se pudo comprobar FFmpeg ($($_.Exception.Message))."
    }
}

function Get-DllVisualCppQueFaltan {
    param([string]$Carpeta)
    $faltan = @()
    foreach ($d in $script:DllVisualCpp) {
        if (-not (Test-Path -LiteralPath (Join-Path $Carpeta $d) -PathType Leaf)) { $faltan += $d }
    }
    return ,$faltan
}

# -Carpeta existe para poder probar la comprobación con una carpeta de mentira.
function Test-ReqVisualCpp {
    param([string]$Carpeta)
    $n = 'Runtime de Visual C++ 2015-2022 x64 (transcribir canciones)'
    try {
        if ([string]::IsNullOrWhiteSpace($Carpeta)) {
            # Un PowerShell de 32 bits ve en System32 las bibliotecas de 32 bits; las de 64 están en Sysnative.
            $sistema = if ($env:PROCESSOR_ARCHITEW6432) { 'Sysnative' } else { 'System32' }
            $Carpeta = Join-Path $env:windir $sistema
        }
        $faltan = Get-DllVisualCppQueFaltan -Carpeta $Carpeta
        if ($faltan.Count -eq 0) { return New-Resultado $n 'OK' 'Presente.' }
        return New-Resultado $n 'FALTA' ("Windows no tiene {0}. Sin él se puede usar FurSing, pero no transcribir canciones automáticamente." -f ($faltan -join ', '))
    } catch {
        return New-Resultado $n 'AVISO' "No se pudo comprobar el runtime de Visual C++ ($($_.Exception.Message))."
    }
}

function Test-ReqSonido {
    $n = 'Dispositivo de sonido'
    try {
        $dispositivos = @(Get-CimInstance -ClassName Win32_SoundDevice)
        if ($dispositivos.Count -gt 0) { return New-Resultado $n 'OK' $dispositivos[0].Name }
        return New-Resultado $n 'AVISO' 'Windows no informa de ningún dispositivo de sonido: se podrá editar, pero no escuchar.'
    } catch {
        return New-Resultado $n 'AVISO' "No se pudo consultar el sonido ($($_.Exception.Message))."
    }
}

function Test-ReqFuentes {
    $n = 'Fuentes de Windows'
    try {
        $carpeta = Join-Path $env:windir 'Fonts'
        $faltan = @()
        if (-not (Test-Path -LiteralPath (Join-Path $carpeta 'segoeui.ttf'))) { $faltan += 'Segoe UI' }
        if (-not (Test-Path -LiteralPath (Join-Path $carpeta 'segmdl2.ttf'))) { $faltan += 'Segoe MDL2 Assets' }
        if ($faltan.Count -eq 0) { return New-Resultado $n 'OK' 'Segoe UI y Segoe MDL2 Assets presentes.' }
        return New-Resultado $n 'AVISO' ("Faltan: {0}. La app se verá con otra letra o con iconos en blanco." -f ($faltan -join ', '))
    } catch {
        return New-Resultado $n 'AVISO' "No se pudieron comprobar las fuentes ($($_.Exception.Message))."
    }
}

# =====================================================================
# Arreglos: una función Repair-Req* por requisito que se puede arreglar
# =====================================================================

function Repair-ReqDotNet {
    try {
        $mayor = (Get-RuntimeRequerido).Mayor
        $winget = Get-Winget
        if ($winget) {
            Write-Linea "      Instalando .NET Desktop Runtime $mayor con winget (Windows pedirá permiso de administrador)..." 'Cyan'
            & $winget install --id "Microsoft.DotNet.DesktopRuntime.$mayor" -e --silent --accept-source-agreements --accept-package-agreements | Out-Host
            Write-Linea "      winget terminó con código $LASTEXITCODE." 'Gray'
            return
        }
        $url = "https://aka.ms/dotnet/$mayor.0/windowsdesktop-runtime-win-x64.exe"
        $carpeta = Join-Path $env:TEMP ('FurSing-dotnet-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $carpeta | Out-Null
        try {
            $instalador = Join-Path $carpeta 'windowsdesktop-runtime-win-x64.exe'
            Write-Linea "      Descargando el instalador oficial de .NET $mayor (unos 55 MB)..." 'Cyan'
            Get-ArchivoDescargado -Url $url -Destino $instalador
            Write-Linea '      Instalando (Windows pedirá permiso de administrador)...' 'Cyan'
            $codigo = Invoke-Elevado -Programa $instalador -Argumentos '/install /quiet /norestart'
            if ($codigo -eq 3010) { $script:ReinicioPendiente = $true }
            Write-Linea "      El instalador terminó con código $codigo." 'Gray'
        } finally {
            Remove-Item -LiteralPath $carpeta -Recurse -Force -ErrorAction SilentlyContinue
        }
    } catch {
        Write-Linea "      No se pudo instalar .NET: $($_.Exception.Message) Instálalo a mano desde https://dotnet.microsoft.com/download/dotnet (Desktop Runtime, x64)." 'Red'
    }
}

function Repair-ReqMediaFoundation {
    try {
        Write-Linea '      Instalando el Media Feature Pack con DISM (Windows pedirá permiso de administrador; puede tardar unos minutos)...' 'Cyan'
        $dism = Join-Path $env:windir 'System32\dism.exe'
        $codigo = Invoke-Elevado -Programa $dism -Argumentos '/Online /Add-Capability /CapabilityName:Media.MediaFeaturePack~~~~0.0.1.0 /NoRestart'
        if ($codigo -eq 3010) { $script:ReinicioPendiente = $true }
        Write-Linea "      DISM terminó con código $codigo." 'Gray'
        if ($null -ne $codigo -and $codigo -ne 0 -and $codigo -ne 3010) {
            Write-Linea '      Si no se instaló, hazlo a mano: Configuración > Aplicaciones > Características opcionales > Agregar una característica > Media Feature Pack.' 'Yellow'
        }
    } catch {
        Write-Linea "      No se pudo instalar el Media Feature Pack: $($_.Exception.Message) Hazlo a mano: Configuración > Aplicaciones > Características opcionales > Agregar una característica > Media Feature Pack." 'Red'
    }
}

# Paso 1 de FFmpeg: la compilación oficial junto a la app. Devuelve $true si dejó ffmpeg.exe en su sitio.
function Install-FfmpegJuntoALaApp {
    $destino = Join-Path $script:CarpetaApp 'ffmpeg'
    $creada = $false
    $trabajo = Join-Path $env:TEMP ('FurSing-ffmpeg-' + [guid]::NewGuid().ToString('N'))
    try {
        if (-not (Test-Path -LiteralPath $destino)) {
            New-Item -ItemType Directory -Path $destino | Out-Null
            $creada = $true
        }
        New-Item -ItemType Directory -Path $trabajo | Out-Null
        $zip = Join-Path $trabajo 'ffmpeg.zip'
        Write-Linea '      Descargando FFmpeg (unos 110 MB)...' 'Cyan'
        Get-ArchivoDescargado -Url $script:UrlFfmpeg -Destino $zip

        # El archivo .sha256 trae solo el hash; si algún día trae también el nombre, se toma la primera palabra.
        $archivoSha = Join-Path $trabajo 'ffmpeg.zip.sha256'
        Get-ArchivoDescargado -Url $script:UrlFfmpegSha -Destino $archivoSha
        $esperado = ((Get-Content -LiteralPath $archivoSha -Raw).Trim() -split '\s+')[0].ToLowerInvariant()
        $real = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($esperado -notmatch '^[0-9a-f]{64}$' -or $real -ne $esperado) {
            throw 'la suma de verificación SHA-256 de la descarga no coincide; se descartó el archivo.'
        }

        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $abierto = [System.IO.Compression.ZipFile]::OpenRead($zip)
        try {
            $exe = $abierto.Entries | Where-Object { $_.FullName -match '(^|/)bin/ffmpeg\.exe$' } | Select-Object -First 1
            if (-not $exe) { throw 'el archivo descargado no contiene bin\ffmpeg.exe.' }
            $extras = @($abierto.Entries | Where-Object { $_.FullName -match '^[^/]+/(LICENSE|README\.txt)$' })
            foreach ($e in (@($exe) + $extras)) {
                $nombre = [System.IO.Path]::GetFileName($e.FullName)
                $final = Join-Path $destino $nombre
                if ((Test-Path -LiteralPath $final) -and $nombre -ne 'ffmpeg.exe') { continue }
                $parcial = $final + '.part'
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($e, $parcial, $true)
                Move-Item -LiteralPath $parcial -Destination $final -Force
            }
        } finally {
            $abierto.Dispose()
        }
        return $true
    } catch {
        Write-Linea "      No se pudo poner FFmpeg junto a la app: $($_.Exception.Message)" 'Yellow'
        if ($creada) {
            # Solo se borra lo que creó esta ejecución.
            Remove-Item -LiteralPath $destino -Recurse -Force -ErrorAction SilentlyContinue
        }
        return $false
    } finally {
        if (Test-Path -LiteralPath $trabajo) { Remove-Item -LiteralPath $trabajo -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

function Repair-ReqFfmpeg {
    try {
        # Si ya hay un ffmpeg local, la app usará ese y no otro: instalar otro no serviría de nada y no se pisa el existente.
        foreach ($c in @((Join-Path (Join-Path $script:CarpetaApp 'ffmpeg') 'ffmpeg.exe'), (Join-Path $script:CarpetaApp 'ffmpeg.exe'))) {
            if (Test-Path -LiteralPath $c) {
                Write-Linea "      Ya existe $c pero no sirve, y la app usa siempre ese. Bórralo o cámbialo por un FFmpeg completo (con libx264) y vuelve a ejecutar esto." 'Yellow'
                return
            }
        }

        Write-Linea '      Intento 1: FFmpeg oficial junto a la app (sin permisos de administrador)...' 'Cyan'
        $existiaCarpeta = Test-Path -LiteralPath (Join-Path $script:CarpetaApp 'ffmpeg')
        if (Install-FfmpegJuntoALaApp) {
            if ((Test-ReqFfmpeg).Estado -eq 'OK') { return }
            # Un ffmpeg local inservible taparía a cualquier otro (la app prefiere el local): se quita lo que se puso.
            Write-Linea '      El FFmpeg descargado no pasó la prueba; se quita para no tapar a otro.' 'Yellow'
            $d = Join-Path $script:CarpetaApp 'ffmpeg'
            if ($existiaCarpeta) { Remove-Item -LiteralPath (Join-Path $d 'ffmpeg.exe') -Force -ErrorAction SilentlyContinue } else { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue }
        }

        $winget = Get-Winget
        if ($winget) {
            Write-Linea '      Intento 2: instalar FFmpeg con winget...' 'Cyan'
            & $winget install --id Gyan.FFmpeg -e --accept-source-agreements --accept-package-agreements | Out-Host
            Write-Linea "      winget terminó con código $LASTEXITCODE. Si FurSing sigue sin encontrarlo, cierra sesión de Windows y vuelve a entrar (el PATH nuevo solo lo ven los programas que se abren después)." 'Gray'
            return
        }

        Write-Linea '      No se pudo instalar FFmpeg automáticamente. A mano: descarga una compilación de https://ffmpeg.org/download.html (sección Windows) y copia ffmpeg.exe dentro de una carpeta llamada ffmpeg junto a FurSing.exe.' 'Yellow'
    } catch {
        Write-Linea "      No se pudo instalar FFmpeg: $($_.Exception.Message) A mano: copia ffmpeg.exe dentro de una carpeta llamada ffmpeg junto a FurSing.exe." 'Red'
    }
}

function Repair-ReqVisualCpp {
    try {
        $winget = Get-Winget
        if ($winget) {
            Write-Linea '      Instalando el runtime de Visual C++ con winget (Windows pedirá permiso de administrador)...' 'Cyan'
            & $winget install --id 'Microsoft.VCRedist.2015+.x64' -e --silent --accept-source-agreements --accept-package-agreements | Out-Host
            Write-Linea "      winget terminó con código $LASTEXITCODE." 'Gray'
            if ((Test-ReqVisualCpp).Estado -eq 'OK') { return }
        }

        $carpeta = Join-Path $env:TEMP ('FurSing-vcredist-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $carpeta | Out-Null
        try {
            $instalador = Join-Path $carpeta 'vc_redist.x64.exe'
            Write-Linea '      Descargando el instalador oficial de Microsoft (unos 25 MB)...' 'Cyan'
            Get-ArchivoDescargado -Url $script:UrlVisualCpp -Destino $instalador

            # Se va a ejecutar como administrador: antes hay que saber que lo firma Microsoft y que nadie lo tocó.
            $firma = Get-AuthenticodeSignature -LiteralPath $instalador
            if ($firma.Status -ne 'Valid' -or $null -eq $firma.SignerCertificate -or $firma.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
                Write-Linea '      El archivo descargado no lleva una firma válida de Microsoft; no se ejecuta.' 'Red'
                return
            }

            Write-Linea '      Instalando (Windows pedirá permiso de administrador)...' 'Cyan'
            $codigo = Invoke-Elevado -Programa $instalador -Argumentos '/install /quiet /norestart'
            if ($codigo -eq 3010) { $script:ReinicioPendiente = $true }
            Write-Linea "      El instalador terminó con código $codigo." 'Gray'
        } finally {
            Remove-Item -LiteralPath $carpeta -Recurse -Force -ErrorAction SilentlyContinue
        }
    } catch {
        Write-Linea "      No se pudo instalar el runtime de Visual C++: $($_.Exception.Message) Instálalo a mano: busca «Visual C++ Redistributable» en la web de Microsoft y elige la versión x64." 'Red'
    }
}

# =====================================================================
# Programa principal
# =====================================================================

function Invoke-Comprobador {
    try { Set-Content -LiteralPath $script:Registro -Value ("FurSing - comprobación de requisitos - {0}" -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss')) -Encoding UTF8 } catch { }

    if ([string]::IsNullOrWhiteSpace($CarpetaApp)) { $CarpetaApp = $PSScriptRoot }
    try {
        $script:CarpetaApp = [System.IO.Path]::GetFullPath($CarpetaApp).TrimEnd('\')
    } catch {
        $script:CarpetaApp = $CarpetaApp
    }

    Write-Linea ''
    Write-Linea 'Comprobando lo que FurSing necesita en este equipo...' 'White'
    Write-Linea ''

    # Cada requisito: su comprobación y, si se puede arreglar, su arreglo.
    $requisitos = @(
        @{ Test = 'Test-ReqWindows';         Repair = $null },
        @{ Test = 'Test-ReqArquitectura';    Repair = $null },
        @{ Test = 'Test-ReqArchivos';        Repair = $null },
        @{ Test = 'Test-ReqDotNet';          Repair = 'Repair-ReqDotNet' },
        @{ Test = 'Test-ReqMediaFoundation'; Repair = 'Repair-ReqMediaFoundation' },
        @{ Test = 'Test-ReqFfmpeg';          Repair = 'Repair-ReqFfmpeg' },
        @{ Test = 'Test-ReqVisualCpp';       Repair = 'Repair-ReqVisualCpp' },
        @{ Test = 'Test-ReqSonido';          Repair = $null },
        @{ Test = 'Test-ReqFuentes';         Repair = $null }
    )

    $finales = @()
    foreach ($r in $requisitos) {
        $res = & $r.Test
        Write-Resultado $res
        $r.Resultado = $res
    }

    $faltan = @($requisitos | Where-Object { $_.Resultado.Estado -eq 'FALTA' })
    if ($faltan.Count -gt 0 -and -not $SoloComprobar) {
        Write-Linea ''
        Write-Linea 'Instalando lo que falta...' 'White'
        foreach ($r in $faltan) {
            Write-Linea ("  {0}" -f $r.Resultado.Nombre) 'White'
            if ($r.Test -eq 'Test-ReqFfmpeg' -and (@($requisitos | Where-Object { $_.Test -eq 'Test-ReqArchivos' -and $_.Resultado.Estado -eq 'ERROR' }).Count -gt 0)) {
                Write-Linea '      No se instala FFmpeg: primero hay que arreglar la carpeta de la app.' 'Yellow'
                continue
            }
            & $r.Repair | Out-Null
            # Se vuelve a comprobar para no fiarse del código de salida del instalador.
            if ($r.Test -eq 'Test-ReqFfmpeg') { $r.Resultado = Test-ReqFfmpeg -IncluirWinget } else { $r.Resultado = & $r.Test }
            Write-Resultado $r.Resultado
        }
    }

    $finales = @($requisitos | ForEach-Object { $_.Resultado })
    $nFalta = @($finales | Where-Object { $_.Estado -eq 'FALTA' }).Count
    $nError = @($finales | Where-Object { $_.Estado -eq 'ERROR' }).Count
    $nAviso = @($finales | Where-Object { $_.Estado -eq 'AVISO' }).Count

    Write-Linea ''
    if ($nFalta -eq 0 -and $nError -eq 0) {
        if ($nAviso -gt 0) {
            Write-Linea "Todo lo imprescindible está en orden ($nAviso aviso(s) arriba, no impiden usar FurSing)." 'Green'
        } else {
            Write-Linea 'Todo en orden: FurSing puede funcionar en este equipo.' 'Green'
        }
    } else {
        if ($nError -gt 0) { Write-Linea "Hay $nError problema(s) que este comprobador no puede arreglar (líneas [ERROR])." 'Red' }
        if ($nFalta -gt 0) {
            if ($SoloComprobar) {
                Write-Linea "Faltan $nFalta componente(s). Ejecuta de nuevo sin -SoloComprobar para instalarlos." 'Yellow'
            } else {
                Write-Linea "Quedan $nFalta componente(s) sin instalar (líneas [FALTA]); lee los mensajes de arriba." 'Red'
            }
        }
    }
    if ($script:ReinicioPendiente) {
        Write-Linea 'Hay que reiniciar Windows para terminar la instalación; después vuelve a ejecutar este comprobador.' 'Yellow'
    }
    Write-Linea "Registro: $script:Registro" 'Gray'

    if ($nFalta -eq 0 -and $nError -eq 0) { return 0 }
    return 1
}

# Los mensajes llevan acentos: se pide UTF-8 a la consola y se restaura al terminar.
$codificacionAnterior = $null
try {
    $codificacionAnterior = [Console]::OutputEncoding
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
} catch {
    $codificacionAnterior = $null
}

$codigoSalida = 1
try {
    $codigoSalida = @(Invoke-Comprobador)[-1]
} catch {
    Write-Linea ("Ocurrió un error inesperado: {0} Cierra esta ventana y vuelve a intentarlo; si se repite, envía el archivo {1}." -f $_.Exception.Message, $script:Registro) 'Red'
    $codigoSalida = 1
} finally {
    if ($null -ne $codificacionAnterior) {
        try { [Console]::OutputEncoding = $codificacionAnterior } catch { }
    }
}
exit $codigoSalida
