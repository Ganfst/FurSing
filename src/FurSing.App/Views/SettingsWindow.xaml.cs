using System.Windows;
using System.Windows.Input;
using FurSing.App.Controls;
using FurSing.App.ViewModels;

namespace FurSing.App.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnNumericBoxKeyDown(object sender, KeyEventArgs e) => NumericInput.ConfirmOnEnter(sender, e);

    /// <summary>La guía se muestra sobre la ventana principal: esta se cierra para dejarla a la vista.</summary>
    private void OnShowGuideClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel viewModel && viewModel.ShowGuideCommand.CanExecute(null))
            viewModel.ShowGuideCommand.Execute(null);

        Close();
    }
}
