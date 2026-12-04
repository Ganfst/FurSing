namespace FurSing.App.Input;

/// <summary>Tipo de control que tiene el foco del teclado, a efectos de decidir qué hace una tecla.</summary>
public enum KeyFocus
{
    /// <summary>Cualquier otro elemento (botón, barra de posición, la propia ventana...).</summary>
    Other,

    /// <summary>Un cuadro de texto: el espacio es texto.</summary>
    TextInput,

    /// <summary>Un cuadro numérico de ajustes: nunca admite un espacio.</summary>
    NumericInput,

    /// <summary>Un menú o una lista desplegable: el espacio es suyo.</summary>
    MenuOrList,

    /// <summary>
    /// Un control que solo se acciona con el espacio (la cabecera de un panel desplegable, una
    /// casilla): a diferencia de un botón, no responde a Intro.
    /// </summary>
    Toggle,
}
