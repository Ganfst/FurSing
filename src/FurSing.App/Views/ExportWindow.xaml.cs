using System.ComponentModel;
using System.Windows;
using FurSing.App.ViewModels;

namespace FurSing.App.Views;

public partial class ExportWindow : Window
{
    public ExportWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>Mientras se exporta, cerrar pregunta si cancelar y no cierra todavía.</summary>
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (DataContext is ExportViewModel viewModel && !viewModel.ConfirmClose())
            e.Cancel = true;
    }
}
