namespace FurSing.App.Input;

/// <summary>Resultado de <see cref="KeyRouting.Decide"/>: qué hacer y si la tecla se da por consumida.</summary>
/// <param name="Command">Acción que hay que ejecutar.</param>
/// <param name="Handled">La tecla no debe llegar al control que tiene el foco.</param>
public readonly record struct KeyDecision(KeyCommand Command, bool Handled);
