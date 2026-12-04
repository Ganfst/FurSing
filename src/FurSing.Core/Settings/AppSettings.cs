using System.Text.Json.Serialization;
using FurSing.Core.Timing;

namespace FurSing.Core.Settings;

/// <summary>Preferencias del usuario que se guardan entre sesiones.</summary>
public sealed class AppSettings
{
    /// <summary>Compensación de latencia al marcar, en milisegundos. Válido entre 0 y <see cref="TimingRules.MaxLatencyMs"/>.</summary>
    public int LatencyCompensationMs { get; set; }

    /// <summary>Tope del fin de la última palabra de una frase. Válido entre <see cref="TimingRules.MinPhraseEndCapMs"/> y <see cref="TimingRules.MaxPhraseEndCapMs"/>.</summary>
    public int PhraseEndCapMs { get; set; } = TimingRules.DefaultPhraseEndCapMs;

    /// <summary>
    /// Proyectos abiertos o guardados hace poco: rutas completas, el más reciente primero. Sus reglas
    /// están en <see cref="RecentProjectList"/>.
    /// </summary>
    [JsonConverter(typeof(RecentProjectsJsonConverter))]
    public List<string> RecentProjects { get; set; } = [];

    /// <summary>El usuario ya vio la guía de inicio: la bienvenida deja de mostrar los cinco pasos.</summary>
    public bool GuideSeen { get; set; }

    /// <summary>Muestra la barra de pasos y la frase de ayuda del editor; si es <c>false</c>, solo la pista de sincronización de siempre.</summary>
    public bool HintsEnabled { get; set; } = true;

    /// <summary>Tema de la interfaz: <c>system</c>, <c>light</c> o <c>dark</c> (ver <see cref="AppThemes"/>).</summary>
    public string Theme { get; set; } = AppThemes.System;

    /// <summary>Id de la variante del icono de la aplicación (ver <see cref="AppIconIds"/>).</summary>
    public string AppIcon { get; set; } = AppIconIds.Violet;

    /// <summary>Calidad de la vista previa: <c>original</c>, <c>half</c> o <c>quarter</c> (ver <see cref="PreviewQualityIds"/>). No es parte del proyecto.</summary>
    public string PreviewQuality { get; set; } = PreviewQualityIds.Original;

    /// <summary>Cuadros por segundo de la vista previa: 15, 24, 30 o 60.</summary>
    public int PreviewFps { get; set; } = PreviewQualityIds.DefaultFps;

    /// <summary>Nivel de la transcripción automática: <c>fast</c>, <c>medium</c> o <c>faithful</c> (ver <see cref="TranscriptionQualityIds"/>).</summary>
    public string TranscriptionQuality { get; set; } = TranscriptionQualityIds.Medium;

    /// <summary>Fuerza los valores a su rango válido y deja la lista de recientes sin nulos, repetidos ni entradas de más.</summary>
    public void Clamp()
    {
        LatencyCompensationMs = Math.Clamp(LatencyCompensationMs, 0, TimingRules.MaxLatencyMs);
        PhraseEndCapMs = Math.Clamp(PhraseEndCapMs, TimingRules.MinPhraseEndCapMs, TimingRules.MaxPhraseEndCapMs);
        Theme = AppThemes.Normalize(Theme);
        AppIcon = AppIconIds.Normalize(AppIcon);
        PreviewQuality = PreviewQualityIds.Normalize(PreviewQuality);
        PreviewFps = PreviewQualityIds.NormalizeFps(PreviewFps);
        TranscriptionQuality = TranscriptionQualityIds.Normalize(TranscriptionQuality);
        RecentProjects = RecentProjectList.Normalize(RecentProjects);
    }
}
