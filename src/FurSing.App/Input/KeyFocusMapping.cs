namespace FurSing.App.Input;

/// <summary>Traduce el control con el foco a su <see cref="KeyFocus"/>. Es una función pura: no toca ningún elemento de WPF.</summary>
public static class KeyFocusMapping
{
    public static KeyFocus Classify(
        bool isWelcomeVisible, bool isNumericBox, bool isTextInput, bool isMenuOrList, bool isRadioButton, bool isToggleButton)
    {
        // Con la bienvenida a la vista, la barra espaciadora debe pulsar sus botones.
        if (isWelcomeVisible)
            return KeyFocus.Toggle;

        if (isNumericBox)
            return KeyFocus.NumericInput;

        if (isTextInput)
            return KeyFocus.TextInput;

        if (isMenuOrList)
            return KeyFocus.MenuOrList;

        // Un RadioButton es un ToggleButton, pero el riel y las páginas se eligen con las flechas, Intro no
        // hace falta y el espacio es del reproductor, como cuando eran pestañas.
        if (isRadioButton)
            return KeyFocus.Other;

        return isToggleButton ? KeyFocus.Toggle : KeyFocus.Other;
    }
}
