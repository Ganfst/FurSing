DOCUMENTACION_COMPLETA_APLICACION.md

# 1. Rol y objetivo

**Rol:** Analista de sistemas, arquitecto de software, diseñador UX/UI y analista funcional especializado en ingeniería inversa de aplicaciones.

**Objetivo:** Analizar exhaustivamente el video de YouTube proporcionado y extraer toda la información posible sobre la aplicación **Míko Karaoke**. Reconstruir documentalmente cómo funciona la aplicación, identificando sus módulos, funcionalidades, pantallas, procesos, interacciones, reglas de negocio y relaciones entre sus componentes.

**Resultado:** Un documento técnico y funcional en formato Markdown que permite a otro desarrollador, analista o modelo de IA comprender la aplicación sin necesidad de volver a ver el video completo.

---

# 2. Material de entrada

**Video de YouTube:**
- **Fuente:** Transcripción proporcionada del tutorial.
- **Idioma:** Español (Latino).

**Información adicional:**
- **Nombre de la aplicación:** Míko Karaoke (referenciado como "Míico" o "médico" en la transcripción por errores de transcripción automática, pero visualmente es Míko Karaoke).
- **Objetivo de la aplicación:** Creación profesional de videos de karaoke (sincronización de letra y audio) para uso personal, regalos o comercialización.
- **Tipo de aplicación:** Software de escritorio (Desktop Application), Windows.
- **Tecnologías conocidas:** .NET/Windows Forms (interfaz típica de desarrollo rápido de escritorio), exportación de video MP4 (H.264/MPEG).
- **Contexto adicional:** El software se utiliza principalmente para la sincronización manual palabra por palabra, aunque existen métodos de IA en versiones más recientes.

---

# 3. Análisis general de la aplicación

### 3.1. Características principales
- **Nombre:** Míko Karaoke.
- **Propósito principal:** Permitir a usuarios crear videos de karaoke de alta calidad sincronizando manualmente la letra de una canción con su pista de audio.
- **Problema que resuelve:** La necesidad de una sincronización precisa y estilizada que las herramientas automáticas (IA) a veces no logran, o la necesidad de personalización avanzada (fondos, colores, fuentes) que las apps web básicas no ofrecen.
- **Tipo de usuarios:** Creadores de contenido, empresas de eventos, usuarios domésticos que crean regalos personalizados, pequeños estudios de producción.
- **Necesidades que satisface:** Control total sobre el timing, personalización visual completa, exportación lista para TV/Redes.
- **Funciones principales:**
    1. Carga de audio y letra.
    2. Sincronización manual (Spacebar Sync).
    3. Ajuste fino (drag & drop) de frases y palabras.
    4. Personalización visual (fondos, colores, fuentes).
    5. Exportación a video MP4.
- **Características secundarias:** Soporte para metadatos (título, álbum, artista), validación ortográfica manual, gestión de licencias (limitación por dispositivo).
- **Tipo de sistema:** Herramienta de autoría (Authoring Tool) / Editor no lineal de karaoke.
- **Dependencias externas:** Licencia de software (servicio de activación), reproductor de video para previsualización.
- **Alcance:** Edición de un proyecto de karaoke desde cero hasta su exportación final.

### 3.2. Descripción general del funcionamiento
El usuario inicia el programa, crea un nuevo proyecto en el modo "Maker", arrastra un archivo de audio (MP3) y un archivo de texto con la letra. El sistema carga ambos elementos. El usuario activa el modo de sincronización, donde el audio comienza a reproducirse automáticamente. Mientras escucha, el usuario presiona la barra espaciadora para marcar el inicio de cada palabra. Una vez marcada la letra, el sistema genera una línea temporal (timeline) con las palabras. El usuario puede luego ajustar manualmente la posición y duración de cada palabra/frase arrastrándolas en la interfaz para lograr una sincronización perfecta. Finalmente, se configuran los estilos visuales (fondo, color de texto) y se exporta el proyecto como un archivo de video MP4.

---

# 4. Desglose completo de módulos

## 4.1. Módulo de Gestión de Proyecto (Home/Project Setup)

### 4.1.1. Propósito
Permitir al usuario crear un nuevo proyecto de karaoke, definir sus metadatos y cargar los recursos base (audio y letra).

### 4.1.2. Funcionalidades

#### 4.1.2.1. Creación de Nuevo Proyecto
- **Nombre:** Crear Proyecto.
- **Descripción:** Iniciar un nuevo archivo de trabajo en Míko.
- **Objetivo:** Preparar el entorno de trabajo vacío.
- **Acciones:** Hacer clic en "New Project" o similar al abrir el programa.
- **Resultado:** Se abre la ventana principal del editor (Modo Maker).

#### 4.1.2.2. Ingreso de Metadatos
- **Nombre:** Configurar Metadatos.
- **Descripción:** Definir título, álbum y artista de la canción.
- **Objetivo:** Insertar metadatos en el archivo de video exportado y organizar el proyecto.
- **Acciones:**
    1. Localizar campos de texto para "Title", "Album", "Artist".
    2. Ingresar el texto correspondiente.
- **Información generada:** Metadatos incrustados en el proyecto.
- **Relación:** Se utiliza antes de la sincronización para mantener el orden.

### 4.1.3. Interfaz de usuario
- **Pantalla inicial:** Ventana de bienvenida o gestión de proyectos.
- **Campos de entrada:**
    - `txtTitle` (Título de la canción).
    - `txtAlbum` (Nombre del álbum).
    - `txtArtist` (Nombre del artista).
- **Botones:**
    - `btnNewProject` (Crear nuevo).
    - `btnOpenProject` (Abrir proyecto existente).

### 4.1.4. Procesos internos
1. El usuario abre la aplicación.
2. El sistema verifica la licencia (comprobación de activación online).
3. El usuario selecciona "Nuevo Proyecto".
4. El sistema carga la interfaz de edición con campos vacíos.
5. El usuario llena los metadatos.

### 4.1.5. Reglas de negocio
- **Licencia:** El software está bloqueado si se instala en más de 3 dispositivos (aunque la licencia permite 2, la transcripción menciona un conflicto con el límite de 3). Si se bloquea, requiere contacto con soporte técnico para reactivación.
- **Costo:** Aproximadamente $39 USD (según el narrador).

### 4.1.6. Entradas y salidas
- **Entradas:** Título, Álbum, Artista.
- **Salidas:** Proyecto vacío listo para cargar media.

### 4.1.7. Casos de uso
- **Actor:** Usuario (Creador de Karaoke).
- **Objetivo:** Iniciar un proyecto.
- **Flujo principal:**
    1. Abrir Míko.
    2. Hacer clic en "Nuevo".
    3. Rellenar títulos.
    4. Continuar a carga de archivos.

---

## 4.2. Módulo de Carga de Recursos (Media Loader)

### 4.2.1. Propósito
Permitir la importación de los archivos de audio y letra necesarios para el karaoke.

### 4.2.2. Funcionalidades

#### 4.2.1.1. Carga de Audio
- **Nombre:** Importar Audio.
- **Descripción:** Arrastrar y soltar un archivo de audio (MP3) en la ventana.
- **Objetivo:** Tener la pista instrumental disponible para sincronizar.
- **Acciones:** Arrastrar archivo `.mp3` al área designada de audio.
- **Resultado:** El audio se carga en la memoria, se muestra su duración y se puede reproducir.

#### 4.2.2.2. Carga de Letra
- **Nombre:** Importar Letra.
- **Descripción:** Arrastrar y soltar un archivo de texto (.txt) o pegar texto en el editor de letras.
- **Objetivo:** Tener la letra sincronizable.
- **Acciones:**
    1. Abrir editor de letras (`Edit Lyrics`).
    2. Pegar texto o arrastrar archivo `.txt`.
    3. Seleccionar idioma (ej. Español).
- **Resultado:** La letra aparece en el editor de texto, lista para ser dividida.

### 4.2.3. Interfaz de usuario
- **Área de Audio:** Zona de arrastre (Drop zone) etiquetada "Audio" o similar.
- **Área de Letra:** Ventana modal o panel lateral "Edit Lyrics".
- **Controles de Audio:**
    - `btnPlay` (Reproducir).
    - `btnPause` (Pausar).
    - Barra de progreso del audio.
- **Editor de Letra:**
    - `txtLyrics` (Área de texto grande).
    - `cmbLanguage` (Selector de idioma).
    - `btnReset` (Resetear texto a una sola línea, mencionado pero desaconsejado si no se quiere).
    - `btnOK` (Confirmar letra).

### 4.2.4. Procesos internos
1. **Carga de Audio:**
    - El usuario arrastra el MP3.
    - El sistema decodifica el archivo.
    - Se inicializa el reproductor de audio interno.
2. **Carga de Letra:**
    - El usuario pega el texto.
    - El sistema lee el texto completo.
    - El usuario confirma el idioma.
    - El sistema prepara el tokenizador (divisor de palabras) basado en el idioma.

### 4.2.5. Reglas de negocio
- **Idioma:** La selección del idioma afecta cómo el sistema divide las palabras (espacios, acentos).
- **Ortografía:** El usuario es responsable de la corrección ortográfica antes de sincronizar ("es muy feo escribir con faltas"). El sistema no valida ortografía automáticamente.

### 4.2.6. Entradas y salidas
- **Entradas:** Archivo MP3, Archivo TXT / Texto pegado.
- **Salidas:** Objeto Audio, Objeto Letra (cadena de texto).

### 4.2.7. Casos de uso
- **Actor:** Usuario.
- **Objetivo:** Preparar recursos.
- **Flujo principal:**
    1. Arrastrar MP3.
    2. Arrastrar TXT al editor de letras.
    3. Seleccionar idioma Español.
    4. Confirmar.

---

## 4.3. Módulo de Sincronización (Sync Engine) - CORE

### 4.3.1. Propósito
El corazón de la aplicación. Permitir al usuario marcar el tiempo exacto en que se pronuncia cada palabra de la canción.

### 4.3.2. Funcionalidades

#### 4.3.2.1. Sincronización Automática (Start Sync)
- **Nombre:** Iniciar Sincronización.
- **Descripción:** Activar el modo donde el audio comienza a reproducirse y el sistema espera pulsaciones de tecla para marcar palabras.
- **Objetivo:** Capturar los tiempos de inicio de cada palabra.
- **Acciones:**
    1. Hacer clic en `btnStartSync`.
    2. El audio comienza.
    3. El usuario presiona `Barra Espaciadora` cada vez que suena una nueva palabra.
- **Resultado:** Se crea una línea temporal con una marca de tiempo para cada palabra de la letra.

#### 4.3.2.2. Sincronización Manual (Fine Tuning)
- **Nombre:** Ajuste de Tiempo (Drag & Drop).
- **Descripción:** Modificar manualmente la posición y duración de las frases/palabras ya sincronizadas.
- **Objetivo:** Corregir errores de timing.
- **Acciones:**
    1. Ver la visualización de sincronización (Display).
    2. Seleccionar una frase o palabra con el mouse.
    3. Arrastrar hacia la izquierda (adelantar) o derecha (atrasar).
    4. Redimensionar la barra de la palabra para ajustar su duración.
- **Resultado:** Ajuste preciso del karaoke.

### 4.3.3. Interfaz de usuario
- **Botón Principal:** `btnStartSync` (Iniciar sincronización).
- **Visualización de Sync (Timeline):**
    - Área gráfica donde aparecen las palabras a medida que se sincronizan.
    - Barras horizontales (rojas/grises) que representan la duración de cada palabra.
    - Línea de tiempo (cursor) que se mueve con el audio.
- **Teclado:** `Barra Espaciadora` (Space) es el input principal.

### 4.3.4. Procesos internos
1. **Modo Start Sync:**
    - El sistema pausa la interfaz de edición.
    - El audio comienza desde el inicio (o desde donde esté).
    - El sistema cuenta las palabras en la letra cargada.
    - Cada vez que se detecta una pulsación de `Space`:
        - Se registra el timestamp actual del audio.
        - Se asigna ese timestamp a la siguiente palabra no marcada.
        - Se visualiza la palabra en la timeline en su posición marcada.
2. **Modo Ajuste:**
    - El usuario selecciona un elemento en la timeline.
    - El sistema detecta el movimiento del mouse (delta X).
    - Se actualiza el `startTime` y `endTime` de la palabra/frase seleccionada.
    - Si se arrastra una frase completa, se desplazan todas las palabras incluidas manteniendo su duración relativa.

### 4.3.5. Reglas de negocio
- **Precisión:** Depende de la destreza del usuario y su práctica.
- **Corrección de Errores:** Se puede limpiar toda la sincronización (`Clear Sync`) y empezar de cero sin perder la letra o el audio.
- **Límites:** No hay límite automático de palabras, pero canciones muy largas toman mucho tiempo.

### 4.3.6. Entradas y salidas
- **Entradas:** Pulsaciones de teclado (Space), acciones de mouse (arrastre).
- **Salidas:** Objeto Karaoke con timestamps para cada palabra (Word, StartTime, EndTime).

### 4.3.7. Casos de uso
- **Actor:** Usuario (Sincronizador).
- **Objetivo:** Marcar el tiempo de cada palabra.
- **Flujo principal:**
    1. Hacer clic en "Start Sync".
    2. Escuchar la canción.
    3. Presionar espacio para cada palabra.
    4. Detener al terminar la canción.
    5. Revisar y ajustar manualmente si hay errores.

---

## 4.4. Módulo de Diseño Visual (Visual Styler)

### 4.4.1. Propósito
Personalizar la apariencia del karaoke: fondo, colores, fuentes y alineación de la letra.

### 4.4.2. Funcionalidades

#### 4.4.2.1. Configuración de Fondo
- **Nombre:** Insertar Fondo.
- **Descripción:** Reemplazar el fondo predeterminado (azul con logo de Míko) con una imagen personalizada.
- **Objetivo:** Personalización visual para eventos o branding.
- **Acciones:**
    1. Ir a la sección de diseño/fondo.
    2. Arrastrar una imagen (JPG, PNG) al área de预览.
- **Resultado:** La imagen se convierte en el fondo del video.

#### 4.4.2.2. Personalización de Texto
- **Nombre:** Ajustes de Karaoke.
- **Descripción:** Modificar colores, tamaño, fuente y espaciado de la letra.
- **Objetivo:** Mejorar legibilidad y estética.
- **Acciones:**
    1. Acceder a `Settings` > `Preferences` > `Karaoke`.
    2. Seleccionar color de texto (ej. Rojo).
    3. Ajustar tamaño de fuente.
    4. Ajustar espaciado entre líneas.
    5. Seleccionar fuente (Tipografía).
    6. Alinear texto (izquierda, centro, derecha).
    7. Definir cuántas líneas se muestran simultáneamente.
- **Resultado:** Aplicación de estilos al preview.

### 4.4.3. Interfaz de usuario
- **Panel de Settings:** Ventana de preferencias.
- **Campos:**
    - `colorPicker` (Selector de color).
    - `fontFamily` (Lista de fuentes).
    - `fontSize` (Slider o input numérico).
    - `lineSpacing` (Slider).
    - `alignment` (Botones de radio o iconos).
    - `linesToDisplay` (Input numérico).
- **Área de Preview:** Muestra cómo quedará el karaoke en tiempo real.

### 4.4.4. Procesos internos
1. El usuario modifica un parámetro en Settings.
2. El sistema actualiza las propiedades del objeto de renderizado de texto.
3. El preview se refresca inmediatamente para mostrar los cambios.

### 4.4.5. Reglas de negocio
- **Fondo Predeterminado:** Si no se carga un fondo, se muestra el fondo azul con el logo de la empresa.
- **Visibilidad:** Solo se muestran las líneas configuradas en `linesToDisplay` (ej. 2 o 3 líneas) para mantener la lectura fácil.

### 4.4.6. Entradas y salidas
- **Entradas:** Imagen de fondo, parámetros de texto (color, fuente, tamaño).
- **Salidas:** Objeto de estilo visual aplicado al proyecto.

### 4.4.7. Casos de uso
- **Actor:** Usuario (Diseñador).
- **Objetivo:** Hacer que el karaoke se vea bien.
- **Flujo principal:**
    1. Abrir Settings.
    2. Configurar colores y fuente.
    3. Cargar imagen de fondo.
    4. Verificar en preview.

---

## 4.5. Módulo de Exportación (Renderer)

### 4.5.1. Propósito
Convertir el proyecto editado (audio + letra sincronizada + visuales) en un archivo de video reproducible.

### 4.5.2. Funcionalidades

#### 4.5.2.1. Guardar Proyecto
- **Nombre:** Guardar Proyecto (.mko o similar).
- **Descripción:** Guardar el estado actual del trabajo en el formato nativo de Míko.
- **Objetivo:** Permitir continuar el trabajo más tarde.
- **Acciones:**
    1. Ir a `File` > `Save`.
    2. Seleccionar ruta y nombre.
- **Resultado:** Archivo de proyecto guardado en disco.

#### 4.5.2.2. Exportar Video
- **Nombre:** Exportar Movie.
- **Descripción:** Renderizar el proyecto en un archivo MP4.
- **Objetivo:** Obtener un video listo para subir a YouTube, TV, etc.
- **Acciones:**
    1. Ir a `File` > `Export Movie`.
    2. Configurar opciones (generalmente 30 fps, resolución estándar).
    3. Seleccionar ruta de destino.
    4. Hacer clic en `Export`.
- **Resultado:** Proceso de renderizado en tiempo real. Archivo MP4 generado.

### 4.5.3. Interfaz de usuario
- **Menú Archivo:** `File` > `Export Movie`.
- **Diálogo de Exportación:**
    - `cmbResolution` (Resolución, predeterminado recomendado).
    - `cmbFPS` (Frames por segundo, predeterminado 30).
    - `txtDestination` (Ruta de guardado).
    - `btnExport`.
- **Barra de Progreso:** Muestra el estado del renderizado ("renderizando en tiempo real").

### 4.5.4. Procesos internos
1. El usuario inicia la exportación.
2. El sistema abre el reproductor interno y reproduce el karaoke desde el inicio hasta el fin.
3. Mientras reproduce, el sistema captura cada frame (imagen) con la letra y el fondo.
4. El sistema codifica los frames y el audio en un contenedor MP4.
5. Al terminar, se muestra un mensaje de "Completado".

### 4.5.5. Reglas de negocio
- **Renderizado en Tiempo Real:** El tiempo de exportación es igual a la duración de la canción (no es acelerado).
- **Formato:** MP4 es el formato estándar de salida.

### 4.5.6. Entradas y salidas
- **Entradas:** Proyecto completo, configuración de exportación.
- **Salida:** Archivo `cancion_karaoke.mp4`.

### 4.5.7. Casos de uso
- **Actor:** Usuario.
- **Objetivo:** Obtener video final.
- **Flujo principal:**
    1. Finalizar edición.
    2. Ir a Exportar Movie.
    3. Esperar al fin de la canción (renderizado).
    4. Recibir archivo MP4.

---

# 5. Flujos de trabajo de la aplicación

## Flujo 1: Creación de Karaoke Estándar

```mermaid
flowchart TD
    A[Inicio] --> B[Crear Nuevo Proyecto]
    B --> C[Ingresar Metadatos Title/Album/Artist]
    C --> D[Cargar Audio MP3]
    D --> E[Cargar Letra TXT]
    E --> F[Seleccionar Idioma y Validar Ortografía]
    F --> G[Hacer clic en Start Sync]
    G --> H[Reproducir Audio]
    H --> I{Usuario presiona Space por cada palabra?}
    I -->|Sí| J[Registrar Timestamp]
    J --> K{Hay más palabras?}
    K -->|Sí| H
    K -->|No| L[Finalizar Sincronización]
    L --> M{¿Hay errores de timing?}
    M -->|Sí| N[Ajuste Manual: Arrastrar palabras/frases]
    M -->|No| O[Ir a Settings de Diseño]
    N --> O
    O --> P[Configurar Fondo, Color, Fuente]
    P --> Q[Verificar Preview]
    Q --> R[File > Export Movie]
    R --> S[Esperar Renderizado en Tiempo Real]
    S --> T[Fin: Archivo MP4 Generado]
