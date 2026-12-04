# FurSing — Especificación funcional y técnica (Windows)

> **Origen de este documento.** La parte funcional (secciones 3 a 5) sale del análisis de la transcripción de un tutorial en video sobre una aplicación comercial para crear karaokes. La transcripción la nombra "Míico" o "médico" y el análisis original la llamó "Míko Karaoke"; el nombre real no está confirmado (probablemente MidiCo). En este documento se la llama **la app de referencia**.
>
> FurSing toma ese flujo de trabajo como referencia funcional y se construye como aplicación propia: nombre, marca, recursos gráficos y formato de archivo propios, y sin sistema de licencias.

---

# 1. Objetivo y alcance

**FurSing** es una aplicación de escritorio para **Windows** que crea videos de karaoke: el usuario carga un audio y la letra, marca el inicio de cada palabra con la barra espaciadora mientras suena la canción, corrige los tiempos en una línea de tiempo, define el estilo visual y exporta un MP4.

**Dentro del alcance (v1):**

1. Proyecto con metadatos (título, artista, álbum), guardar y abrir.
2. Carga de audio y de letra.
3. Sincronización por pulsación, palabra por palabra.
4. Ajuste fino en línea de tiempo (mover y redimensionar palabras y frases).
5. Estilo visual: fondo (imagen, varias imágenes o video en bucle), colores, fuente y su estilo avanzado, alineación, líneas visibles, tarjeta de título, transiciones y efectos de palabra.
6. Exportación a MP4 (H.264 + AAC).
7. Importar subtítulos y letras con tiempos (SRT, VTT, ASS/SSA, LRC y texto).
8. Transcripción automática del audio con un programa externo (whisper.cpp), como borrador.

**Fuera del alcance (v1):**

- Licencias, activación en línea o límite de dispositivos.
- Sincronización automática que sustituya a la manual: la transcripción automática entrega un borrador cuyos tiempos hay que revisar (ver 4.2.9).
- macOS, Linux, web o móvil.
- Pistas MIDI, formatos de karaoke heredados (CDG, KAR) y reproductor de karaoke en vivo.

---

# 2. Plataforma objetivo: Windows

## 2.1. Requisitos de plataforma

| Aspecto | Definición |
|---|---|
| Sistema operativo | Windows 11; mínimo Windows 10 22H2 |
| Arquitectura | x64 |
| Tipo de aplicación | Escritorio nativo, una ventana principal |
| Permisos | Usuario estándar. La app no pide elevación en ningún momento |
| Conexión | No requiere internet. Solo la transcripción automática descarga, una vez y con permiso del usuario, su programa y su modelo (ver 4.2.9) |
| Runtime de C++ | La transcripción automática necesita el runtime de Visual C++ 2015–2022 (x64); el resto de la app no |

## 2.2. Stack tecnológico

| Área | Elección | Motivo |
|---|---|---|
| Lenguaje y runtime | C# sobre .NET 10 (LTS), `net10.0-windows` | Versión con soporte largo; integración directa con las API de Windows |
| Interfaz | WPF con MVVM (`CommunityToolkit.Mvvm`) | Maduro, bien documentado, bueno para controles dibujados a medida como la línea de tiempo. Sobre el tema Fluent de WPF, FurSing aplica su propia paleta en modo claro u oscuro (4.1.3); no usa el color de énfasis de Windows |
| Audio | NAudio sobre WASAPI | Reproducción de baja latencia y posición de reproducción fiable; decodifica MP3, WAV, M4A y FLAC con los códecs de Windows |
| Dibujo del karaoke y de la línea de tiempo | SkiaSharp, con un control anfitrión propio para WPF (`SkiaSharp.Views.WPF` exige Windows 10 2004 y arrastra dependencias de .NET Framework) | El mismo código dibuja la vista previa y los fotogramas del export, así que lo que se ve es lo que se exporta |
| Codificación de video | FFmpeg (`ffmpeg.exe` distribuido junto a la app) | H.264 + AAC en MP4, con codificadores por hardware opcionales. También decodifica el video de fondo |
| Transcripción automática | whisper.cpp (`whisper-cli.exe`) como programa externo, nunca como biblioteca dentro de la app | Un proceso aparte con prioridad baja deja en paz el trabajo en primer plano, se cancela al instante y, si falla, no tumba la app |
| Persistencia | `System.Text.Json` | Formato de proyecto legible y versionable |
| Pruebas | xUnit sobre el núcleo | El modelo y las reglas de tiempo se prueban sin interfaz |
| Distribución | `dotnet publish` autocontenido + instalador Inno Setup (guiones en `installer/`) | No obliga al usuario a instalar .NET |

## 2.3. Estructura de la solución

```
FurSing.sln
├─ src/
│  ├─ FurSing.Core/        Modelo, tokenizador, reglas de tiempo, lectura y escritura del proyecto, lectura de subtítulos, reglas de la transcripción. Sin UI.
│  ├─ FurSing.Rendering/   Dibujo del karaoke con SkiaSharp: letra, tarjeta de título, transiciones, efectos y fondos. Lo usan la vista previa y el export.
│  ├─ FurSing.Media/       Reproducción de audio (NAudio/WASAPI), forma de onda, canal de export a FFmpeg, video de fondo y programa de transcripción con sus descargas.
│  └─ FurSing.App/         Aplicación WPF: vistas, viewmodels, línea de tiempo, tema y ajustes.
├─ tests/                  Un proyecto de pruebas por cada proyecto de src/.
└─ installer/              Guion de publicación (publicar.ps1) y guion del instalador (FurSing.iss).
```

Regla de dependencias: `App` usa `Media` y `Rendering`; `Media` usa `Rendering` (para la interfaz de las fuentes de fondo) y los dos usan `Core`. `Core` no depende de nada de Windows ni de UI.

## 2.4. Convenciones de Windows para toda la app

- **Rutas por defecto.** Proyectos en `Documentos\FurSing`, videos exportados en `Videos\FurSing`, preferencias en `%AppData%\FurSing\settings.json`, autoguardado en `%LocalAppData%\FurSing\autosave`, programa y modelos de la transcripción en `%LocalAppData%\FurSing\whisper`. Se resuelven con `Environment.GetFolderPath`, nunca con rutas fijas.
- **Arrastrar y soltar desde el Explorador.** Es la vía principal para cargar audio, letra, subtítulos y fondo. Solo funciona si la app corre sin elevación: Windows bloquea el arrastre desde el Explorador hacia una ventana elevada.
- **Asociación de archivo.** El instalador registra la extensión `.fursing` para el usuario que instala, sin elevación, con el identificador `FurSing.Project`; al hacer doble clic, la app recibe la ruta como argumento y abre el proyecto.
- **Atajos de teclado.** `Ctrl+N` nuevo, `Ctrl+O` abrir, `Ctrl+S` guardar, `Ctrl+Mayús+S` guardar como, `Ctrl+E` exportar, `Ctrl+,` ajustes, `Ctrl+1` a `Ctrl+6` ir a cada módulo (no actúan con la pantalla inicial a la vista ni mientras se sincroniza, y se ignoran si el foco está en un cuadro de texto), `F5` iniciar o reanudar la sincronización, `Espacio` reproducir o pausar (fuera del modo de sincronización). Durante la sincronización: `Espacio` marca la palabra, `Retroceso` deshace la última marca y `Esc` detiene. En la línea de tiempo: `Ctrl+rueda` acerca o aleja, la rueda desplaza, `←` y `→` mueven 10 ms el inicio de la palabra elegida (50 ms con `Mayús`) y `Esc` cancela un arrastre.
- **Pantallas de alta densidad.** DPI por monitor (Per-Monitor V2) declarado en el manifiesto de la app (`app.manifest`). Cuando la ventana pasa a un monitor con otra escala, la línea de tiempo se vuelve a dibujar a la densidad nueva. La resolución del video exportado no depende de la pantalla.
- **Nombres de archivo.** Al proponer el nombre del MP4 a partir del título, se eliminan los caracteres no válidos en Windows (`\ / : * ? " < > |`).
- **Proyectos recientes.** Los diez últimos proyectos abiertos o guardados, el más reciente primero. Se muestran en la pantalla inicial, en `Archivo > Abrir recientes` y en la Jump List del icono de la barra de tareas (categoría «Recientes»).

## 2.5. Entorno de desarrollo

- SDK de .NET 10: `winget install Microsoft.DotNet.SDK.10`.
- FFmpeg accesible en el `PATH` durante el desarrollo.
- Visual Studio o VS Code con C# Dev Kit.

---

# 3. Análisis general

## 3.1. Características

- **Propósito:** crear videos de karaoke de calidad sincronizando a mano la letra con el audio.
- **Problema que resuelve:** las herramientas automáticas no siempre aciertan el tiempo de cada palabra, y las apps web básicas ofrecen poca personalización visual.
- **Usuarios:** creadores de contenido, empresas de eventos, usuarios domésticos que preparan regalos personalizados, pequeños estudios.
- **Qué necesita el usuario:** control total del tiempo de cada palabra, personalización visual y un video listo para TV o redes.
- **Tipo de sistema:** herramienta de autoría; editor de karaoke con línea de tiempo.
- **Alcance de una sesión:** un proyecto, desde cero hasta el MP4 final.

## 3.2. Funcionamiento general

El usuario crea un proyecto, arrastra un audio y un archivo de texto con la letra, y activa el modo de sincronización. El audio empieza a sonar y el usuario pulsa la barra espaciadora al inicio de cada palabra. Al terminar, la línea de tiempo muestra cada palabra como una barra que se puede mover y redimensionar para corregir errores. Después se configuran el fondo, los colores y la fuente, se revisa la vista previa y se exporta el video. Como alternativa a escribir la letra y marcarla a mano, el usuario puede importar un archivo de subtítulos que ya traiga tiempos, o pedir a la app una transcripción automática del audio; en los dos casos el resultado se revisa y se corrige en la línea de tiempo.

---

# 4. Módulos

## 4.1. Gestión de proyecto

### 4.1.1. Propósito
Crear, abrir y guardar proyectos, y definir sus metadatos.

### 4.1.2. Funcionalidades

- **Nuevo proyecto.** Abre el editor vacío.
- **Abrir proyecto.** Carga un `.fursing` desde el diálogo, la lista de recientes o el doble clic en el Explorador.
- **Guardar / Guardar como.** Escribe el estado completo del trabajo para continuarlo después.
- **Metadatos.** Título, artista y álbum. Se guardan en el proyecto, se incrustan en el MP4 exportado y alimentan la tarjeta de título (4.4.8).
- **Módulos.** El trabajo se reparte en seis módulos, en el orden en que se hace: Canción, Letra, Sincronía, Estilo, Escena y Exportar. Se cambia de uno a otro con el riel de la izquierda o con `Ctrl+1` a `Ctrl+6`.
- **Ajustes.** Una ventana aparte con el tema, el icono de la aplicación, los ajustes de sincronía, las ayudas y la transcripción (ver 4.1.7).

### 4.1.3. Interfaz

- **Pantalla inicial.** Al abrir la app sin archivos ocupa el lugar del editor: el icono y el nombre, una línea que dice para qué sirve, los botones «Nuevo proyecto» y «Abrir proyecto…», la lista de recientes (nombre y carpeta de cada uno) y el recordatorio de que se pueden arrastrar archivos a la ventana. Desaparece en cuanto hay algo que editar —«Nuevo proyecto», abrir o soltar un archivo, recuperar una copia de seguridad— y no vuelve en esa sesión. Mientras se muestra, Guardar y Guardar como están desactivados: todavía no hay proyecto que guardar.
- **Distribución del editor.** La cabecera lleva la marca (logo y nombre) y el menú; debajo, una barra fina que se llena a medida que se completan los pasos de la guía y la franja de guía (ver más abajo). El cuerpo se reparte así: a la izquierda el riel de módulos (124 px) con «Ajustes» abajo del todo; a su derecha el panel del módulo elegido (304 px), la letra (260 px, 280 si la ventana tiene al menos 1234 px de ancho útil) y la vista previa. Abajo, a todo el ancho, la barra de reproducción, la cabecera de la línea de tiempo y la propia línea de tiempo (168 px de alto, 196 si la ventana tiene al menos 700 px de alto útil). Al pie, la barra de estado. La ventana no baja de 1180 × 640. A ese tamaño las páginas de Estilo y las de Escena, salvo Fondo, caben sin desplazarse; la página Letra y la de Fondo (sobre todo con varias imágenes) pueden pasar del alto del panel, que entonces se desplaza por dentro.
- **Módulos del panel.**

  | Módulo | Qué contiene |
  |---|---|
  | Canción | El audio (elegir, nombre, duración) y los «Datos de la canción (opcional)»: título, artista y álbum |
  | Letra | «Editar letra…», la tarjeta «Importar subtítulos» y la tarjeta «Transcribir audio» (4.2) |
  | Sincronía | Contador de palabras marcadas, iniciar o reanudar y detener la sincronización, y «Borrar marcas…» |
  | Estilo | Cuatro páginas: Texto, Color, Efectos y Posición (4.4.3) |
  | Escena | Tres páginas: Portada, Transiciones y Fondo (4.4.3) |
  | Exportar | Un resumen (título y duración) y el botón «Exportar video…» |

- **Riel.** Cada módulo muestra una marca de hecho cuando su paso de la guía está completo (Canción, Letra y Exportar; Sincronía cuando están hechos los pasos de sincronizar y ajustar) y un punto rojo en el módulo del paso actual. Estilo y Escena no tienen paso, así que nunca llevan ninguna de las dos. La app abre en el módulo del paso actual de la guía; el módulo y la página elegidos no se recuerdan entre sesiones. Sin proyecto, y mientras se sincroniza, el riel no deja cambiar de módulo.
- Menú `Archivo` con Nuevo, Abrir, Importar subtítulos, Abrir recientes, Guardar, Guardar como, Exportar video, Ajustes y Salir. Menú `Sincronización` con Iniciar sincronización y los dos borrados de marcas. Menú `Ayuda` con Guía de inicio y Mostrar sugerencias.
- La barra de título muestra el nombre del proyecto, con un asterisco delante cuando hay cambios sin guardar.
- **Guía de inicio.** Mientras el usuario no haya empezado nunca un proyecto, la pantalla inicial enumera los cinco pasos —elegir el audio, pegar la letra, sincronizar con Espacio, ajustar en la línea de tiempo y exportar el video— y destaca el botón «Empezar con un audio…». Después la pantalla inicial vuelve a ser la de siempre, y la guía se puede abrir cuando se quiera desde `Ayuda > Guía de inicio` (se cierra con «Entendido» o con `Esc`).
- **Franja de guía y sugerencias.** Bajo la cabecera, una franja de 56 px dice en qué paso va el proyecto —«PASO n DE 5», o «LISTO» tras exportar—, qué hacer ahora y, a la derecha, la acción que toca. La frase sale del estado del proyecto, no de un tutorial: falta el audio, falta la letra, listo para sincronizar (y cómo: `F5` y luego `Espacio` en cada palabra), cuántas palabras quedan por marcar, cómo revisar y ajustar, y «¡Listo!» tras exportar. Durante una pasada repite la instrucción de la línea de estado. La barra fina de encima se llena en quintos con los pasos hechos. La franja no aparece en la pantalla inicial. `Ayuda > Mostrar sugerencias` (o el interruptor de Ajustes) quita la frase y deja la pista de sincronización de siempre: qué falta para poder sincronizar o desde dónde empezará el audio.
- **Un solo botón destacado.** Con el editor a la vista solo lleva el color de énfasis el botón de la franja de guía, y es la acción que toca en cada momento: Elegir audio, Editar letra, Iniciar o Reanudar sincronización, Detener, Borrar marcas (cuando no hay sitio para seguir marcando) o Exportar video. Los botones de los módulos son secundarios o discretos. Fuera de eso lo llevan también «Empezar con un audio…» en la pantalla inicial y «Entendido» en la guía superpuesta, que ocupan el lugar del editor mientras están a la vista. Las ventanas de Ajustes, de exportar y del editor de letra («Aceptar») tienen cada una el suyo.
- **Diseño.** Los botones llevan una descripción emergente que dice qué hacen. «Exportar video…» se alcanza desde el menú, con `Ctrl+E`, desde el módulo Exportar y desde la franja de guía cuando es el paso que toca. Lo poco frecuente queda en su módulo o en Ajustes: título, artista y álbum en «Datos de la canción (opcional)», en Canción; la compensación de latencia y el tope de fin de frase, en Ajustes > Sincronía. Las zonas vacías dicen qué va en ellas en lugar de quedar en blanco (por ejemplo, la lista de letra: «Escríbela o pégala con «Editar letra» en el módulo Letra, o arrastra aquí un archivo .txt.»).
- **Aspecto propio.** FurSing usa su propia paleta, en dos temas (oscuro y claro) con un color de énfasis violeta fijo: ignora el color de énfasis de Windows. Los controles, las tarjetas, el riel, las píldoras de página y la franja de guía comparten estilos propios; el cursor de reproducción de la línea de tiempo es rojo. Se elige en Ajustes (4.1.7).

### 4.1.4. Proceso

1. El usuario abre la app y elige "Nuevo proyecto".
2. El sistema muestra el editor con los campos vacíos.
3. El usuario completa los metadatos y pasa a cargar los recursos.

### 4.1.5. Reglas

- Si hay cambios sin guardar al cerrar, crear o abrir otro proyecto, la app pregunta antes de descartarlos.
- Al abrir un proyecto, el archivo se lee y se valida antes de preguntar por los cambios sin guardar: un archivo dañado no le cuesta ninguna decisión al usuario.
- Si un proyecto trae tiempos incoherentes (un inicio sin fin, palabras desordenadas o solapadas), la app los repara de la forma más conservadora al abrirlo y lo marca como modificado.
- Cambiar el audio de un proyecto que ya tiene palabras sincronizadas pide confirmación. Los tiempos nunca se alteran por la duración del audio: si el archivo nuevo dura distinto del anterior, la app solo avisa.
- **Recientes.** Un proyecto entra en la lista al abrirlo y al guardarlo. Si al elegir uno su archivo ya no está, la app avisa y lo quita de la lista; el proyecto abierto no se toca. La lista es común a todas las ventanas de FurSing: antes de escribirla, cada una vuelve a leer la que hay guardada, para no borrar lo que añadió otra.
- **Autoguardado.** Cada 60 segundos, si hay cambios sin guardar y no se está sincronizando ni exportando, la app escribe una copia de seguridad del proyecto. No cambia nada a la vista: ni el asterisco del título ni el texto de estado. La copia se borra al guardar, al crear o abrir otro proyecto y al cerrar la app con normalidad, también cuando se elige no guardar.
- **Recuperación.** Si la app no se cerró bien (un fallo, un corte de luz), al arrancar ofrece recuperar la copia y dice de qué proyecto es y cuándo se guardó. Con «Sí», el proyecto se abre con su ruta original y marcado como modificado: guardarlo sigue siendo decisión del usuario. Con «No», la copia se borra. Si hay varias se ofrecen de una en una, la más reciente primero. Las copias de otra ventana de FurSing que sigue abierta ni se ofrecen ni se tocan. Si la app se abrió con un proyecto (doble clic), solo se ofrecen las copias de ese mismo proyecto; las demás esperan a un arranque sin archivos.
- Una copia recuperada no se borra hasta que la app ha escrito la suya propia: el trabajo recuperado nunca está solo en memoria.
- **Ajustes y varias ventanas.** Los ajustes (tema, icono, latencia, tope de frase, calidad y fotogramas de la vista previa, nivel de transcripción) son comunes a todas las ventanas de FurSing. Al escribirlos, cada ventana conserva lo que cambió ella y adopta del archivo lo que cambió otra: una ventana nunca pisa con sus valores viejos un ajuste que otra acaba de cambiar. Si `settings.json` no se puede leer, se escribe la copia en memoria, nunca los valores por defecto.
- **Módulos y sincronización.** Mientras se sincroniza no se puede cambiar de módulo ni de página, ni importar subtítulos, ni cambiar las imágenes o el video de fondo, ni elegir el efecto de una palabra, y los botones de transcribir quedan desactivados; empezar a sincronizar no detiene una transcripción que ya esté en marcha.
- La app de referencia verifica una licencia en línea al iniciar y limita el número de dispositivos. FurSing no tiene nada de esto.

### 4.1.6. Implementación en Windows

- Formato propio `.fursing` (ver sección 6), registrado por el instalador.
- Diálogos estándar del sistema (`Microsoft.Win32.OpenFileDialog` y `SaveFileDialog`), abiertos por defecto en `Documentos\FurSing`.
- El proyecto guarda la ruta del audio y de los fondos (imagen, imágenes y video) relativa a la carpeta del proyecto cuando es posible. Si al abrir falta el audio, la app pide localizarlo en lugar de fallar; si el usuario no lo localiza, el proyecto se abre sin audio y conserva la referencia, de modo que guardar no borra el enlace. Si falta un archivo de fondo, se avisa en Escena > Fondo y se conserva igual (4.4.7).
- Autoguardado periódico en `%LocalAppData%\FurSing\autosave`, ofrecido al reabrir tras un cierre inesperado. Cada ventana escribe ahí dos archivos: `autosave-{id}.fursing` (el proyecto) y `autosave-{id}.json` (el proceso que lo escribió, la ruta original del proyecto y la hora). El segundo se escribe primero y de forma atómica. Una copia es de una ventana que sigue abierta si ese proceso existe y es FurSing.
- La lista de recientes se guarda en `%AppData%\FurSing\settings.json` (`recentProjects`). La Jump List se publica como tareas que abren `FurSing.exe` con la ruta del proyecto como argumento; solo incluye los proyectos cuyo archivo existe, y esa comprobación se hace fuera del hilo de la interfaz.
- **Instalador.** `installer/publicar.ps1` publica la app autocontenida para `win-x64` en `installer/publicado` (el equipo de destino no necesita .NET) y, si encuentra Inno Setup 6, compila `installer/FurSing.iss` y deja el instalador en `installer/salida`. La instalación es por usuario y sin elevación (`%LocalAppData%\Programs\FurSing`): crea el acceso del menú Inicio y registra `.fursing`. Al desinstalar se quedan los proyectos, los videos, las preferencias y las copias de seguridad.
- **Paquete portátil.** `installer/publicar.ps1 -SoloPublicar -Portable` genera además `installer/salida/FurSing-<versión>-portable.zip`: la app autocontenida dentro de una carpeta `FurSing`, con un `LEEME.txt`. Se copia a otro equipo, se extrae entera y se usa sin instalar; no incluye FFmpeg.
- **Comprobador de requisitos.** `Comprobar requisitos.cmd` viaja junto a la app (en el paquete portátil y en la instalación, que lo ofrece al terminar). Revisa el equipo y muestra una línea por requisito: Windows 10 u 11, 64 bits, los archivos de la app, .NET (va incluido), Media Foundation para leer el audio, FFmpeg con un codificador H.264 para exportar, el runtime de Visual C++ 2015–2022 (x64) que necesita la transcripción automática, un dispositivo de sonido y las fuentes de Windows. Lo que falta y se puede instalar lo instala en el momento. FFmpeg se descarga de la compilación oficial enlazada desde ffmpeg.org, se verifica con su SHA-256 y se deja en la carpeta `ffmpeg` junto a la app, sin permisos de administrador; si eso no es posible lo intenta con winget, y si tampoco, explica cómo hacerlo a mano. En las ediciones N de Windows instala el Media Feature Pack, y solo para ese paso pide permiso de administrador. El runtime de Visual C++ se comprueba mirando que las cuatro bibliotecas (`MSVCP140.dll`, `VCRUNTIME140.dll`, `VCRUNTIME140_1.dll` y `VCOMP140.dll`) estén en la carpeta del sistema; si faltan, la línea sale como falta, con la aclaración de que FurSing funciona sin él y solo se pierde la transcripción. Para instalarlo usa winget (`Microsoft.VCRedist.2015+.x64`) y, si no hay winget o no basta, descarga el instalador oficial de Microsoft (unos 25 MB, desde `https://aka.ms/vs/17/release/vc_redist.x64.exe`), comprueba que su firma digital es válida y de Microsoft antes de ejecutarlo y lo lanza con permiso de administrador (`/install /quiet /norestart`); después vuelve a comprobar y avisa si Windows pide reiniciar. El `LEEME.txt` del paquete portátil lo menciona. Con `-SoloComprobar` informa sin instalar nada. No cambia el PATH ni el registro y deja un registro en `%TEMP%\FurSing-requisitos.log`.
- **Tema.** Dos diccionarios de recursos propios (`Themes\Brand.Dark.xaml` y `Brand.Light.xaml`, con las mismas claves) sobre uno común (`Brand.Shared.xaml`); aplicar un tema cambia el segundo y el `ThemeMode` de WPF, y repinta la línea de tiempo y la vista previa de las ventanas abiertas. Con el tema «Sistema» se lee `AppsUseLightTheme` del registro del usuario (solo lectura) y se vuelve a aplicar cuando Windows cambia de modo. Los colores de la ventana salen siempre de claves del tema (`DynamicResource`), nunca de colores escritos a mano.
- **Icono elegible.** `AppIconRenderer` dibuja con SkiaSharp las seis variantes y las empaqueta en un `.ico` en memoria (16, 32, 48 y 256 px); la violeta es el `FurSing.ico` del proyecto, sin cambios. El icono se pone a todas las ventanas abiertas y a las que se abran después. El del archivo `.exe` no cambia.
- **Foco del teclado.** Un botón de opción del riel o de las píldoras no cuenta como control que se activa con `Espacio`: con el foco en ellos, `Espacio` sigue reproduciendo o pausando.
- La versión de la app y su icono se definen en `FurSing.App.csproj` (`Version`, `ApplicationIcon`); el instalador toma de ahí la versión.

### 4.1.7. Ajustes

Se abre desde el botón «Ajustes» del riel, desde `Archivo > Ajustes…` o con `Ctrl+,`. Es una ventana modal de 720 × 560, de tamaño fijo, con una lista de secciones a la izquierda y un único botón, «Cerrar». No tiene Aceptar ni Cancelar: cada cambio se aplica y se guarda al instante en `%AppData%\FurSing\settings.json`.

| Sección | Qué contiene |
|---|---|
| Apariencia | **Tema:** Sistema, Claro u Oscuro (por defecto, Sistema). **Icono de la aplicación:** seis variantes —Violeta, Medianoche, Brasa, Grafito, Aurora y Claro— con su vista previa; la elegida se marca. Aviso de que FurSing usa su propio color de énfasis y de que el icono del archivo `.exe` no cambia |
| Sincronía | Compensación de latencia (0 a 1000 ms, 0 por defecto) y duración máxima de la última palabra de cada frase (300 a 10 000 ms, 1500 por defecto; solo afecta a las marcas nuevas), con su explicación |
| Ayudas | Mostrar sugerencias (el mismo interruptor que `Ayuda > Mostrar sugerencias`) y «Mostrar la guía de nuevo», que cierra la ventana y abre la guía de inicio |
| Transcripción | Los tres niveles con su tamaño y su estado («Descargado» o «Sin descargar») y «Borrar» para los descargados; la carpeta de descargas con «Abrir carpeta»; el estado del runtime de Visual C++ («Instalado» o «No encontrado», con cómo conseguirlo); y la frase de que el reconocimiento es local y solo se descargan el programa y los modelos, una vez y con permiso (4.2.9) |

- **Preferencias de la vista previa y de la transcripción.** La calidad y los fotogramas por segundo de la vista previa (4.4.10) y el nivel de transcripción se eligen en sus propios controles y se guardan en `settings.json` (`previewQuality`, `previewFps`, `transcriptionQuality`), igual que `theme` y `appIcon`. Un valor desconocido en el archivo vuelve a su valor por defecto al leerlo (`system`, `violet`, `original`, 30 fps, `medium`).
- **Windows en alto contraste no está contemplado.** El aspecto propio de FurSing no usa los colores del sistema: con un tema de alto contraste de Windows la ventana sigue con su paleta y no adopta la del sistema.

---

## 4.2. Carga de recursos

### 4.2.1. Propósito
Importar el audio y la letra.

### 4.2.2. Funcionalidades

- **Importar audio.** Arrastrar un archivo de audio a la ventana, o elegirlo con un diálogo. El audio queda cargado, se muestra su duración y se puede reproducir.
- **Importar letra.** Abrir el editor de letra y pegar el texto o arrastrar un `.txt`. La app propone el idioma y se confirma.
- **Idioma de la letra.** Al pegar o soltar una letra, la app detecta en qué idioma está y lo propone. Si la canción mezcla idiomas —unas estrofas en español y un estribillo en inglés—, propone los dos. El usuario puede cambiarlos: hay un idioma principal y hasta dos más. Cuando el usuario ya eligió, la app no le lleva la contraria: solo sugiere («Parece estar en…») y él decide si lo usa.
- **Importar subtítulos.** Leer un archivo `.srt`, `.vtt`, `.ass`, `.ssa`, `.lrc` o de texto y usarlo como letra del proyecto, con los tiempos que traiga (4.2.8).
- **Transcribir audio.** Obtener la letra y sus tiempos reconociendo la voz del audio, para la canción abierta o para todas las canciones de una carpeta, con tres niveles de precisión (4.2.9). El resultado es un borrador.
- **Reiniciar letra.** Deshace los saltos de línea y deja el texto en una sola línea. Existe en la app de referencia y el tutorial desaconseja usarlo; en FurSing queda como opcional.

### 4.2.3. Interfaz

- Zona de arrastre para el audio, con reproducir, pausar y barra de progreso.
- Editor de letra (ventana modal): área de texto grande; debajo, el idioma principal, los idiomas añadidos (cada uno con su botón para quitarlo) y un cuadro para añadir otro; una línea que dice qué detectó la app o qué sugiere; los avisos que correspondan al idioma; y Cancelar y Aceptar.
- Módulo Letra: «Editar letra…» abre el editor; la tarjeta «Importar subtítulos» tiene el botón «Importar…» y una línea que dice qué admite («SRT, VTT, ASS, LRC o texto. Si el archivo trae tiempos, la letra queda sincronizada.»); la tarjeta «Transcribir audio» se describe en 4.2.9. En `Archivo` también está `Importar subtítulos…`.

### 4.2.4. Proceso

1. **Audio:** el usuario suelta el archivo; el sistema lo decodifica, calcula la duración y la forma de onda, e inicializa el reproductor.
2. **Letra:** el usuario pega o suelta el texto; el sistema lo divide en líneas (frases) y en palabras.

### 4.2.5. Reglas

- Cada línea del texto es una frase. Una línea en blanco separa estrofas.
- Las palabras se separan por espacios; la puntuación queda unida a su palabra.
- Un signo suelto entre espacios (un guion, una nota ♪) no es una palabra: se une a la anterior o, al inicio de la línea, a la siguiente, para que el usuario no tenga que marcarlo al sincronizar.
- Los idiomas se guardan en el proyecto: de uno a tres, el principal primero. En la app de referencia el idioma afecta a cómo se divide el texto; en FurSing no cambia la división por palabras. Sirven para elegir la fuente de los caracteres que la fuente del estilo no tiene (ver 4.4.6) y quedan reservados para una futura división por sílabas.
- **Detección.** Se hace en el propio equipo, sin internet, por el alfabeto de cada carácter y, entre los idiomas de alfabeto latino, por sus palabras más frecuentes. Reconoce español, inglés, portugués, francés, italiano, alemán, japonés, coreano, chino, ruso, ucraniano, árabe, hebreo, griego, tailandés e hindi. El selector ofrece además catalán, indonesio, neerlandés, polaco, rumano, sueco, turco y vietnamita, que se eligen a mano.
- Con poco texto la app no se compromete: dice que no pudo detectar el idioma con seguridad, o que «quizá» sea uno.
- **Límites de la detección.** Una letra romanizada (chino en pinyin, japonés en rōmaji) se toma por un idioma de alfabeto latino o por ninguno. Dentro de una misma línea no se separan idiomas: una línea que mezcla dos cuenta como uno solo, aunque la canción completa sí dé los dos.
- **Idiomas que se escriben sin espacios** (japonés, chino, tailandés): cada línea es una sola palabra para la sincronización. El editor lo avisa y propone separar las palabras con espacios si se quieren marcar por partes.
- **Árabe y hebreo** (de derecha a izquierda y con letras enlazadas) e **hindi y tailandés** (signos que se componen) se pueden elegir, pero el video todavía no los dibuja bien; el editor lo avisa al elegirlos.
- La ortografía es responsabilidad del usuario: el sistema no la corrige. Conviene revisarla antes de sincronizar.
- **Cambiar la letra después de sincronizar** conserva los tiempos de todo lo que no cambia:
  - Las palabras se comparan sin distinguir mayúsculas, tildes ni puntuación, y sobre el texto completo, no línea a línea: mover un salto de línea no pierde ningún tiempo.
  - Una palabra corregida conserva su tiempo si su frase mantiene al menos la mitad de sus palabras, o si es una errata en una frase muy corta. Una frase reescrita pierde los suyos.
  - Las palabras nuevas quedan sin sincronizar, como huecos que se marcan después.
  - Si alguna palabra sincronizada va a perder su tiempo, la app avisa antes de aplicar el cambio. Si el usuario lo rechaza, vuelve al editor con su texto: nunca se pierde lo escrito.

### 4.2.6. Entradas y salidas

- **Entradas:** archivo de audio; archivo `.txt` o texto pegado; archivo de subtítulos; la voz del audio, si se transcribe.
- **Salidas:** audio listo para reproducir; letra estructurada en líneas y palabras, sin tiempos o, si vienen de subtítulos o de la transcripción, con ellos.

### 4.2.7. Implementación en Windows

- Arrastre desde el Explorador con `AllowDrop` y `DataFormats.FileDrop`. El tipo de archivo se decide por la extensión y se valida al abrirlo.
- Se puede soltar en cualquier punto de la ventana: un audio se carga, un `.txt` abre el editor de letra con su contenido y un archivo de subtítulos (`.srt`, `.vtt`, `.ass`, `.ssa`, `.lrc`) se importa (4.2.8); si en el mismo gesto vienen un audio y un archivo de subtítulos, primero se carga el audio y el subtítulo gana a un `.txt` que venga con ellos. Los archivos soltados sobre el icono de la app, o abiertos con «Abrir con», llegan como argumentos y se tratan igual.
- **Audio en memoria.** Al cargarlo, el audio se decodifica entero a PCM en memoria (unos 10 MB por minuto). Así saltar a cualquier punto es exacto a la muestra, algo que un decodificador de MP3 no garantiza al buscar dentro del archivo, y la forma de onda de la línea de tiempo saldrá de esos mismos datos.
- Formatos de audio: MP3 obligatorio; WAV, M4A/AAC y FLAC se aceptan porque los decodifica Media Foundation.
- **Codificación del `.txt`.** Muchos archivos de texto en español creados en Windows no están en UTF-8, y leerlos mal rompe las tildes y la ñ. Orden de detección: marca BOM (UTF-8 o UTF-16), luego UTF-8 estricto, y si falla, Windows-1252, que en .NET moderno se obtiene de `CodePagesEncodingProvider`.
- Los saltos de línea `CRLF` y `LF` se normalizan al leer.

### 4.2.8. Importar subtítulos

Convierte un archivo de subtítulos o de letra en la letra del proyecto, con los tiempos que el archivo traiga. Se elige con «Importar…» (módulo Letra), con `Archivo > Importar subtítulos…` o soltando el archivo en la ventana. El diálogo ofrece el filtro «Subtítulos y letras» (`.srt`, `.vtt`, `.ass`, `.ssa`, `.lrc` y `.txt`) y también todos los archivos.

| Formato | Extensiones | Qué se lee |
|---|---|---|
| SubRip | `.srt` | Entradas con inicio y fin y uno o más renglones de texto; las etiquetas simples (`<i>`, `<b>`, `<font …>`, `{\an8}`) se quitan |
| WebVTT | `.vtt` | Lo mismo, con la cabecera `WEBVTT`, identificadores y ajustes de entrada; se saltan los bloques `NOTE` y `STYLE`; se leen las marcas de tiempo dentro del texto (`<00:01.000>`) |
| SubStation | `.ass`, `.ssa` | Las líneas `Dialogue:` de `[Events]` (las columnas salen de su línea `Format:`), con los bloques `{…}` quitados, `\N` y `\n` como saltos de línea y las etiquetas de karaoke `\k`, `\K`, `\kf` y `\ko` (duración en centésimas de la sílaba que sigue) |
| LRC | `.lrc` | Líneas `[mm:ss.xx]texto` (varias marcas en una línea la repiten en cada una), las etiquetas `[ti:]`, `[ar:]`, `[al:]` y `[offset:]`, y la forma ampliada con tiempos por palabra `<mm:ss.xx>` |
| Texto | `.txt` y cualquier otro | Líneas sin tiempos, como una letra pegada |

- **Cómo se decide el formato.** Primero por el contenido (la cabecera `WEBVTT`, una sección `[Events]` o `[Script Info]`, líneas que empiezan por una marca de tiempo, las líneas con flecha de SubRip) y solo si el contenido no lo decide, por la extensión.
- **Palabras.** Se separan igual que en una letra pegada, después de quitar toda etiqueta de formato y de decodificar entidades como `&amp;`. Una entrada de varios renglones da varias frases.
- **Tiempos de una frase.** Los de su entrada: inicio y fin. Una línea de LRC sin fin termina donde empieza la siguiente; la última, a los 1,5 s de tope de fin de frase (el ajuste de Ajustes > Sincronía) o al final del audio, lo que ocurra antes.
- **Tiempos de las palabras.** Cuando el formato los da (karaoke de ASS, LRC ampliado, marcas dentro del texto de VTT), cada palabra empieza donde empieza su primera sílaba y termina donde empieza la siguiente; la última termina con la entrada (en LRC, con el tope de fin de frase). Una palabra que empieza a mitad de una sílaba queda sin tiempo. Si no los da, el intervalo de la entrada se reparte entre sus palabras en proporción a sus letras, con un mínimo de 50 ms por palabra.
- **Estrofas.** Empieza una en la primera frase, tras una entrada vacía (o una línea vacía de LRC) y cada vez que entre el fin de una frase y el inicio de la siguiente pasan 4 segundos o más.
- **Orden y solapes.** Las entradas se ordenan por inicio. Las que se solapan (dos personas cantando) quedan como frases consecutivas, y los tiempos resultantes se llevan a la forma normal de la sección 6 (ninguna palabra con inicio sin fin, al menos 50 ms por palabra, sin solapes): una importación nunca produce un proyecto que haya que reparar al abrirlo.
- **Más allá del audio.** Si hay audio cargado, las palabras que empezarían después de su final pierden el tiempo (quedan como palabras sin sincronizar, no se borran) y las que lo cruzan se recortan.
- **`[offset:]` de LRC.** Se aplica (milisegundos; positivo adelanta). Una marca `[mm:ss:xx]`, con dos puntos delante de la fracción, se lee en centésimas.
- **Título, artista y álbum.** Salen de `[ti:]`, `[ar:]` y `[al:]` de LRC y del título de `[Script Info]` de ASS (salvo el genérico «Default Aegisub file»); solo rellenan los campos del proyecto que estén vacíos.
- **Archivos defectuosos.** Una entrada que no se puede leer se salta y se cuenta, sin detener la importación; una entrada con fin anterior a su inicio se descarta, y con fin igual al inicio se toma como sin fin. Un archivo no puede colgar la app ni gastar memoria sin límite: se leen hasta 20 000 entradas y 2000 caracteres por línea; lo demás se ignora y se cuenta.
- **Codificación.** La misma detección que el `.txt` de letra (4.2.7).

**En la aplicación.**

- Importar reemplaza la letra del proyecto. Si ya hay letra, la app pregunta antes («Importar reemplaza la letra actual. ¿Continuar?», y «… y sus tiempos» si había palabras sincronizadas); si el usuario dice que no, nada cambia.
- Si el proyecto no tenía letra, los idiomas pasan al detectado, solo cuando la detección es segura (la misma regla del editor de letra).
- Si el archivo no trae ninguna línea aprovechable, se avisa y el proyecto no cambia. Un archivo que no se puede leer, también.
- Al terminar, la línea de estado dice cuántas frases y cuántas palabras con tiempos quedaron y, si las hubo, cuántas entradas no se pudieron leer.
- No se puede importar mientras se sincroniza ni mientras carga el audio.

**Implementación.** La lectura (`SubtitleReader.Read`, sobre texto) y la conversión a frases del proyecto (`SubtitleConverter.ToLyricLines`) viven en `FurSing.Core` (`Lyrics/Subtitles`), sin interfaz, y se prueban con muestras originales de cada formato. La aplicación decodifica el archivo con el mismo lector del `.txt` y asigna las frases al proyecto por el mismo camino que usa el editor de letra para refrescar la lista, la guía, los contadores y la vista previa.

### 4.2.9. Transcripción automática

Reconoce la voz del audio y devuelve la letra con el tiempo de cada palabra. **Es un borrador**: nadie ha medido cuánto aciertan los tiempos con audio cantado (ver «Límites» más abajo), así que la app nunca lo da por bueno. El resultado entra por el mismo camino que un archivo de subtítulos y el usuario revisa la letra y ajusta los tiempos en Sincronía.

**Niveles.**

| Nivel | Modelo | Descarga |
|---|---|---|
| Rápida | `ggml-small-q5_1.bin` | 190 MB |
| Media (la que viene elegida) | `ggml-medium-q5_0.bin` | 539 MB |
| Fiel | `ggml-large-v2-q5_0.bin` | 1,08 GB |

Cuanto más fiel el nivel, más tarda y más pesa su modelo. El nivel elegido se recuerda entre sesiones; el idioma, no: cada vez empieza en «Detectar idioma» (lo decide el programa) y se puede cambiar a uno de los 24 idiomas del catálogo de la app (4.2.5).

**Qué se descarga, de dónde y cuánto.** La primera vez que se transcribe, y solo después de que el usuario diga que sí en una pregunta que lo enumera todo (qué se descarga con su tamaño, desde dónde, dónde se guarda y que solo ocurre una vez):

- **El programa:** `whisper-cli.exe` de whisper.cpp (licencia MIT), desde `github.com` (`whisper-bin-x64.zip` de la versión `b5907`, 9 168 428 bytes, unos 9 MB). Del paquete se guardan solo 13 archivos (11,7 MB) en `%LocalAppData%\FurSing\whisper\engine\b5907`.
- **El modelo del nivel elegido,** desde `huggingface.co` (repositorio `ggerganov/whisper.cpp`, también con licencia MIT; la descarga se redirige a otro anfitrión de Hugging Face), en `%LocalAppData%\FurSing\whisper\models`. El tamaño de cada modelo está en la tabla de arriba.
- Cada archivo se verifica con su tamaño y su SHA-256, que la app lleva fijados; solo cuando coinciden pasa a su nombre definitivo. Una descarga interrumpida o cancelada conserva el archivo parcial (`.part`) y la siguiente continúa desde ahí; una descarga corrupta se descarta y se explica. La petición no lleva datos del usuario ni del proyecto.
- El programa también se acepta si ya está en una carpeta `whisper` junto a la app o en el `PATH`. El orden de búsqueda es: la carpeta `whisper` junto a la app, el programa descargado (solo si están sus 13 archivos) y, por último, el `PATH`.

**Requisito: runtime de Visual C++.** El programa necesita Visual C++ 2015–2022 (x64) (`MSVCP140.dll`, `VCRUNTIME140.dll`, `VCRUNTIME140_1.dll`, `VCOMP140.dll`). Antes de descargar nada, la app comprueba que está; si falta, dice que el motor de transcripción lo necesita y que se instala con «Comprobar requisitos» (4.1.6), y no hace nada más. Si el programa termina con el error de biblioteca no encontrada (`0xC0000135`), la app distingue entre falta del runtime y falta de una biblioteca del propio programa.

**Esta canción** (necesita un audio cargado).

- Corre en segundo plano, con las etapas en la línea de estado («Preparando el audio…», «Reconociendo… 40 % · tiempo transcurrido», «Leyendo el resultado…») y una barra de progreso que es indeterminada mientras no se sabe el avance. El programa informa del avance solo una vez por cada 30 segundos de audio, más o menos, así que el porcentaje avanza a saltos; por eso se muestra también el tiempo transcurrido. «Cancelar» lo detiene al instante.
- Si no se reconoce ninguna palabra, la app lo dice (puede ser instrumental, o que el nivel no distinguió la letra: se sugiere probar uno más fiel) y no toca el proyecto.
- Si el proyecto **no tiene letra,** la transcripción se aplica en el acto, por el camino de la importación de subtítulos, y los idiomas del proyecto pasan al idioma detectado. La línea de estado dice «Transcripción lista: n frases, m palabras. Es un borrador: revisa la letra y ajusta los tiempos.»
- Si el proyecto **ya tiene letra,** no se reemplaza nada: queda un resultado pendiente con su resumen y los botones «Usar como letra» (hace la misma pregunta que la importación y reemplaza) y «Descartar». Una transcripción nueva descarta el pendiente anterior.
- Si mientras corre se cierra el proyecto, se abre otro o cambia su audio, el trabajo se cancela y un resultado pendiente se descarta; la línea de estado dice que se canceló porque cambió la canción.
- Un fallo da un mensaje según su causa: audio ilegible, el programa falló (con sus últimas líneas de error disponibles detrás del mensaje, como en el export) o terminó sin resultado.

**Una carpeta…** (transcribe todas las canciones de una carpeta, en segundo plano).

- La app lista los audios que sabe abrir (MP3, WAV, M4A, AAC y FLAC) directamente dentro de la carpeta —no en subcarpetas—, ordenados como el Explorador (los números por valor, sin distinguir mayúsculas). Cada canción tendrá su proyecto, `<nombre del audio>.fursing`, en la misma carpeta. Una canción cuyo proyecto ya existe se **omite**, nunca se sobrescribe; si dos audios se llaman igual con distinta extensión, se transcribe el primero por nombre y el otro se omite con ese motivo.
- Si no hay nada que transcribir, un mensaje da las cuentas (audios encontrados y con proyecto). Si no, una sola pregunta dice cuántas canciones se transcribirán y con qué nivel, cuántas se omiten, que corre en segundo plano y que cada proyecto se guarda junto a su audio, e incluye las descargas pendientes.
- La cola avanza de una en una: transcribe, construye el proyecto (el audio con su duración, el título igual al nombre del archivo sin extensión, el idioma detectado y las frases con sus tiempos; todo lo demás por defecto) y lo guarda al lado del audio. Una canción sin palabras reconocidas recibe igualmente su proyecto, con el audio y sin letra, y se marca como hecha con esa nota. Si una canción falla, se marca y la cola sigue; los fallos que se repetirían en todas (falta el programa, el modelo o el runtime) detienen la cola con un solo mensaje.
- La lista muestra cada canción con su estado (en espera, transcribiendo con su porcentaje, transcrita, omitida y por qué, error, cancelada) y un resumen («Carpeta: 3 de 12 · «nombre» 40 %»; al terminar, «Carpeta terminada: n transcritas, m omitidas, k con error»). «Cancelar carpeta» detiene la canción en curso y marca las demás como canceladas; «Abrir carpeta» la abre en el Explorador.
- El proyecto abierto no se toca. Mientras corre una carpeta se puede seguir trabajando, incluso con otro proyecto. «Esta canción» pedida con una carpeta en marcha pasa a continuación de la canción en curso; una segunda carpeta añade sus canciones al final de la cola. Nunca hay dos reconocimientos a la vez.

**Una sola cosa a la vez, sin molestar.** El programa corre como proceso aparte con prioridad por debajo de la normal y sin ventana; edición, reproducción, guardado y exportación siguen disponibles. Solo una pasada de sincronización desactiva los botones de transcribir (y empezarla no detiene una transcripción en marcha). Cerrar la ventana o la app con una transcripción o una descarga en curso pide confirmación («Si sales se cancela; las canciones ya terminadas conservan su proyecto»); al salir se detiene todo proceso lanzado y no queda ningún archivo temporal.

**Cómo se arma la letra a partir del reconocimiento.**

- Una frase termina siempre al terminar un tramo del reconocimiento. Dentro de un tramo empieza una frase nueva ante un silencio de 700 ms o más, después de una palabra que cierra oración (`.`, `!`, `?`, `…` y sus formas de ancho completo), o cuando la frase pasaría de 42 caracteres o de 8 palabras (se corta después de la última coma si deja al menos dos palabras de cada lado y, si no, en ese punto).
- Los tramos que no son letra (solo notas, o solo observaciones entre corchetes o paréntesis como `[Music]`, `(música)`, `*applause*`) se descartan.
- En los idiomas que se escriben sin espacios (japonés, chino, tailandés) las piezas entre signos de puntuación hacen de palabras.
- Empieza una estrofa en la primera frase y tras un silencio de 4 segundos o más.
- **Tiempos de las palabras.** Salen de las marcas de alineación del propio modelo (DTW): cada palabra termina donde termina su último fragmento y empieza donde terminó el fragmento anterior, pero nunca antes de «su fin menos una duración máxima» (250 ms + 90 ms por letra, entre 300 y 1500 ms), para que una palabra que viene tras un pasaje instrumental no se ilumine durante todo el pasaje. Después se ordenan y se les exigen al menos 50 ms sin solaparse. Si el archivo del programa no trae esas marcas, se usan los tiempos por defecto del programa, que son peores.

**La ventana.** En el módulo Letra, la tarjeta «Transcribir audio» tiene, en una fila, el nivel y el idioma; en otra, «Esta canción» y «Una carpeta…». Mientras hay trabajo muestra la barra de progreso, la línea de estado y «Cancelar»; con un resultado pendiente, el resumen y «Usar como letra» y «Descartar»; con una carpeta, el resumen, la lista (de hasta cuatro filas de alto, con desplazamiento propio), «Cancelar carpeta» mientras corre y «Abrir carpeta». Debajo de los botones, siempre, la leyenda «Es un borrador automático: revisa la letra y ajusta los tiempos.» En la barra de estado, a la derecha y antes del contador de palabras, un texto corto mientras algo corre («Transcribiendo…», «Transcribiendo 3 de 12», «Descargando 37 %»). La sección «Transcripción» de Ajustes está en 4.1.7. Todos los botones de la tarjeta son secundarios o discretos.

**Implementación en Windows.**

- **Proceso externo.** `FurSing.Media` lanza `whisper-cli.exe` sin ventana, con prioridad por debajo de la normal y con la salida estándar y la de error leídas sin parar para que una tubería llena no lo bloquee. Los hilos que se le piden son la mitad de los procesadores lógicos (mínimo 1, máximo 8), y la app usa como mucho 4.
- **Audio.** La canción se decodifica entera, con el mismo lector que la reproduce (todos los formatos que la app abre, M4A incluido), a WAV de 16 kHz, mono y 16 bits en memoria (casi 2 MB por minuto, unos 10 MB para una canción de cinco minutos, y el doble de pico durante la preparación), y se entrega al programa por la entrada estándar.
- **Nombres solo ASCII.** El programa se cae con una ruta de modelo con caracteres fuera de ASCII. Por eso se ejecuta con la carpeta del modelo como carpeta de trabajo y se le pasa el modelo por su nombre de archivo, sin ruta; el audio va por la entrada estándar, así que su ruta no cuenta, y el resultado se escribe con un nombre único en esa carpeta y se borra después de leerlo. Un nombre de modelo con caracteres fuera de ASCII se rechaza. El programa corre sin problema desde una carpeta con tildes, eñe y caracteres japoneses (probado en un Windows con página de códigos 1252); en un Windows con página de códigos japonesa o china no se ha podido probar.
- **Resultado.** Se lee el JSON que escribe el programa, no su salida de texto. Un código de salida 0 sin JSON, o con un JSON ilegible o sin la lista de resultados, es «sin resultado»: el programa sale con 0 y no escribe nada ante una opción o un idioma desconocidos. Una canción instrumental (lista vacía) no es un fallo: da cero palabras.
- **Cancelar** mata el árbol de procesos y vuelve en una fracción de segundo (en las pruebas, de 40 a 160 ms); no queda proceso ni archivo temporal, tampoco si se cancela mientras aún se prepara el audio.
- **Instalación.** El zip se descarga a un nombre temporal, se verifica, se revisan todas sus entradas (cualquiera con `..`, `\`, `:` o ruta absoluta lo invalida) y solo se extraen los 13 archivos necesarios, primero a una carpeta provisional que se mueve al final, de modo que una instalación a medias nunca queda en uso. El zip se borra siempre al terminar.
- **Núcleo sin interfaz.** La lectura del JSON, el armado de frases, los datos de los modelos y la planificación de la carpeta (`FurSing.Core.Transcription`) son código puro con pruebas; el motor se sustituye por uno falso en las pruebas de la aplicación.

**Límites.**

- **Los tiempos de palabra no se han medido con voz cantada.** Todas las mediciones se hicieron con voz sintética hablada y con modelos más pequeños que los de la app (tiny y base): el error mediano del inicio de palabra fue de 30 a 65 ms, con máximos de 520 a 705 ms en palabras que vienen tras una pausa. Con canciones reales puede ser muy distinto. Tampoco se ha comprobado que la regla de las marcas de alineación valga igual con los modelos small, medium y large-v2, que son los de los tres niveles: ninguno se ha ejecutado todavía con el programa. Las reglas de corte de frases (700 ms, 42 caracteres, 8 palabras) no se han visto con una canción.
- **Tiempo y memoria.** No se han cronometrado los tres niveles. Con los modelos pequeños, en un equipo de seis núcleos, una grabación de 22 segundos tardó entre 4 y 5 segundos en el mejor caso, y mucho más con el equipo ocupado; la memoria no se midió.
- **Descargas.** El código que descarga y verifica no se ha ejercitado contra los servidores reales (sus pruebas usan servidores simulados); el tamaño y el SHA-256 que la app espera se confirmaron aparte con el proveedor. La verificación detecta una descarga dañada, no que el propio proveedor publique otro archivo.
- **Audio.** Los formatos M4A, AAC y FLAC solo se han comprobado hasta donde los decodifica Media Foundation; las pruebas con el programa real usaron WAV y MP3. Con el MP3 y el modelo tiny cambiaron dos palabras respecto al WAV: la decodificación con pérdida cuenta.
- **Windows.** Hace falta el runtime de Visual C++ (4.1.6); no se ha probado qué ocurre en un equipo que no lo tiene más allá de la comprobación previa.

---

## 4.3. Sincronización (núcleo)

### 4.3.1. Propósito
Marcar el momento exacto en que se canta cada palabra. Es el corazón de la aplicación.

### 4.3.2. Funcionalidades

- **Sincronización por pulsación.** Al pulsar "Iniciar sincronización" el audio empieza a sonar y cada pulsación de la barra espaciadora marca el inicio de la siguiente palabra sin marcar. Es un proceso manual; la app de referencia lo llama "Start Sync".
- **Ajuste fino.** Sobre la línea de tiempo:
  - arrastrar una palabra a la izquierda (adelantar) o a la derecha (atrasar). Si está pegada a la siguiente de su frase, lo que cambia es cuándo entra y sigue pegada; si tiene el final libre, se desplaza entera conservando su duración;
  - arrastrar el borde izquierdo de una palabra para cambiar cuándo empieza, o el derecho para cambiar cuándo termina;
  - arrastrar la franja de una frase, que desplaza todas sus palabras conservando sus duraciones y las pausas entre ellas;
  - con una palabra elegida, las flechas mueven su inicio de 10 en 10 ms;
  - un clic en una palabra, en la regla o en la forma de onda lleva la reproducción a ese punto.
- **Deshacer la última marca.** Durante la sincronización, `Retroceso` quita la última marca y rebobina dos segundos antes de esa palabra para repetirla.
- **Borrar marcas.** Borra todos los tiempos y conserva la letra y el audio, para empezar de nuevo. También se pueden borrar solo desde la posición actual hasta el final, para rehacer un tramo.
- **Revisión.** Fuera del modo de sincronización, al reproducir se resalta la palabra que se está cantando según los tiempos marcados.

### 4.3.3. Interfaz

- En el módulo Sincronía: el botón "Iniciar sincronización" (o "Reanudar", si ya hay palabras marcadas), «Detener» durante la pasada y el botón "Borrar marcas…", que solo aparece cuando hay alguna. La acción que toca también está en la franja de guía (4.1.3).
- Línea de tiempo: forma de onda del audio, una barra horizontal por palabra, agrupadas por frase, y un cursor que avanza con la reproducción.
- Durante la sincronización se resalta la palabra que toca marcar.
- Un contador indica cuántas palabras están marcadas. Una línea de estado dice qué palabra toca, dónde empezará a sonar el audio, por qué se ignoró una pulsación o por qué se detuvo la sincronización.
- La distribución general de la ventana (riel de módulos, panel, letra, vista previa y, abajo, la barra de reproducción con la línea de tiempo) está en 4.1.3. La barra de reproducción, siempre a la vista, lleva reproducir o pausar, la barra de posición y el tiempo; los botones de zoom están en la cabecera de la línea de tiempo.
- En la letra cada palabra muestra su estado: pendiente (atenuada), sincronizada, la que toca marcar (con borde) y la que está sonando (resaltada).
- Los dos ajustes de sincronización (compensación de latencia y tope de fin de frase) están en Ajustes > Sincronía (4.1.7).
- En la línea de tiempo, de arriba abajo: la regla con los tiempos, la forma de onda, una franja por frase y una barra por palabra con su texto. La palabra que suena va resaltada, la elegida lleva un borde y el cursor de reproducción es rojo. Mientras se sincroniza se ve pero no se puede tocar. En el extremo derecho de la cabecera de la línea de tiempo, mientras haya una palabra elegida, aparece la tira «Palabra: … Efecto […]» con la que se le da un efecto propio (4.4.9); no cambia la altura de la cabecera ni se puede usar durante la sincronización.

### 4.3.4. Proceso

1. **Modo sincronización.**
   - La edición queda bloqueada: proyecto, audio, letra, barra de posición y ajustes.
   - La palabra que toca marcar es siempre la primera sin marcar de la letra.
   - **Dónde empieza a sonar el audio.** Si todavía no hay ninguna palabra marcada, desde la posición actual. Si ya las hay, dos segundos antes de la última marcada, para retomar el ritmo; salvo que el usuario haya colocado el cursor con el audio en pausa, y entonces empieza ahí. Si faltan palabras al principio de la letra y no se ha colocado el cursor, desde el inicio del audio.
   - En cada pulsación de `Espacio` el sistema lee la posición del audio, la asigna como inicio de la siguiente palabra sin marcar y dibuja la palabra en la línea de tiempo.
   - `Retroceso` deshace la última marca y rebobina para repetirla.
   - Termina cuando se marca la última palabra (el audio sigue sonando), cuando acaba el audio, cuando el usuario pulsa `Esc`, cuando la ventana deja de estar activa, o cuando el audio alcanza una palabra ya marcada que va después de la que toca (solo pasa al rellenar huecos). Las marcas hechas se conservan siempre.
2. **Modo ajuste.**
   - El usuario selecciona una palabra o una frase.
   - El desplazamiento horizontal del ratón se convierte en tiempo según el zoom y actualiza el inicio y el fin.

### 4.3.5. Reglas

- **Fin de cada palabra.** El tutorial no explica cómo se calcula; en FurSing el fin de una palabra es el inicio de la siguiente de su misma frase. La última palabra de una frase termina cuando empieza la frase siguiente o tras un tope configurable (1,5 s por defecto), lo que ocurra antes. El tope se cuenta desde el inicio de la palabra. Mientras la palabra siguiente no esté marcada, el fin es provisional: el inicio más el tope, sin pasar del inicio de la siguiente palabra ya marcada ni del final del audio. Marcar la frase siguiente nunca alarga el fin de la última palabra de una frase; solo puede recortarlo.
- **Distancia mínima.** Dos palabras consecutivas empiezan con al menos 50 ms de diferencia, y ninguna dura menos de 50 ms. Una pulsación más cercana a la marca anterior (rebote de la tecla, doble pulsación) se ignora sin consumir palabra.
- **Huecos.** Después de editar la letra pueden quedar palabras sin marcar entre palabras marcadas. La marca de una palabra así tiene que caer entre sus vecinas ya marcadas; si no, se ignora.
- **Reanudación.** Al retomar, el audio repite la última palabra marcada. Una pulsación a menos de 150 ms del inicio de esa palabra se ignora, para que seguir el ritmo sobre la palabra repetida no se tome por la siguiente.
- **Orden.** Las palabras no se solapan ni cambian de orden: al arrastrar, el movimiento se detiene en las palabras vecinas.
- **Borde compartido.** Dentro de una frase, el fin de una palabra suele ser el inicio de la siguiente. Ese borde es uno solo: al mover el inicio de la palabra de la derecha, el fin de la anterior lo acompaña. Para abrir una pausa entre las dos se arrastra el borde con `Ctrl` pulsado, que mueve solo el fin de la palabra de la izquierda. Entre frases distintas, mover una nunca alarga la última palabra de la anterior; solo la recorta si la alcanza.
- **Corregir una palabra no mueve las demás.** Un ajuste cambia el inicio o el fin de la palabra tocada y, como mucho, el fin de la anterior. El inicio de cualquier otra palabra queda como estaba.
- **Precisión.** Depende de la práctica del usuario; por eso existe el ajuste fino.
- **Sin límite de palabras.** Las canciones largas simplemente llevan más tiempo.

### 4.3.6. Entradas y salidas

- **Entradas:** pulsaciones de `Espacio`; arrastres del ratón.
- **Salidas:** cada palabra con su inicio y su fin en milisegundos.

### 4.3.7. Implementación en Windows

- **Reloj.** El tiempo de cada marca es la posición de reproducción que informa el dispositivo de audio (WASAPI, a través de `GetPosition` del reproductor de NAudio). No se usa un temporizador de interfaz ni la hora del sistema: se retrasan cuando la interfaz está ocupada y el error acabaría en el karaoke. La posición se lee en la primera instrucción del manejador de la tecla; si la pulsación esperó en la cola de mensajes entre 20 y 500 ms porque la interfaz estaba ocupada, esa espera se resta.
- **Teclado.** La tecla se captura a nivel de ventana (`PreviewKeyDown`) y se marca como manejada. En WPF la barra espaciadora activa el botón que tenga el foco, así que sin esto una pulsación podría accionar otro control en mitad de la sincronización. Qué hace cada tecla según el modo y el control que tiene el foco lo decide una función pura con pruebas unitarias.
- **Repetición automática.** Windows repite la tecla si se mantiene pulsada; esas repeticiones se descartan con `KeyEventArgs.IsRepeat`.
- **Pérdida de foco.** Si la ventana deja de estar activa durante la sincronización, esta se detiene y el audio se pausa: las teclas ya no llegarían y las marcas se perderían sin aviso.
- **Compensación de latencia.** Ajuste global de 0 a 1000 ms que se resta a cada marca, para compensar el tiempo de reacción y la latencia de salidas lentas como el audio Bluetooth. El resaltado de la palabra cantada usa la misma compensación. Se guarda, junto con el tope de fin de frase, en `settings.json`.
- **Reglas en el núcleo.** Las reglas de marcado, la sesión de sincronización y la fusión de letra viven en `FurSing.Core` (`Timing`, `Lyrics`), sin dependencias de interfaz ni de audio, y se prueban con xUnit.
- **Línea de tiempo.** Control propio dibujado con SkiaSharp que solo pinta el rango visible. `Ctrl+rueda` hace zoom (de 20 a 1200 píxeles por segundo) y la rueda, con `Mayús` o sin ella, desplaza en horizontal. Mientras suena, la vista sigue al cursor hasta que el usuario la mueve a mano.
- **Forma de onda.** Se calcula una vez, en segundo plano, al decodificar el audio: el pico de cada tramo de 10 ms. Al dibujar, cada píxel toma el pico de los tramos que abarca.
- **Ajustes con pruebas.** Qué se toca con el ratón, la conversión entre tiempo y píxeles y el arrastre son clases sin dependencia de WPF, con pruebas unitarias; las reglas de mover y redimensionar están en `FurSing.Core` (`TimingEdit`). Cada movimiento de un arrastre se aplica sobre los tiempos que había al empezar, así que cancelar con `Esc` lo deja todo como estaba.

---

## 4.4. Diseño visual

### 4.4.1. Propósito
Definir la apariencia del karaoke: fondo, colores, fuente, estilo del texto, disposición de la letra, tarjeta de título, transiciones y efectos de palabra.

### 4.4.2. Funcionalidades

- **Fondo.** Sustituir el fondo predeterminado por una imagen propia (soltándola en la ventana), por varias imágenes que se turnan o por un video en bucle; oscurecerlo y, si se quiere, hacerlo reaccionar a la música (4.4.7).
- **Texto.** Color, fuente, tamaño, interlineado, alineación (izquierda, centro, derecha) y número de líneas visibles a la vez; además negrita, cursiva, mayúsculas, espaciado entre letras y entre palabras, contorno, sombra y posición vertical.
- **Tarjeta de título.** Presentar el título, el artista y el álbum al empezar el video (4.4.8).
- **Transiciones y efectos.** Cómo aparece y se va cada página de letra y cómo se ilumina cada palabra, para todo el proyecto o por palabra (4.4.9).
- **Vista previa.** Calidad y fotogramas por segundo elegibles (4.4.10).

### 4.4.3. Interfaz

- En la app de referencia el estilo está en una ventana de preferencias (`Settings` > `Preferences` > `Karaoke`). En FurSing está en la ventana principal, para ver el efecto de cada cambio sin cerrar nada: el panel de los módulos Estilo y Escena queda a la izquierda de la tarjeta «Vista previa». Las páginas de cada módulo se eligen con píldoras bajo el título.

  | Página | Controles |
  |---|---|
  | Estilo > Texto | Lista de fuentes y tamaño; interlineado, letras (%) y palabras (%); los interruptores Negrita, Cursiva y Mayúsculas |
  | Estilo > Color | Color del texto y color de resaltado: cada color se elige con una muestra, un cuadro `#RRGGBB` y una fila de colores preparados |
  | Estilo > Efectos | Contorno (color, grosor, opacidad) y sombra (color, distancia, desenfoque, opacidad); los colores llevan muestra y cuadro `#RRGGBB`, sin colores preparados |
  | Estilo > Posición | Alineación, líneas visibles, posición vertical (Arriba, Centro, Abajo) y margen (%) |
  | Escena > Portada | Mostrar portada, mostrar el artista, mostrar el álbum y duración (s) (4.4.8) |
  | Escena > Transiciones | Entrada y salida de página, duración (ms) y efecto de las palabras, con la nota «Valen para todo el proyecto. Para una sola palabra, elígela en la línea de tiempo.» (4.4.9) |
  | Escena > Fondo | Tipo y los controles de ese tipo, oscurecer y reacción a la música (4.4.7) |

- Los valores numéricos son cuadros: se escribe y se confirma con `Intro` o al salir del cuadro, y el valor se lleva al límite más cercano; en Fondo cada valor tiene además un deslizador. Las unidades van en la etiqueta o en la descripción emergente.
- Vista previa que refleja cada cambio al momento y muestra el cuadro del instante en que está la reproducción (4.4.10).

### 4.4.4. Reglas

- **Dos colores.** El tutorial solo menciona "el color del texto", pero un karaoke necesita dos: el color base de la letra aún no cantada y el color de resaltado, que avanza sobre cada palabra entre su inicio y su fin.
- **Fondo predeterminado.** Si no se carga una imagen se usa un fondo propio de FurSing. La app de referencia muestra un fondo azul con su logo; ese recurso no se reutiliza.
- **Líneas visibles.** Solo se muestran las configuradas (de 1 a 4; 2 o 3 es lo habitual) para que la lectura sea cómoda.
- **Páginas.** La letra se muestra por páginas de tantas frases como líneas visibles. Una estrofa nueva siempre abre página. Una página aparece 2 s antes de que empiece su primera palabra (o cuando termina la anterior, si falta menos) y se queda 0,6 s después de la última (esa ventana es la que usan las transiciones de 4.4.9); entre dos páginas separadas por un tramo instrumental no se muestra letra. Una página sin ninguna palabra sincronizada no se muestra.
- **Resaltado.** El color de resaltado avanza de izquierda a derecha sobre cada palabra entre su inicio y su fin, y la palabra ya cantada se queda resaltada. Las palabras sin sincronizar no se resaltan.
- **Tamaños relativos al cuadro.** El tamaño de fuente se define para un cuadro de 1080 píxeles de alto y se escala con la resolución: un export a 720p se ve igual que uno a 1080p, solo más pequeño.
- **Colocación.** Con posición vertical Centro, las frases ocupan filas fijas, centradas en vertical, para que el texto no salte entre páginas; el margen lateral es el 6 % del ancho. Si una frase no cabe a lo ancho, se reduce la letra de toda su página, hasta un 40 % como mucho. El bloque de frases nunca ocupa más del 90 % del alto: si con el tamaño, el interlineado y las líneas elegidos no cabe, todo se reduce en proporción.
- **Legibilidad.** Por defecto el texto se dibuja en negrita y con un contorno oscuro, para que se lea sobre cualquier fondo. Ambas cosas se pueden cambiar (siguiente regla).
- **Estilo del texto.** Todo lo que sigue se define en proporción al tamaño de la letra, así que se escala con la resolución como ella. **Negrita** (sí por defecto) y **Cursiva** (no); si la fuente no tiene cursiva propia, la letra se inclina. **Letras:** espacio extra tras cada carácter, de −5 a 50 % del tamaño (0 por defecto; no hay espacio extra tras el último carácter de una palabra). **Palabras:** espacio entre palabras, de 50 a 300 % del espacio de la fuente (100 por defecto). **Mayúsculas:** se dibuja en mayúsculas sin cambiar el texto guardado. **Contorno:** negro, con opacidad del 80 % y grosor del 8 % del tamaño por defecto; grosor de 0 a 20 % (0 es sin contorno; con contorno, el trazo no baja de 2 píxeles del cuadro). **Sombra:** negra, con opacidad del 60 %, distancia de 0 (sin sombra) a 20 % hacia abajo y a la derecha y desenfoque de 0 a 20 %; es la silueta de contorno, relleno y emojis de color de toda la página, dibujada debajo de todo, de modo que lo que se solapa no suma opacidad. **Posición vertical:** Centro (por defecto), Arriba o Abajo; Arriba y Abajo pegan el bloque de frases a ese borde a la distancia del margen (6 % del alto por defecto, de 0 a 40 %), y Abajo coloca el bloque según las frases que la página realmente tiene, de modo que una página de una frase queda en el margen inferior. El margen no cuenta con Centro.
- **Ajuste del fondo.** La imagen cubre todo el cuadro conservando su proporción y recortando lo que sobre. Si al abrir un proyecto su imagen de fondo no está, se usa el fondo predeterminado y se conserva la referencia. Un proyecto con una imagen de fondo pero con el tipo Degradado dibuja el degradado y no avisa de ningún archivo que falte.
- **Límites.** Tamaño de 16 a 200, interlineado de 0,8 a 3, líneas visibles de 1 a 4, letras de −5 a 50, palabras de 50 a 300, contorno de 0 a 20 y opacidades de 0 a 100, sombra (distancia y desenfoque) de 0 a 20, margen vertical de 0 a 40, transición de 0 a 2000 ms, portada de 1 a 15 s, imágenes de fondo hasta 50, cada imagen de 2 a 60 s, fundido de 0 a 3000 ms, oscurecer de 0 a 80 e intensidad de 0 a 100. Un valor fuera de rango se lleva al límite más cercano, también al abrir un proyecto editado a mano.

### 4.4.5. Entradas y salidas

- **Entradas:** imágenes o video de fondo; parámetros de texto, de portada, de transiciones y de efectos.
- **Salidas:** estilo visual, portada y efectos guardados en el proyecto.

### 4.4.6. Implementación en Windows

- **Fuentes.** Se listan las instaladas en Windows usando el mismo motor que dibuja (SkiaSharp), para que una fuente elegida se vea igual en la vista previa y en el export. Fuente inicial: Segoe UI.
- **Selector de color.** WPF no incluye uno; se usa uno propio sencillo (muestra, cuadro hexadecimal y colores preparados).
- **Números con decimales.** Los cuadros de tamaño e interlineado aceptan coma o punto como separador decimal, sea cual sea el idioma de Windows. (WPF convierte por defecto con la cultura inglesa y leería «1,5» como 15.)
- **Fuente que no está instalada.** Si el proyecto usa una fuente que el equipo no tiene, sigue apareciendo en la lista y se dibuja con Segoe UI hasta que se elija otra.
- **Imágenes.** JPG y PNG, cargadas con SkiaSharp. También se puede soltar una imagen en la ventana para ponerla de fondo.
- **Espaciado entre letras.** Cada grupo de caracteres que se ve como uno se mide por separado, para que lo que se mide sea exactamente lo que se dibuja; por eso, con un espaciado distinto de 0, se pierde el ajuste fino entre pares de letras dentro de una palabra. El resaltado y el contorno terminan justo en el final de la palabra aunque haya espaciado, cursiva o mayúsculas.
- **Fondo predeterminado.** Un degradado vertical propio, de `#1F1147` arriba a `#0A2540` abajo.
- **Caracteres que la fuente no tiene.** Cuando la fuente elegida no tiene un carácter (otro alfabeto, ideogramas, emojis, símbolos como ♪), ese tramo de la palabra se dibuja con otra fuente instalada que sí lo tenga, elegida según los idiomas del proyecto: un mismo ideograma se ve con la fuente japonesa, la coreana o la china según corresponda. El contorno y el resaltado cruzan la palabra entera aunque cambie de fuente. Los emojis de color se dibujan con sus propios colores, sin contorno y sin cambiar al resaltarse. Un carácter que ninguna fuente instalada tiene se ve como un recuadro. No hay composición de escritura: el árabe y el hebreo no se enlazan ni van de derecha a izquierda, los signos del hindi o del tailandés pueden quedar mal colocados, y las secuencias de emojis (tonos de piel, familias, banderas) se reducen a su primer emoji.
- **Un solo renderizador.** `FurSing.Rendering` recibe el proyecto y un instante `t` y dibuja el cuadro completo sobre una superficie: fondo, portada o página de letra, con sus transiciones y efectos. La vista previa le pasa la posición del audio; el export le pasa `n / fps`. No hay un segundo camino de dibujo que pueda divergir.

### 4.4.7. Fondos

Lo que hay detrás de la letra se elige en Escena > Fondo, con la lista «Tipo»:

| Tipo | Qué dibuja |
|---|---|
| Degradado | El fondo predeterminado de FurSing (el de un proyecto nuevo) |
| Imagen | Una imagen JPG o PNG que cubre todo el cuadro |
| Varias imágenes | Una lista de imágenes que se turnan |
| Video | Un video que se repite en bucle |

Los controles que se ven dependen del tipo; «Oscurecer» y «Reaccionar a la música» valen para todos.

- **Imagen.** «Elegir imagen…» y «Quitar» (que vuelve al fondo predeterminado), con el nombre del archivo. Soltar una imagen en la ventana la pone de fondo y pasa el tipo a Imagen.
- **Varias imágenes.** «Añadir imágenes…» abre un diálogo de selección múltiple (JPG, JPEG, PNG). Hasta 50 imágenes; cada fila se puede subir, bajar o quitar, y «Quitar todas» vacía la lista. Una imagen que ya está en la lista no se repite. Añadir imágenes no cambia el tipo. «Cada imagen (segundos)» va de 2 a 60 (8 por defecto) y «Fundido (milisegundos)» de 0 a 3000 (800 por defecto; 0 es un corte). La imagen que se ve en el instante `t` es la número `⌊t / segundos⌋` módulo la cantidad; en los últimos milisegundos de fundido de cada turno, la siguiente entra encima en un fundido cruzado. Las imágenes que no se pueden cargar se saltan y el reparto se recalcula con las demás; si no queda ninguna, se dibuja el degradado; con una sola imagen, el fondo es como el tipo Imagen. La lista muestra un aviso en la fila del archivo que falta.
- **Video.** «Elegir video…» y «Quitar» (MP4, MOV, MKV, WEBM, AVI, M4V). Se repite en bucle y su sonido no se usa; el audio del video sigue siendo el de la canción. Hace falta FFmpeg: si no se encuentra, la página lo avisa. El video cubre el cuadro conservando su proporción y recortando lo que sobre, y el fotograma que se ve en el instante `t` es el del video en `t` módulo su duración. Mientras no hay fotograma disponible (al arrancar, o con el archivo o FFmpeg ausentes) se dibuja el degradado.
- **Oscurecer.** De 0 a 80 % (0 por defecto) de negro sobre el fondo, para que la letra se lea.
- **Reaccionar a la música.** Casilla y «Intensidad» de 0 a 100 (50 por defecto; la intensidad solo está activa con la casilla marcada). El fondo (nunca la letra) crece sobre el centro del cuadro hasta un 6 % y se aclara hasta un 15 % (una capa blanca) en proporción a la intensidad y al volumen de ese instante. El volumen sale de los picos de la forma de onda, suavizados con un ataque rápido (30 ms) y una caída lenta (250 ms) y normalizados por el pico más alto de la canción, así que una canción baja también se mueve. Primero se oscurece y después se aclara, para que el latido se vea aunque el fondo esté muy oscurecido. Es determinista: vista previa y export dan el mismo valor en el mismo instante.
- **Archivos que faltan.** Un proyecto se abre aunque falte alguna imagen o el video: la referencia se conserva, el tipo Imagen cae al degradado, el pase de imágenes se salta las que faltan, y un texto bajo los controles dice cuáles no se encuentran. Al exportar, si falta algún archivo del tipo elegido, la app pregunta («No se encuentra el fondo (…). El video se exportará con el fondo predeterminado. ¿Continuar?»); con «No» no se abre el diálogo de exportar.
- **Mientras se sincroniza** los controles de imágenes y de video están desactivados.

**Implementación.** El dibujo no carga archivos por su cuenta: pide a una *fuente de fondo* (`IBackgroundSource`) que dibuje el fondo del instante `t`, y si la fuente no tiene nada que dibujar todavía, usa el degradado. Hay una fuente para una imagen y otra para el pase de imágenes (que decodifica sobre la marcha y guarda como mucho la actual y la siguiente), en `FurSing.Rendering`, y una para el video en `FurSing.Media`. Esta lanza `ffmpeg.exe` sin ventana, con el video en bucle sin fin, escalado y recortado al tamaño del cuadro y a los fotogramas por segundo pedidos, sin audio, y lee fotogramas BGRA crudos de su salida estándar en un hilo aparte. Una petición seguida se atiende del proceso en marcha; un salto hacia atrás de más de dos fotogramas, o hacia adelante de más de 2 s, lo reinicia en esa posición. La duración del video se lee con `ffprobe` junto a `ffmpeg` o, si no está, del encabezado de `ffmpeg -i`. En la vista previa la fuente espera como mucho unos milisegundos por un fotograma y enseña el anterior mientras llega el nuevo; en el export espera el fotograma exacto, de modo que el video nunca tiene un hueco. Un archivo que no es video, o un proceso que muere, hacen que esa fuente deje de dibujar sin lanzar errores.

### 4.4.8. Tarjeta de título

Al empezar el video, antes de la primera frase, se presenta la canción: el título, y debajo el artista y el álbum si se pidió.

- **Controles** (Escena > Portada): «Mostrar portada al inicio» (activada en un proyecto nuevo), «Mostrar el artista» (activada) y «Mostrar el álbum» (desactivada), que quedan desactivadas mientras la portada esté apagada, y «Duración de la portada (s)» de 1 a 15 (4 por defecto).
- **Contenido.** El título (en tamaño 1,25 veces el de la letra), el artista (0,75) y el álbum (0,6), con la fuente, los colores, el contorno, la sombra, las mayúsculas y el espaciado entre letras del estilo, centrados y sin resaltado. Un artista o un álbum en blanco no se dibuja.
- **Cuándo se ve.** Desde el instante 0, ya a plena opacidad (el primer cuadro del video y la vista previa de un proyecto recién abierto la muestran entera), y desaparece con un fundido lineal de 400 ms. Termina cuando se cumple la duración elegida o 200 ms antes de que aparezca la primera página de letra, lo que ocurra antes. Si el título está en blanco, la portada está apagada o queda menos de 1 s, no se dibuja. Mientras se ve no se dibuja ninguna página de letra; el fondo sí.
- **Títulos largos.** Cada entrada se coloca por su cuenta: si cabe, en una línea; si no, se encoge hasta el 70 % para que quepa en una línea; si aun así no cabe, se parte en dos líneas en el espacio que iguala más los anchos, con el mismo tamaño en las dos mitades, y lo que todavía no cabe se encoge hasta caber. Nunca se parte una palabra, y una palabra sin espacios más ancha que el cuadro se encoge. El bloque entero no ocupa más del 90 % del alto: si no cabe, todas las líneas se reducen por igual.
- Se guarda en el proyecto (`titleCard`, sección 6). Los proyectos anteriores a esta función la tienen apagada.

**Límite.** El contorno y la sombra pueden asomar uno o dos píxeles fuera del margen, igual que en la letra: el diseño no les reserva sitio.

### 4.4.9. Transiciones y efectos de palabra

- **Transiciones de página** (Escena > Transiciones, para todo el proyecto). «Entrada de página» y «Salida de página» se eligen por separado entre Corte (ninguna), Fundido, Subir, Bajar y Zoom (Fundido por defecto en un proyecto nuevo), y «Duración (ms)» va de 0 a 2000 (300 por defecto; 0 equivale a Corte). Entrar y salir ocupan los primeros y los últimos milisegundos de la ventana de visibilidad de la página (4.4.4). Fundido cambia la opacidad; Subir y Bajar mueven el bloque 0,6 filas mientras se desvanece (Subir entra desde abajo y sale hacia arriba; Bajar al revés); Zoom escala entre el 85 % y el 100 % sobre el centro del bloque de frases, de modo que un texto alineado a un lado crece en su sitio. Si una página se ve menos de tres veces la duración elegida, la transición dura un tercio del tiempo visible, para que la entrada y la salida nunca se pisen. Toda la página (sombra, contorno, relleno, resaltado, emojis) se mueve junta.
- **Efecto de las palabras** (el mismo lugar, para todo el proyecto). Cómo se ilumina cada palabra al cantarse:

  | Efecto | Qué hace |
  |---|---|
  | Barrido (por defecto) | El resaltado avanza de izquierda a derecha entre el inicio y el fin de la palabra |
  | Instantáneo | La palabra entera se ilumina al empezar |
  | Fundido | El color de resaltado aparece por encima del de texto en un fundido que dura lo que la palabra, sin pasar de 400 ms |
  | Salto | Se ilumina al empezar y crece hasta un 118 % y vuelve a su tamaño en 220 ms, sobre su centro; las vecinas no se mueven, así que la palabra puede tapar un poco a las de al lado mientras salta |
  | Subrayado | Una barra de grosor el 8 % del tamaño de la letra crece bajo la palabra mientras se canta y queda llena; la palabra cambia de color al terminar |

  Una palabra sin sincronizar no se ilumina, y después de su fin toda palabra lleva el resaltado entero con cualquier efecto.
- **Efecto propio de una palabra.** Al elegir una palabra en la línea de tiempo aparece en la cabecera la tira «Palabra: … Efecto […]» con la lista «Igual que el proyecto» y los cinco efectos. Elegir uno lo guarda en esa palabra (`effect`, sección 6); «Igual que el proyecto» lo quita. Se desactiva durante la sincronización y la selección se limpia al cambiar la letra o el proyecto.
- **Cambiar la letra** conserva el efecto de una palabra junto con su tiempo cuando la palabra se conserva (4.2.5); una palabra nueva no lo tiene.
- Los dos tienen vista previa y export idénticos: los dibuja el mismo código.

**Límites.** El subrayado puede tocar el texto de la fila siguiente cuando el interlineado es muy ajustado. Con efecto Salto, la palabra que crece se dibuja encima de las vecinas.

### 4.4.10. Vista previa

- **Dónde.** La tarjeta «Vista previa» a la derecha de la letra, siempre a la vista, con el cuadro 16:9 del instante en que está la reproducción. Su cabecera lleva dos listas compactas: la calidad (Original, Mitad, Cuarto) y los fotogramas por segundo (15, 24, 30 y 60; 30 por defecto). Ninguna cambia el video exportado, y las dos se recuerdan entre sesiones (4.1.7).
- **Calidad.** Mitad y Cuarto dibujan en una superficie con la mitad o la cuarta parte de cada lado del cuadro y la amplían al mostrarla, con un filtro lineal: la letra sale con bordes más gruesos y el equipo trabaja menos. El video de fondo se decodifica a 1280 × 720, 640 × 360 o 320 × 180 según la calidad, y a los fotogramas por segundo de la vista previa sin pasar de 30.
- **Reloj propio.** Mientras suena, la vista previa se repinta al ritmo de la pantalla y lee un reloj suavizado que estima la posición entre las actualizaciones del reproductor: nunca retrocede, no se adelanta más de 100 ms, y un salto de más de 150 ms se toma como un cambio de posición del usuario. Es la misma posición que usa el resaltado de la palabra cantada (con la compensación de latencia). Los fotogramas por segundo son un tope: la app repinta cuando le toca el siguiente fotograma ideal, sin acumular retraso (a 24 fps en una pantalla de 60 Hz salen 24, no 20), y nunca más rápido que la pantalla.
- **En pausa.** Se repinta cuando algo cambia. Si el fondo todavía no está listo (un video que arranca), un reintento cada 100 ms, hasta 40 veces seguidas, lo muestra en cuanto llega.
- **Marco.** El cuadro se coloca en píxeles enteros del dispositivo, y el lado que limita ocupa todo el marco.

**Límites.** No se ha probado en una ventana real la fluidez a 60 fotogramas por segundo, el coste de cada calidad con una pantalla de 60 Hz o más ni el aspecto del marco con otras escalas de pantalla (125 %, 150 %). Queda una columna negra de un píxel en el borde derecho del marco en algunos tamaños de ventana (el cuadro se redondea hacia abajo).

---

## 4.5. Exportación

### 4.5.1. Propósito
Convertir el proyecto (audio, letra sincronizada y estilo) en un video reproducible.

### 4.5.2. Funcionalidades

- **Exportar video.** `Archivo` > `Exportar video`, `Ctrl+E` o el módulo Exportar: elegir resolución, fotogramas por segundo y destino, y generar el MP4. El video lleva todo lo que se ve en la vista previa: la portada, el fondo (imagen, imágenes o video, con su oscurecido y su reacción a la música), las transiciones y los efectos de palabra.
- **Cancelar.** El export se puede interrumpir; el archivo parcial se elimina.

Guardar el proyecto pertenece a la gestión de proyecto (4.1).

### 4.5.3. Interfaz

- Módulo Exportar: un resumen (título y duración del proyecto) y el botón «Exportar video…», que abre el diálogo.
- Diálogo de exportación (`Archivo` > `Exportar video…`, `Ctrl+E`): resolución (1920×1080 por defecto; 1280×720 como alternativa), fotogramas por segundo (24, 25, 30 o 60; 30 por defecto), ruta de destino y botón "Exportar".
- Barra de progreso con porcentaje y botón "Cancelar". El progreso también se ve en el icono de la barra de tareas. Al terminar, mensaje de completado con acceso a la carpeta del archivo; si FFmpeg falla, el mensaje incluye sus detalles técnicos.
- El nombre propuesto es «Artista - Título.mp4» en `Videos\FurSing`; si ya existe, se propone con un número detrás en lugar de sobrescribirlo sin avisar.

### 4.5.4. Proceso

1. El usuario confirma las opciones.
2. El sistema calcula el total de fotogramas: duración del audio × fps, redondeado hacia arriba.
3. Por cada fotograma `n`, dibuja el cuadro del instante `n / fps` y lo envía al codificador.
4. El codificador une el video con el audio original en un MP4.
5. Al terminar, se informa al usuario.

### 4.5.5. Reglas

- **Formato de salida:** MP4 con video H.264 y audio AAC.
- **Export sin conexión al reloj.** La app de referencia exporta reproduciendo la canción y capturando cada fotograma mientras suena, por lo que tarda lo que dura la canción. FurSing genera los fotogramas sin reproducir nada: la duración del export depende solo de la velocidad del equipo y el resultado es idéntico en cada ejecución.
- Solo se puede exportar si hay audio cargado y al menos una palabra sincronizada. Si quedan palabras sin sincronizar, la app avisa y deja continuar.
- El export trabaja sobre una copia del proyecto tomada al empezar, y la resolución y los fotogramas elegidos se guardan en el proyecto.
- El ancho y el alto del video son pares, como exige el formato de color `yuv420p`.
- **Fondo en el export.** La fuente de fondo se crea al empezar con el tamaño y los fotogramas elegidos y se libera al terminar, también si el export falla o se cancela. Un video de fondo se decodifica con un segundo `ffmpeg` y el export espera el fotograma exacto de cada instante, de modo que el resultado no depende de la velocidad del equipo. El fondo reactivo usa el mismo nivel de volumen que la vista previa. Si no se puede crear el fondo, el export termina como fallido con su explicación.
- **Archivos de fondo que faltan.** Si falta una imagen o el video del tipo elegido, la app pregunta después de la advertencia de palabras sin sincronizar y antes de abrir el diálogo si se quiere seguir con el fondo predeterminado (en el pase de imágenes, las que faltan se saltan). Con «No» no se exporta.
- **Portada.** Ocupa el inicio del video, hasta antes de la primera página de letra, sin alargar el audio ni mover ningún tiempo (4.4.8).

### 4.5.6. Entradas y salidas

- **Entradas:** proyecto completo; opciones de exportación.
- **Salida:** un archivo `.mp4`, por defecto en `Videos\FurSing` y con el título de la canción como nombre.

### 4.5.7. Implementación en Windows

FurSing lanza `ffmpeg.exe` como proceso hijo y le escribe los fotogramas sin comprimir por la entrada estándar. El audio se le pasa como archivo.

```
ffmpeg -y
  -f rawvideo -pixel_format bgra -video_size 1920x1080 -framerate 30 -i pipe:0
  -i "cancion.mp3"
  -map 0:v -map 1:a
  -c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p
  -c:a aac -b:a 192k
  -movflags +faststart
  -metadata title="..." -metadata artist="..." -metadata album="..."
  "salida.mp4"
```

- `-pix_fmt yuv420p` es lo que aceptan televisores y reproductores comunes; `+faststart` permite que el video empiece a reproducirse en la web sin descargarse entero.
- **Dónde está FFmpeg.** Se busca `ffmpeg.exe` en una carpeta `ffmpeg` junto a la app y, si no, en el `PATH`. Si no aparece, la app explica cómo instalarlo. El mismo FFmpeg decodifica el video de fondo (4.4.7), en la vista previa y en el export. El instalador no lo incluye por defecto: si al compilarlo existe `installer/ffmpeg/ffmpeg.exe`, lo copia a esa carpeta `ffmpeg` junto a la app; hacerlo o no es la decisión de licencias de la sección 9.
- **Codificador.** `libx264` si el FFmpeg encontrado lo trae (compilaciones GPL); si no, `h264_mf`, el de Windows, con `-b:v 8M` en lugar de `-crf`.
- **Codificación por hardware (opcional, pendiente).** `h264_nvenc` (NVIDIA), `h264_qsv` (Intel) o `h264_amf` (AMD).
- **Sin ventanas y sin molestar.** El proceso se lanza sin consola visible y con prioridad por debajo de la normal, para que el equipo siga respondiendo mientras exporta.
- **Errores.** La salida de error de FFmpeg se lee durante todo el export; si termina con error se muestran sus últimas líneas y se borra el archivo parcial.
- **Archivo temporal.** FFmpeg escribe en un archivo `nombre.parcial.mp4` junto al destino, y solo cuando termina bien se mueve sobre el destino. Un export fallido o cancelado nunca toca un video que ya existiera con ese nombre.
- **Destino.** No puede ser el propio archivo de audio; si no termina en `.mp4`, se le añade.
- **Progreso.** Fotogramas enviados sobre el total, mostrado en la ventana y en el icono de la barra de tareas (`TaskbarItemInfo`).
- **Suspensión.** Durante el export se impide que el equipo entre en suspensión (`SetThreadExecutionState`) y se restaura al terminar.
- **Cancelación.** Se cierra la entrada estándar, se termina el proceso y se borra el archivo parcial.
- **Ejecución.** El export corre en segundo plano; la ventana sigue respondiendo.

---

# 5. Flujos de trabajo

## 5.1. Creación de un karaoke

```mermaid
flowchart TD
    A([Inicio]) --> B[Nuevo proyecto]
    B --> C["Metadatos: título, artista, álbum"]
    C --> D["Cargar audio (arrastrar desde el Explorador)"]
    D --> E["Cargar letra (.txt o texto pegado)"]
    E --> F[Elegir idioma y revisar ortografía]
    D -.->|"alternativa"| E2["Importar subtítulos con tiempos, o transcribir el audio (5.3)"]
    E2 -.-> L
    F --> G[Iniciar sincronización]
    G --> H[Audio en reproducción]
    H --> I["Espacio: marcar el inicio de la siguiente palabra"]
    I --> K{"¿Quedan palabras?"}
    K -->|Sí| H
    K -->|No| L[Fin de la sincronización]
    L --> M{"¿Hay errores de tiempo?"}
    M -->|Sí| N["Ajuste fino en la línea de tiempo"]
    M -->|No| O[Diseño visual]
    N --> O
    O --> P["Estilo, portada, transiciones y fondo"]
    P --> Q[Revisar la vista previa]
    Q --> R["Archivo > Exportar video"]
    R --> S[Generación del video]
    S --> T([MP4 generado])
```

## 5.2. Canal de exportación

```mermaid
flowchart LR
    P["Proyecto .fursing"] --> R["FurSing.Rendering (SkiaSharp)"]
    V["Fondo: imagen, imágenes o video"] --> R
    FB["ffmpeg.exe decodifica el video de fondo"] -.-> V
    R -->|"fotogramas BGRA por stdin"| F[ffmpeg.exe]
    A[Audio original] --> F
    F --> M["MP4: H.264 + AAC"]
```

## 5.3. Letra con tiempos sin sincronizar a mano

```mermaid
flowchart TD
    A([Audio cargado]) --> B{"¿Cómo obtener la letra?"}
    B -->|"Ya hay un archivo con tiempos"| C["Importar subtítulos: .srt, .vtt, .ass, .lrc o texto"]
    B -->|"No hay ninguno"| D["Transcribir audio: nivel e idioma"]
    D --> E{"¿Falta el runtime de Visual C++?"}
    E -->|Sí| F["Aviso: instalarlo con Comprobar requisitos"]
    E -->|No| G{"¿Falta el programa o el modelo?"}
    G -->|Sí| H["Pregunta: qué se descarga, tamaño y origen"]
    H -->|No| Z([Nada ocurre])
    H -->|Sí| I["Descarga verificada (se puede cancelar y continuar)"]
    G -->|No| J["Reconocimiento en segundo plano"]
    I --> J
    J --> K{"¿El proyecto ya tiene letra?"}
    K -->|No| L["Se aplica como letra del proyecto"]
    K -->|Sí| M["Resultado pendiente: Usar como letra o Descartar"]
    M -->|Usar| L
    C --> L
    L --> N["Revisar la letra y corregir los tiempos en Sincronía"]
    N --> O([Seguir con el diseño visual y exportar])
```

La transcripción de una carpeta entera sigue el mismo camino por cada canción, sin tocar el proyecto abierto: cada audio recibe su `.fursing` al lado, y esos proyectos se abren después y se revisan igual.

---

# 6. Formato de proyecto `.fursing`

Archivo JSON en UTF-8. Los tiempos son enteros en milisegundos; una palabra sin sincronizar tiene `startMs` y `endMs` en `null`. Los nombres de las propiedades van en `camelCase` y las enumeraciones, como texto en `camelCase`.

```json
{
  "formatVersion": 5,
  "metadata": { "title": "Mi canción", "artist": "Artista", "album": "Álbum" },
  "languages": ["es", "en"],
  "audio": { "path": "cancion.mp3", "durationMs": 215000 },
  "lines": [
    {
      "startsStanza": true,
      "words": [
        { "text": "Hola,", "startMs": 12340, "endMs": 12800 },
        { "text": "mundo", "startMs": 12800, "endMs": 13650, "effect": "pop" }
      ]
    }
  ],
  "style": {
    "background": "fondo.jpg",
    "backgroundMode": "image",
    "backgroundImages": [],
    "slideSeconds": 8,
    "slideTransitionMs": 800,
    "backgroundVideo": null,
    "backgroundDim": 0,
    "backgroundReactive": false,
    "reactiveStrength": 50,
    "fontFamily": "Segoe UI",
    "fontSize": 64,
    "textColor": "#FFFFFF",
    "highlightColor": "#FF3B30",
    "lineSpacing": 1.2,
    "alignment": "center",
    "linesToDisplay": 2,
    "bold": true,
    "italic": false,
    "letterSpacing": 0,
    "wordSpacing": 100,
    "outlineColor": "#000000",
    "outlineOpacity": 80,
    "outlineWidth": 8,
    "shadowColor": "#000000",
    "shadowOpacity": 60,
    "shadowOffset": 0,
    "shadowBlur": 0,
    "verticalMargin": 6,
    "textCase": "asTyped",
    "verticalPosition": "middle",
    "pageIn": "fade",
    "pageOut": "fade",
    "transitionMs": 300,
    "wordEffect": "wipe"
  },
  "export": { "width": 1920, "height": 1080, "fps": 30 },
  "titleCard": { "enabled": true, "showArtist": true, "showAlbum": false, "durationMs": 4000 }
}
```

- `formatVersion` permite migrar proyectos antiguos cuando cambie el formato. La versión actual es la 5. Un archivo con una versión mayor que la que conoce la app se rechaza con un aviso, en lugar de abrirse a medias; un FurSing más antiguo rechaza así los archivos de una versión posterior en lugar de abrirlos y perder datos al guardar.
- `startsStanza` es `true` en la primera frase de cada estrofa, incluida la primera de la canción.
- **Tiempos coherentes.** `startMs` y `endMs` van juntos: los dos o ninguno. `endMs` es al menos 50 ms mayor que `startMs`. Las palabras sincronizadas están en orden, con al menos 50 ms entre sus inicios y sin solaparse. Puede haber palabras sin sincronizar entre palabras sincronizadas. Al abrir, la app repara un archivo que no lo cumpla.
- `languages` son los idiomas de la letra: de uno a tres códigos ISO 639-1 en minúsculas, el principal primero. Las variantes regionales no se conservan: `pt-BR` se lee como `pt`. Una lista vacía o con valores no válidos se repara al abrir (queda `["es"]` si no se salva ninguno).
- `audio` es `null` mientras el proyecto no tenga audio.
- **Rutas.** `audio.path`, `style.background`, `style.backgroundVideo` y cada entrada de `style.backgroundImages` son relativos a la carpeta del proyecto cuando el archivo está dentro de ella; absolutos en caso contrario.
- **Fondo.** `style.backgroundMode` es `default`, `image`, `slideshow` o `video` y dice cuál de las fuentes se usa. `style.background` es la imagen del modo `image` (`null`: sin imagen); `style.backgroundImages`, las imágenes del modo `slideshow`, en orden (hasta 50, solo textos no vacíos); `style.backgroundVideo`, el video del modo `video`. Los archivos que no estén se conservan como referencia.
- **Estilo del texto.** `bold`, `italic`, `letterSpacing` (% del tamaño), `wordSpacing` (%), `outline*` y `shadow*` (colores, opacidades en %, grosor, distancia y desenfoque en % del tamaño), `verticalMargin` (% del alto), `textCase` (`asTyped` o `upper`) y `verticalPosition` (`top`, `middle` o `bottom`). Los límites están en 4.4.4.
- **Transiciones y efectos.** `pageIn` y `pageOut` (`none`, `fade`, `slideUp`, `slideDown` o `zoom`), `transitionMs` y `wordEffect` (`wipe`, `instant`, `fade`, `pop` o `underline`). En una palabra, `effect` (los mismos efectos) la distingue del proyecto; si falta, la palabra usa `style.wordEffect`.
- `titleCard` es la tarjeta de título; `durationMs` va de 1000 a 15 000.
- **Reparación al abrir.** Un texto de enumeración que no es ninguno de los nombres conocidos se quita y vale el valor por defecto (o, en una palabra, el del proyecto); la excepción es `style.alignment`, cuyo texto desconocido no se repara y hace que el archivo se rechace como contenido no válido; un número fuera de rango se lleva a su límite; la lista de imágenes se recorta y se limpia. Un valor de tipo equivocado (un número donde va un texto, por ejemplo) hace que el archivo se rechace como contenido no válido.

**Versiones del formato.**

- **Versión 1.** Un solo idioma en `language`.
- **Versión 2.** `languages`, la lista de idiomas. Al abrir un archivo de la versión 1 la app lo convierte en memoria (`"language": "es"` pasa a `"languages": ["es"]`).
- **Versión 3.** El estilo avanzado del texto (negrita, cursiva, espaciados, contorno, sombra, mayúsculas, posición y margen vertical) y `titleCard`. Un archivo anterior no tenía portada: al abrirlo se lee con la portada desactivada (`"enabled": false`), y sus campos de estilo nuevos toman los valores por defecto, con los que se ve igual que antes.
- **Versión 4.** `pageIn`, `pageOut`, `transitionMs`, `wordEffect` y, por palabra, `effect`. Un archivo anterior se veía sin transiciones: al abrirlo se leen `pageIn` y `pageOut` como `none`, para que no cambie su aspecto; los proyectos nuevos empiezan con `fade`.
- **Versión 5.** Las fuentes de fondo: `backgroundMode`, `backgroundImages`, `slideSeconds`, `slideTransitionMs`, `backgroundVideo`, `backgroundDim`, `backgroundReactive` y `reactiveStrength`. Al abrir un archivo anterior, `backgroundMode` es `image` si tenía imagen de fondo y `default` si no; lo demás toma los valores por defecto.
- Un archivo de una versión anterior a la 5 se convierte en memoria al abrirlo y se escribe como versión 5 la próxima vez que se guarda; el archivo no se toca hasta entonces.

---

# 7. Diferencias con la app de referencia

| Aspecto | App de referencia | FurSing |
|---|---|---|
| Licencia | De pago (unos 39 USD según el narrador), activación en línea y límite de dispositivos | Sin licencias ni activación |
| Exportación | En tiempo real: tarda lo que dura la canción | Fotograma a fotograma, sin reproducir |
| Fondo predeterminado | Azul con su logo | Fondo propio de FurSing |
| Formato de proyecto | Propio de la app, no documentado en el tutorial | `.fursing`, JSON documentado en la sección 6 |
| Sincronización con IA | Presente en versiones recientes, según el narrador | Transcripción automática local (whisper.cpp) que entrega un borrador de letra con tiempos; la sincronización sigue siendo manual (4.2.9) |
| Interfaz | En inglés, por las etiquetas que cita el tutorial | En español (ver sección 9) |

El tutorial menciona dos cifras distintas para el límite de dispositivos (2 y 3). Al no haber licencias en FurSing, la contradicción no afecta al proyecto.

---

# 8. Hoja de ruta

| Hito | Entregable | Criterio de terminado |
|---|---|---|
| M0 | Solución creada con los cuatro proyectos y el de pruebas | Compila y abre una ventana vacía |
| M1 | Modelo, tokenizador y lectura/escritura de `.fursing` | Pruebas de ida y vuelta del formato y de la división de la letra en verde |
| M2 | Carga de audio y letra; reproducción | Se arrastra un MP3 y un `.txt` con tildes y se oye y se lee bien |
| M3 | Sincronización con `Espacio` y limpiar sincronización | Una canción completa queda marcada y se puede guardar y reabrir |
| M4 | Línea de tiempo con forma de onda, mover y redimensionar | Se corrige una palabra mal marcada sin afectar a las demás |
| M5 | Estilos y vista previa | Los cambios de estilo se ven al momento y se guardan en el proyecto |
| M6 | Exportación a MP4 | El video se reproduce en el reproductor de Windows y coincide con la vista previa |
| M7 | Acabado Windows: instalador, asociación `.fursing`, recientes y Jump List, DPI | Instalación limpia en un equipo sin .NET y apertura por doble clic |
| M8 | Experiencia de uso: guía inicial, sugerencias y rediseño minimalista con botones más claros | Alguien que abre la app por primera vez completa un karaoke corto sin ayuda externa |
| M9 | Idiomas de la letra: detección automática, selector ampliado y mezcla de idiomas | Al pegar una letra la app propone su idioma, y una canción en dos idiomas guarda los dos |
| M10 | Estilo avanzado de la letra y tarjeta de título: negrita, cursiva, mayúsculas, espaciado entre letras y entre palabras, contorno y sombra configurables, posición vertical; al empezar, el video presenta el título, el artista y el álbum (4.4.4, 4.4.8) | El video empieza presentando la canción y dos proyectos de la misma canción pueden verse distintos |
| M11 | Transiciones de página (corte, fundido, subir, bajar, zoom) y efectos de palabra (barrido, instantáneo, fundido, salto, subrayado), para todo el proyecto o por palabra (4.4.9) | Se elige una transición para el proyecto y otro efecto para una palabra, y se ven igual en la vista previa y en el video |
| M12 | Ventana por módulos (riel y franja de guía), aspecto propio en oscuro y claro, ventana de Ajustes con tema e icono elegibles, y los controles de M10 y M11 (4.1.3, 4.1.7) | Quien abre la app reconoce FurSing y encuentra cada cosa en su módulo |
| M13 | Vista previa y fondos: calidad (original, mitad, cuarto) y fotogramas por segundo elegibles; varias imágenes o un video en bucle de fondo; oscurecer; fondo reactivo a la música; el export con todo ello (4.4.7, 4.4.10) | El fondo puede ser un video en bucle o varias imágenes, y se ve igual en la vista previa y en el MP4. La fluidez de la vista previa en un equipo modesto no se ha comprobado en una ventana real |
| M14 | Importar subtítulos y letras con tiempos: `.srt`, `.vtt`, `.ass`/`.ssa`, `.lrc` y texto (4.2.8) | Se importa un `.srt` con sus tiempos y la letra queda sincronizada |
| M15 | Transcripción automática con whisper.cpp como programa externo: tres niveles, canción actual o carpeta entera en segundo plano, descargas verificadas y comprobación del runtime de Visual C++ en el comprobador de requisitos (4.2.9) | Una canción se transcribe a un borrador de letra con tiempos y una carpeta de canciones se transcribe sola mientras se trabaja en otra. Los tiempos sobre voz cantada no se han medido |

M8 y M9 nacen de la retroalimentación de uso del 26-11-2026. M10 a M15, de la del 27-11-2026. La ventana de M15 (la tarjeta «Transcribir audio» del módulo Letra y la sección «Transcripción» de Ajustes) se está construyendo; 4.2.9 y 4.1.7 la describen según su contrato de interfaz.

---

# 9. Decisiones abiertas

1. **Interfaz: WPF o WinUI 3.** Este documento asume WPF. WinUI 3 da un aspecto más actual de Windows 11 a cambio de un ecosistema menos maduro. Cambiarlo afecta a `FurSing.App` y a 2.2; el resto del documento se mantiene.
2. **Idioma de la interfaz.** Implementado según la propuesta: español, con los textos en `Resources/Strings.resx`. Añadir inglés es crear un `Strings.en.resx`; cambiar el idioma base sigue siendo posible.
3. **Distribución de FFmpeg.** `libx264` solo viene en las compilaciones GPL de FFmpeg. Si FurSing se publica con FFmpeg incluido, hay que cumplir la licencia de la compilación elegida. Alternativa: compilación LGPL usando `h264_mf` (el codificador de Windows) o los codificadores por hardware.
4. **Tipo de instalador.** Inno Setup es la propuesta. MSIX solo compensa si se quiere publicar en Microsoft Store.
5. **Qué descarga la transcripción y de dónde.** La app lleva fijados el programa (whisper.cpp, build `b5907`, desde `github.com`) y los tres modelos (desde `huggingface.co`) con su tamaño y su SHA-256. Si el proveedor retira un archivo o cambia la dirección, la descarga falla hasta publicar una versión de FurSing con los datos nuevos; no hay forma de usar siempre «la última». La alternativa es incluir el programa y un modelo en el instalador, a cambio de peso y de la misma decisión de licencias que FFmpeg (3). El runtime de Visual C++ que el programa necesita lo instala el comprobador de requisitos, no la app.
6. **Precisión de la transcripción con voz cantada.** Nadie ha medido los tiempos de palabra sobre una canción, y los modelos de los tres niveles (small, medium y large-v2) no se han ejecutado todavía con el programa. Antes de prometer un nivel de acierto conviene medir con grabaciones reales; mientras tanto el resultado se presenta siempre como borrador.
7. **Windows en alto contraste.** El aspecto propio de FurSing no adopta los colores del sistema en ese modo. Tratarlo exige un tema aparte que use las claves de color del sistema.
8. **Comprobaciones con ventana real.** Las pantallas de M12 a M15 se dibujaron y revisaron fuera de pantalla, en los dos temas y a dos tamaños de ventana. Quedan por confirmar en una ventana real: los anillos de foco, el paso con el ratón y el teclado por el riel y las píldoras, la fluidez de la vista previa a 60 fotogramas por segundo, el aspecto con otras escalas de pantalla y el cambio de tema en caliente.
