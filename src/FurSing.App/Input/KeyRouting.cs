using System.Windows.Input;

namespace FurSing.App.Input;

/// <summary>Decide qué hace una tecla en la ventana principal. Es una función pura: no toca ningún elemento de WPF.</summary>
public static class KeyRouting
{
    /// <param name="isGuideOverlayVisible">La guía superpuesta está a la vista: nada de la ventana de detrás debe reaccionar.</param>
    public static KeyDecision Decide(
        bool isSyncing, Key key, ModifierKeys modifiers, bool isRepeat, KeyFocus focus, bool isGuideOverlayVisible = false)
    {
        // Con la guía a la vista solo se cierra con Esc y se recorre con Tab, Espacio e Intro; el resto se
        // traga para que ningún atajo actúe sobre la ventana de detrás.
        if (isGuideOverlayVisible)
        {
            if (key == Key.Escape && modifiers == ModifierKeys.None)
                return new KeyDecision(KeyCommand.CloseGuide, true);

            return key is Key.Tab or Key.Space or Key.Enter
                ? new KeyDecision(KeyCommand.None, false)
                : new KeyDecision(KeyCommand.None, true);
        }

        // Los atajos con Ctrl, Alt o Windows son de los InputBindings y del sistema.
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0)
            return new KeyDecision(KeyCommand.None, false);

        // Sincronizando, las teclas de marcado mandan sobre cualquier control con el foco. Mayús se admite.
        if (isSyncing)
        {
            return key switch
            {
                Key.Space => new KeyDecision(isRepeat ? KeyCommand.None : KeyCommand.MarkWord, true),
                Key.Escape => new KeyDecision(KeyCommand.StopSync, true),
                Key.Back => new KeyDecision(isRepeat ? KeyCommand.None : KeyCommand.UndoMark, true),
                _ => new KeyDecision(KeyCommand.None, false),
            };
        }

        if (key != Key.Space)
            return new KeyDecision(KeyCommand.None, false);

        // Escribiendo, con un menú abierto o sobre un control que solo se acciona con el espacio,
        // el espacio no es del reproductor.
        if (focus is KeyFocus.TextInput or KeyFocus.MenuOrList or KeyFocus.Toggle)
            return new KeyDecision(KeyCommand.None, false);

        // Se consume también el espacio de los cuadros numéricos (no admiten espacios) y el de los
        // botones, que se siguen pudiendo accionar con Intro.
        return new KeyDecision(isRepeat ? KeyCommand.None : KeyCommand.TogglePlayback, true);
    }
}
