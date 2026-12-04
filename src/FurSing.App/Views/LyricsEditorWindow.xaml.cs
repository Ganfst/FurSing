using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using FurSing.App.Resources;
using FurSing.App.ViewModels;

namespace FurSing.App.Views;

public partial class LyricsEditorWindow : Window
{
    private readonly DispatcherTimer _detectTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public LyricsEditorWindow()
    {
        InitializeComponent();

        // El detector corre cuando el usuario deja de escribir, no en cada tecla.
        _detectTimer.Tick += (_, _) =>
        {
            _detectTimer.Stop();
            ViewModel.DetectLanguage();
        };
        LyricsBox.TextChanged += (_, _) =>
        {
            _detectTimer.Stop();
            _detectTimer.Start();
        };
        Closed += (_, _) => _detectTimer.Stop();
    }

    private LyricsEditorViewModel ViewModel => (LyricsEditorViewModel)DataContext;

    // Se usan los eventos Preview porque el cuadro de texto gestiona el arrastre por su cuenta
    // y rechaza los archivos antes de que el evento llegue a la ventana.
    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            return;

        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnPreviewDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } paths)
            return;

        e.Handled = true;

        // Igual que en la ventana principal: se sale del manejador antes de mostrar nada modal.
        Dispatcher.InvokeAsync(() => LoadFile(paths[0]));
    }

    private void LoadFile(string path)
    {
        Activate();

        if (ViewModel.LoadFile(path) is { } error)
            MessageBox.Show(this, error, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // El nombre del idioma va dentro del texto de la ayuda y un enlace no puede dar formato a un recurso.
    private void OnRemoveButtonLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: LanguageOption option } button)
            return;

        var text = string.Format(Strings.RemoveLanguageTooltip, option.Name);
        button.ToolTip = text;
        AutomationProperties.SetName(button, text);
    }

    private void OnAddLanguageSelected(object sender, SelectionChangedEventArgs e)
    {
        if (AddLanguageBox.SelectedItem is null)
            return;

        // Con la lista cerrada, las flechas del teclado cambian la selección sin que nadie la haya elegido.
        if (!AddLanguageBox.IsDropDownOpen)
            AddLanguageBox.SelectedItem = null;
    }

    private void OnAddLanguageClosed(object? sender, EventArgs e)
    {
        if (AddLanguageBox.SelectedItem is not LanguageOption option)
            return;

        // La lista actúa como un menú: se añade y el cuadro vuelve a mostrar el texto de invitación.
        ViewModel.AddLanguageCommand.Execute(option.Code);
        AddLanguageBox.SelectedItem = null;
    }

    private void OnAccept(object sender, RoutedEventArgs e)
    {
        ViewModel.Commit();
        DialogResult = true;
    }
}
