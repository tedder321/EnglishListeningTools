using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ListenUp.ViewModels;

namespace ListenUp;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        DataContext = new MainViewModel();
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosedHandler;
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || Keyboard.Modifiers != ModifierKeys.None)
            return;

        if (IsSpaceReservedForFocusedControl(Keyboard.FocusedElement as DependencyObject))
            return;

        if (DataContext is MainViewModel { IsMediaLoaded: true } vm)
        {
            vm.TogglePlayPauseCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static bool IsSpaceReservedForFocusedControl(DependencyObject? focused)
    {
        for (var d = focused; d != null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is TextBoxBase or RichTextBox)
                return true;
            if (d is ComboBox)
                return true;
            if (d is ListBoxItem or ListBox)
                return true;
            if (d is MenuItem or Menu)
                return true;
            if (d is ToggleButton or Button)
                return true;
        }

        return false;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        VideoView.MediaPlayer = vm.MediaPlayer;
        vm.PropertyChanged += ViewModelOnPropertyChanged;
        ApplyRightPaneWidth(vm.IsRightPaneVisible);
        ProgressSlider.Maximum = vm.DurationMs > 0 ? vm.DurationMs : 1;
        ProgressSlider.Value = vm.PositionMs;

        VideoSubtitleOcclusionPopup.CustomPopupPlacementCallback = SubtitleOcclusionPlacement;
        VideoSurfaceBorder.SizeChanged += (_, _) => UpdateSubtitleOcclusionLayout();
        UpdateSubtitleOcclusionLayout();
    }

    private double GetSubtitleMaskHeightFraction()
    {
        if (DataContext is MainViewModel vm)
            return Math.Clamp(vm.SubtitleMaskHeightPercent / 100.0, 0.08, 0.55);
        return 0.26;
    }

    private CustomPopupPlacement[] SubtitleOcclusionPlacement(Size popupSize, Size targetSize, Point offset)
    {
        var frac = GetSubtitleMaskHeightFraction();
        var barH = Math.Clamp(targetSize.Height * frac, 32, 520);
        var y = Math.Max(0, targetSize.Height - barH);
        return [new CustomPopupPlacement(new Point(0, y), PopupPrimaryAxis.Horizontal)];
    }

    private void UpdateSubtitleOcclusionLayout()
    {
        if (!IsLoaded || SubtitleOcclusionBar == null)
            return;

        var w = VideoSurfaceBorder.ActualWidth;
        var h = VideoSurfaceBorder.ActualHeight;
        if (w <= 0 || h <= 0)
            return;

        var frac = GetSubtitleMaskHeightFraction();
        var barH = Math.Clamp(h * frac, 32, 520);
        SubtitleOcclusionBar.Width = w;
        SubtitleOcclusionBar.Height = barH;
        VideoSubtitleOcclusionPopup.UpdateLayout();
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
            return;

        if (e.PropertyName == nameof(MainViewModel.PositionMs) && !vm.IsProgressDragging)
            ProgressSlider.Value = vm.PositionMs;

        if (e.PropertyName == nameof(MainViewModel.DurationMs))
            ProgressSlider.Maximum = vm.DurationMs > 0 ? vm.DurationMs : 1;

        if (e.PropertyName == nameof(MainViewModel.IsRightPaneVisible))
            ApplyRightPaneWidth(vm.IsRightPaneVisible);

        if (e.PropertyName is nameof(MainViewModel.IsVideoSubtitleMaskOn)
            or nameof(MainViewModel.SubtitleMaskHeightPercent))
            Dispatcher.BeginInvoke(UpdateSubtitleOcclusionLayout, DispatcherPriority.Loaded);
    }

    private void ProgressSlider_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.BeginProgressDrag();
    }

    private void ProgressSlider_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel vm && sender is Slider s)
            vm.EndProgressDrag((long)Math.Round(s.Value));
    }

    private void ProgressSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (DataContext is not MainViewModel vm || !vm.IsProgressDragging)
            return;
        if (sender is Slider s)
            vm.UpdatePlaybackTimePreview((long)Math.Round(s.Value));
    }

    private void OnClosedHandler(object? sender, EventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.PropertyChanged -= ViewModelOnPropertyChanged;
            VideoView.MediaPlayer = null;
            vm.Dispose();
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
            return;

        var path = paths[0];
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return;

        if (DataContext is MainViewModel vm)
            vm.LoadMediaFromPath(path);
    }

    private void ApplyRightPaneWidth(bool open)
    {
        if (open)
        {
            RightColumn.Width = new GridLength(300);
            SplitterColumn.Width = new GridLength(6);
        }
        else
        {
            RightColumn.Width = new GridLength(0);
            SplitterColumn.Width = new GridLength(0);
        }
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

}
