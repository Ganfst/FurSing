using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace FurSing.App.Controls;

/// <summary>El gesto común de los cuadros numéricos: Intro confirma el valor y lo vuelve a mostrar recortado.</summary>
internal static class NumericInput
{
    public static void ConfirmOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box)
            return;

        // El viewmodel recorta lo que está fuera de rango: se vuelve a leer para mostrar el valor que quedó.
        var binding = BindingOperations.GetBindingExpression(box, TextBox.TextProperty);
        binding?.UpdateSource();
        binding?.UpdateTarget();
        box.SelectAll();
        e.Handled = true;
    }
}
