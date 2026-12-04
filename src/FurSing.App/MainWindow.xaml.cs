using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using FurSing.App.Controls;
using FurSing.App.Input;
using FurSing.App.ViewModels;

namespace FurSing.App;

public partial class MainWindow : Window
{
    // Banda de la altura visible dentro de la que la frase en curso no obliga a desplazar la letra.
    private const double ScrollBandTop = 0.15;
    private const double ScrollBandBottom = 0.60;

    // Alturas del bloque inferior y anchos de la columna de la letra: cambian al pasar de los tamaños que
    // dan los umbrales. La ventana mínima trae 601 de alto útil y 1164 de ancho.
    private const double TallClientHeight = 700;
    private const double WideClientWidth = 1234;

    private MainViewModel? _observed;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_observed is not null)
        {
            _observed.PropertyChanged -= OnViewModelPropertyChanged;
            _observed.Lyrics.PropertyChanged -= OnLyricsPropertyChanged;
        }

        _observed = e.NewValue as MainViewModel;
        if (_observed is null)
            return;

        _observed.PropertyChanged += OnViewModelPropertyChanged;
        _observed.Lyrics.PropertyChanged += OnLyricsPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Las teclas de marcado se leen en la ventana: el foco tiene que estar en ella y no en un botón.
        if (e.PropertyName == nameof(MainViewModel.IsSyncing) && ViewModel.IsSyncing)
            Keyboard.Focus(this);

        if (e.PropertyName == nameof(MainViewModel.GuideProgress))
            UpdateSignature();

        // Con la guía abierta el foco tiene que quedar dentro de ella, donde Esc, Intro y Espacio la cierran.
        if (e.PropertyName == nameof(MainViewModel.IsGuideVisible) && ViewModel.IsGuideVisible)
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => GuideCloseButton.Focus());
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        BottomBlock.Height = e.NewSize.Height >= TallClientHeight ? 196 : 168;
        LyricsColumn.Width = new GridLength(e.NewSize.Width >= WideClientWidth ? 280 : 260);
        UpdateSignature();
    }

    /// <summary>El tramo rojo de la barra firma mide lo que la guía lleva hecho del ancho de la ventana.</summary>
    private void UpdateSignature()
    {
        var progress = _observed?.GuideProgress ?? 0;
        SignatureFill.Width = Math.Round(RootGrid.ActualWidth * Math.Clamp(progress, 0, 1));
    }

    private void OnLyricsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LyricsViewModel.FocusLineIndex))
            ScrollToFocusLine(ViewModel.Lyrics.FocusLineIndex);
    }

    /// <summary>Si la frase en curso queda fuera de la banda cómoda, la sube a un tercio de la altura visible.</summary>
    private void ScrollToFocusLine(int index)
    {
        if (index < 0 || LyricsItems.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement line)
            return;

        var viewport = LyricsScroll.ViewportHeight;
        if (viewport <= 0)
            return;

        var top = line.TransformToAncestor(LyricsScroll).Transform(new Point(0, 0)).Y;
        if (top >= viewport * ScrollBandTop && top <= viewport * ScrollBandBottom)
            return;

        LyricsScroll.ScrollToVerticalOffset(Math.Max(0, LyricsScroll.VerticalOffset + top - viewport / 3));
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var canDrop = DropRouting.CanAcceptFiles(
            ViewModel.IsSyncing, e.Data.GetDataPresent(DataFormats.FileDrop), ViewModel.IsGuideVisible);
        e.Effects = canDrop ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
            return;

        e.Handled = true;

        // OnDragOver ya negó el cursor, pero el sistema puede entregar el soltado igualmente.
        if (!DropRouting.CanAcceptFiles(ViewModel.IsSyncing, hasFiles: true, ViewModel.IsGuideVisible))
            return;

        // El Explorador queda bloqueado hasta que este manejador termina, así que los archivos se
        // abren después: cargar el audio o mostrar el editor de letra aquí lo dejaría colgado.
        Dispatcher.InvokeAsync(() => OpenFiles(paths));
    }

    private async void OpenFiles(string[] paths)
    {
        Activate();
        await ViewModel.OpenFilesAsync(paths);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Ctrl+1 a 6 y Ctrl+, son de la ventana, no de quien escribe: dentro de un cuadro de texto no actúan.
        if (IsModuleShortcut(e) && Keyboard.FocusedElement is TextBoxBase)
        {
            e.Handled = true;
            return;
        }

        var decision = KeyRouting.Decide(
            ViewModel.IsSyncing, e.Key, e.KeyboardDevice.Modifiers, e.IsRepeat, GetKeyFocus(Keyboard.FocusedElement),
            ViewModel.IsGuideVisible);

        switch (decision.Command)
        {
            case KeyCommand.MarkWord:
                // Lo primero: el retraso entre la pulsación y este punto se descuenta de la marca.
                ViewModel.MarkWord(unchecked(Environment.TickCount - e.Timestamp));
                break;
            case KeyCommand.StopSync:
                ViewModel.StopSync(SyncStopReason.UserStopped);
                break;
            case KeyCommand.UndoMark:
                ViewModel.UndoLastMark();
                break;
            case KeyCommand.TogglePlayback:
                ViewModel.TogglePlaybackFromKeyboard();
                break;
            case KeyCommand.CloseGuide:
                ViewModel.CloseGuideCommand.Execute(null);
                break;
        }

        // Si se consume, la barra espaciadora tampoco pulsa el botón que tenga el foco.
        e.Handled = decision.Handled;
    }

    private static bool IsModuleShortcut(KeyEventArgs e) =>
        e.KeyboardDevice.Modifiers == ModifierKeys.Control && e.Key is (>= Key.D1 and <= Key.D6) or Key.OemComma;

    private KeyFocus GetKeyFocus(IInputElement? focused) => KeyFocusMapping.Classify(
        ViewModel.IsWelcomeVisible,
        isNumericBox: focused is TextBox { Tag: "Numeric" },
        isTextInput: focused is TextBoxBase,
        isMenuOrList: focused is MenuItem or ComboBox,
        isRadioButton: focused is RadioButton,
        isToggleButton: focused is ToggleButton);

    private void OnDeactivated(object? sender, EventArgs e) => ViewModel.StopSync(SyncStopReason.WindowDeactivated);

    private void OnStopSyncClick(object sender, RoutedEventArgs e) => ViewModel.StopSync(SyncStopReason.UserStopped);

    private void OnClearSyncClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button)
            return;

        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void OnNumericBoxKeyDown(object sender, KeyEventArgs e) => NumericInput.ConfirmOnEnter(sender, e);

    private void OnClosing(object? sender, CancelEventArgs e) => e.Cancel = !ViewModel.ConfirmClose();

    private void OnRecentMenuClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not MenuItem { DataContext: RecentProjectItem item })
            return;

        if (ViewModel.OpenRecentCommand.CanExecute(item.Path))
            ViewModel.OpenRecentCommand.Execute(item.Path);
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => Close();

    private void OnTimelineSeekRequested(object? sender, int positionMs) => ViewModel.SeekFromTimeline(positionMs);

    private void OnTimelineEdited(object? sender, EventArgs e) => ViewModel.OnTimelineEdited();

    private void OnTimelineSelectedWordChanged(object? sender, EventArgs e) => ViewModel.SelectWord(Timeline.SelectedWord);

    private void OnZoomInClick(object sender, RoutedEventArgs e) => Timeline.ZoomIn();

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => Timeline.ZoomOut();

    private void OnPositionDragStarted(object sender, DragStartedEventArgs e) => ViewModel.BeginScrub();

    private void OnPositionDragCompleted(object sender, DragCompletedEventArgs e) => ViewModel.EndScrub();
}
