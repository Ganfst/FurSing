using System.Reflection;
using FurSing.App.Resources;

namespace FurSing.App.Tests;

/// <summary>
/// Fija, letra por letra, los textos del contrato de la guía. Las demás pruebas comparan la frase del modelo
/// con el mismo recurso de donde sale, así que sin esta tabla una redacción podría cambiar sin que nadie lo note.
/// </summary>
public sealed class GuideContractTextsTests
{
    public static TheoryData<string, string> Texts => new()
    {
        // Frases de la guía.
        { "GuideHintNeedAudio", "Elige el audio de tu canción o arrástralo a esta ventana." },
        { "GuideHintLoadingAudio", "Cargando el audio…" },
        { "GuideHintAudioMissing", "No se encuentra el audio de este proyecto. Elige el archivo otra vez." },
        { "GuideHintNeedLyrics", "Escribe o pega la letra, una línea por frase. También puedes arrastrar un archivo .txt." },
        { "GuideHintReadyToSync", "Pulsa «Iniciar sincronización» (F5). Con la canción sonando, pulsa Espacio justo cuando empiece cada palabra." },
        { "GuideHintSyncPartialOne", "Falta 1 palabra por marcar. Pulsa «Reanudar sincronización» (F5) para seguir donde lo dejaste." },
        { "GuideHintSyncPartialMany", "Faltan {0} palabras por marcar. Pulsa «Reanudar sincronización» (F5) para seguir donde lo dejaste." },
        { "GuideHintReview", "Reproduce para revisar. Si una palabra entra antes o después de tiempo, arrástrala en la línea de tiempo. Cuando te guste, exporta el video." },
        { "GuideHintExported", "¡Listo! El video está exportado. Puedes seguir ajustando y volver a exportar." },

        // Menú.
        { "MenuHelp", "A_yuda" },
        { "MenuShowGuide", "_Guía de inicio" },
        { "MenuToggleHints", "Mostrar _sugerencias" },

        // Pasos: nombre, título y descripción.
        { "GuideStepAudio", "Audio" },
        { "GuideStepLyrics", "Letra" },
        { "GuideStepSync", "Sincronizar" },
        { "GuideStepAdjust", "Ajustar" },
        { "GuideStepExport", "Exportar" },
        { "GuideStepAudioTitle", "Elige el audio" },
        { "GuideStepAudioDescription", "Carga la canción en MP3, WAV, M4A, AAC o FLAC." },
        { "GuideStepLyricsTitle", "Pega la letra" },
        { "GuideStepLyricsDescription", "Una línea por frase; una línea en blanco separa las estrofas." },
        { "GuideStepSyncTitle", "Sincroniza con Espacio" },
        { "GuideStepSyncDescription", "Escucha la canción y pulsa Espacio justo cuando empiece cada palabra." },
        { "GuideStepAdjustTitle", "Ajusta en la línea de tiempo" },
        { "GuideStepAdjustDescription", "Arrastra una palabra para que entre antes o después." },
        { "GuideStepExportTitle", "Exporta el video" },
        { "GuideStepExportDescription", "Obtén un MP4 con la letra que se ilumina al ritmo." },

        // Superposición y bienvenida.
        { "GuideOverlayHeader", "Cómo hacer un karaoke" },
        { "GuideClose", "Entendido" },
        { "WelcomeGuideHeader", "Así se hace un karaoke en cinco pasos" },
        { "WelcomeStart", "Empezar con un audio…" },

        // Botones y encabezados.
        { "ChooseAudioChange", "Cambiar audio…" },
        { "EditLyricsWrite", "Escribir letra…" },
        { "ExportVideoButton", "Exportar video…" },
        { "ClearMarks", "Borrar marcas…" },
        { "SongDataHeader", "Datos de la canción (opcional)" },
        { "BackgroundHeader", "Fondo" },

        // Estados vacíos.
        { "TimelineHintShort", "Arrastra las palabras para ajustar cuándo entran." },
        { "TimelineEmptyNotSynced", "Sincroniza la letra para ver aquí cada palabra y ajustarla." },
        { "LyricsEmptyTitle", "Todavía no hay letra." },
        { "LyricsEmptyDrop", "Escríbela o pégala con «Editar letra» en el módulo Letra, o arrastra aquí un archivo .txt." },

        // Ayudas emergentes.
        { "ChooseAudioTip", "Carga la canción en MP3, WAV, M4A, AAC o FLAC. También puedes arrastrarla a la ventana." },
        { "EditLyricsTip", "Escribe o pega la letra: una línea por frase y una línea en blanco entre estrofas." },
        { "StartSyncTip", "Reproduce la canción para marcar cada palabra con la barra espaciadora (F5)." },
        { "StopSyncTip", "Detiene la sincronización; lo marcado se conserva (Esc)." },
        { "ClearMarksTip", "Borra las marcas de toda la letra o desde la posición actual." },
        { "ExportTip", "Crea el video MP4 del karaoke (Ctrl+E)." },
        { "ChooseBackgroundTip", "Usa una imagen como fondo del video." },
        { "ClearBackgroundTip", "Vuelve al fondo predeterminado." },

        // Textos que cambian de redacción.
        { "SyncSettingsHeader", "Ajustes avanzados de sincronización" },
        { "MenuClearSyncFrom", "Borrar las marcas _desde la posición actual" },
        { "MenuClearSync", "_Borrar todas las marcas" },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void The_text_is_exactly_the_one_of_the_contract(string key, string expected)
    {
        var property = typeof(Strings).GetProperty(key, BindingFlags.Public | BindingFlags.Static);

        Assert.True(property is not null, $"Falta la propiedad Strings.{key}.");
        Assert.Equal(expected, (string)property.GetValue(null)!);
    }
}
