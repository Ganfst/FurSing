; FurSing.iss - Instalador de FurSing (Inno Setup 6.3 o posterior).
; Normalmente se compila con publicar.ps1, que pasa /DAppVersion=<versión>.
; Para compilarlo a mano desde el IDE de Inno Setup, primero hay que tener
; installer\publicado (lo crea publicar.ps1 -SoloPublicar).
;
; Instalación por usuario (sin elevación): FurSing debe ejecutarse sin
; privilegios de administrador; si no, Windows bloquea el arrastrar archivos
; desde el Explorador a la ventana de la app.
;
; Los datos del usuario NO se tocan al desinstalar: ajustes en %AppData%\FurSing,
; copias de seguridad en %LocalAppData%\FurSing, y sus proyectos y videos.
; El desinstalador solo quita lo que puso el instalador (archivos, accesos
; directos y claves de registro de la asociación .fursing).

; Las rutas del preprocesador se dan completas a partir de la carpeta de este guion: así
; no dependen de la carpeta desde la que se lance el compilador.
#ifndef AppVersion
  #define AppVersion GetVersionNumbersString(AddBackslash(SourcePath) + "publicado\FurSing.exe")
#endif

[Setup]
; AppId fijo: identifica la instalación para actualizar y desinstalar.
; NO CAMBIARLO NUNCA. (La llave doble "{{" es el escape de Inno Setup para "{".)
AppId={{E7D959ED-7627-40BA-870F-EA96C68AAEEA}
AppName=FurSing
AppVersion={#AppVersion}
AppVerName=FurSing {#AppVersion}
DefaultDirName={autopf}\FurSing
DefaultGroupName=FurSing
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
ChangesAssociations=yes
OutputDir=salida
OutputBaseFilename=FurSing-{#AppVersion}-instalador
SetupIconFile=..\src\FurSing.App\Assets\FurSing.ico
UninstallDisplayIcon={app}\FurSing.exe
UninstallDisplayName=FurSing
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Si FurSing está abierto, pide cerrarlo antes de reemplazar sus archivos. No lo vuelve a
; abrir por su cuenta: eso lo ofrece la casilla del final del asistente.
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}
; .NET 10 no funciona en versiones anteriores a Windows 10.
MinVersion=10.0

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Los símbolos de depuración (*.pdb) no se instalan: publicar.ps1 ya los quita, y así tampoco
; entran si la carpeta se publicó a mano.
Source: "publicado\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
; FFmpeg opcional. Incluirlo es una decisión de licencias del dueño del proyecto
; (wawi.md, sección 9.3: libx264 solo viene en compilaciones GPL). Por defecto NO se
; incluye nada. Para incluirlo, copiar ffmpeg.exe (y sus archivos) en installer\ffmpeg
; antes de compilar; la app lo busca en una carpeta "ffmpeg" junto a FurSing.exe.
; Sin esa carpeta el script compila igual.
#if FileExists(AddBackslash(SourcePath) + "ffmpeg\ffmpeg.exe")
Source: "ffmpeg\*"; DestDir: "{app}\ffmpeg"; Flags: ignoreversion recursesubdirs createallsubdirs
#endif

[Icons]
Name: "{autoprograms}\FurSing"; Filename: "{app}\FurSing.exe"
Name: "{autodesktop}\FurSing"; Filename: "{app}\FurSing.exe"; Tasks: desktopicon

[Registry]
; Asociación de .fursing para el usuario que instala (HKA = HKCU en modo por usuario).
Root: HKA; Subkey: "Software\Classes\.fursing"; ValueType: string; ValueName: ""; ValueData: "FurSing.Project"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\.fursing\OpenWithProgids"; ValueType: string; ValueName: "FurSing.Project"; ValueData: ""; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\FurSing.Project"; ValueType: string; ValueName: ""; ValueData: "Proyecto de FurSing"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\FurSing.Project\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\FurSing.exe,0"
Root: HKA; Subkey: "Software\Classes\FurSing.Project\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\FurSing.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\Applications\FurSing.exe\SupportedTypes"; ValueType: string; ValueName: ".fursing"; ValueData: ""; Flags: uninsdeletekey

[UninstallDelete]
; La carpeta ffmpeg la crea el comprobador de requisitos, no el instalador: se quita al desinstalar.
Type: filesandordirs; Name: "{app}\ffmpeg"

[Run]
; Ofrece comprobar los requisitos (FFmpeg, Media Foundation...) en la última página; el
; comprobador instala lo que falte. Se abre en una ventana de consola a propósito, para que el
; usuario vea qué se instala. Casilla marcada; no se ofrece en instalaciones silenciosas.
Filename: "{app}\Comprobar requisitos.cmd"; Description: "Comprobar los requisitos de FurSing (instala lo que falte)"; Flags: postinstall skipifsilent shellexec
Filename: "{app}\FurSing.exe"; Description: "{cm:LaunchProgram,FurSing}"; Flags: nowait postinstall skipifsilent
