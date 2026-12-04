using FurSing.App.Resources;

namespace FurSing.App.Tests;

/// <summary>Los textos que fija el contrato de la guía y los que cambian de redacción.</summary>
public sealed class GuideTextsTests
{
    [Fact]
    public void The_sentences_of_the_guide_are_the_agreed_ones()
    {
        Assert.Equal("Elige el audio de tu canción o arrástralo a esta ventana.", Strings.GuideHintNeedAudio);
        Assert.Equal("Cargando el audio…", Strings.GuideHintLoadingAudio);
        Assert.Equal("Falta 1 palabra por marcar. Pulsa «Reanudar sincronización» (F5) para seguir donde lo dejaste.", Strings.GuideHintSyncPartialOne);
        Assert.Equal("Faltan {0} palabras por marcar. Pulsa «Reanudar sincronización» (F5) para seguir donde lo dejaste.", Strings.GuideHintSyncPartialMany);
        Assert.Equal("¡Listo! El video está exportado. Puedes seguir ajustando y volver a exportar.", Strings.GuideHintExported);
    }

    [Fact]
    public void The_clear_texts_talk_about_marks_and_keep_an_access_key()
    {
        Assert.Equal("Ajustes avanzados de sincronización", Strings.SyncSettingsHeader);
        Assert.Equal("Borrar las marcas _desde la posición actual", Strings.MenuClearSyncFrom);
        Assert.Equal("_Borrar todas las marcas", Strings.MenuClearSync);
        Assert.Equal("Borrar marcas…", Strings.ClearMarks);
        Assert.Contains("{0}", Strings.SyncHintNoRoom);
        Assert.Contains("Borra las marcas desde ese punto", Strings.SyncHintNoRoom);
        Assert.DoesNotContain("limpia", Strings.SyncHintNoRoom, StringComparison.OrdinalIgnoreCase);
    }
}
