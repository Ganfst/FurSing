namespace FurSing.App.Input;

/// <summary>Decide si la ventana principal acepta archivos soltados encima. Es una función pura: no toca ningún elemento de WPF.</summary>
public static class DropRouting
{
    /// <param name="isGuideOverlayVisible">La guía superpuesta está a la vista: el proyecto de detrás no debe cambiar.</param>
    public static bool CanAcceptFiles(bool isSyncing, bool hasFiles, bool isGuideOverlayVisible) =>
        hasFiles && !isSyncing && !isGuideOverlayVisible;
}
