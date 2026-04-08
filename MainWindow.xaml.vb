Imports System.Globalization
Imports System.IO
Imports System.Windows.Controls
Imports System.Windows.Threading
Imports Microsoft.Win32

Class MainWindow
    Private ReadOnly _positionTimer As DispatcherTimer
    Private _duration As TimeSpan = TimeSpan.Zero
    Private _isMediaLoaded As Boolean
    Private _isDraggingSlider As Boolean
    Private _isSeekingProgrammatically As Boolean
    Private _currentMediaPath As String = String.Empty

    Public Sub New()
        InitializeComponent()

        _positionTimer = New DispatcherTimer With {
            .Interval = TimeSpan.FromMilliseconds(250)
        }
        AddHandler _positionTimer.Tick, AddressOf PositionTimer_Tick
    End Sub

    Private Sub OpenFileButton_Click(sender As Object, e As RoutedEventArgs)
        Dim dialog = New OpenFileDialog With {
            .Title = "Open Audio or Video",
            .Filter = "Media Files|*.mp3;*.wav;*.mp4|Audio Files|*.mp3;*.wav|Video Files|*.mp4|All Files|*.*"
        }

        Dim result = dialog.ShowDialog(Me)
        If result <> True Then
            Return
        End If

        Try
            If Not File.Exists(dialog.FileName) Then
                Throw New FileNotFoundException("The selected file was not found.", dialog.FileName)
            End If

            _currentMediaPath = dialog.FileName
            _isMediaLoaded = False
            _duration = TimeSpan.Zero
            ProgressSlider.Value = 0
            ProgressSlider.Maximum = 1
            CurrentPositionText.Text = FormatTime(TimeSpan.Zero)
            DurationText.Text = FormatTime(TimeSpan.Zero)
            OverlayHintText.Visibility = Visibility.Collapsed

            PlayerElement.Stop()
            PlayerElement.Source = New Uri(_currentMediaPath, UriKind.Absolute)
            PlayerElement.Position = TimeSpan.Zero

            CurrentFileText.Text = Path.GetFileName(_currentMediaPath)
            StatusText.Text = "Media loaded. Click Play to start."
        Catch ex As Exception
            SetUiEnabled(False)
            OverlayHintText.Visibility = Visibility.Visible
            StatusText.Text = $"Failed to load media: {ex.Message}"
            MessageBox.Show(Me, $"Cannot open file.{Environment.NewLine}{ex.Message}", "Open Media Failed", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Sub PlayerElement_MediaOpened(sender As Object, e As RoutedEventArgs)
        _isMediaLoaded = True
        _duration = If(PlayerElement.NaturalDuration.HasTimeSpan, PlayerElement.NaturalDuration.TimeSpan, TimeSpan.Zero)

        If _duration.TotalMilliseconds <= 0 Then
            _duration = TimeSpan.FromSeconds(1)
        End If

        ProgressSlider.Maximum = _duration.TotalSeconds
        DurationText.Text = FormatTime(_duration)
        CurrentPositionText.Text = FormatTime(TimeSpan.Zero)
        StatusText.Text = $"Ready: {Path.GetFileName(_currentMediaPath)}"
        SetUiEnabled(True)
    End Sub

    Private Sub PlayerElement_MediaEnded(sender As Object, e As RoutedEventArgs)
        _positionTimer.Stop()
        If _isMediaLoaded Then
            ' Ensure the media is in a true stopped state.
            ' Some files can loop if position is reset while still playing.
            PlayerElement.Stop()
            PlayerElement.Position = TimeSpan.Zero
            _isSeekingProgrammatically = True
            ProgressSlider.Value = 0
            _isSeekingProgrammatically = False
            CurrentPositionText.Text = FormatTime(TimeSpan.Zero)
            StatusText.Text = "Playback ended. Press Play to replay."
        End If
    End Sub

    Private Sub PlayerElement_MediaFailed(sender As Object, e As ExceptionRoutedEventArgs)
        _positionTimer.Stop()
        _isMediaLoaded = False
        SetUiEnabled(False)
        OverlayHintText.Visibility = Visibility.Visible
        StatusText.Text = $"Playback failed: {e.ErrorException.Message}"
        MessageBox.Show(Me, $"Media playback failed.{Environment.NewLine}{e.ErrorException.Message}", "Playback Error", MessageBoxButton.OK, MessageBoxImage.Error)
    End Sub

    Private Sub PlayButton_Click(sender As Object, e As RoutedEventArgs)
        If Not _isMediaLoaded Then
            Return
        End If

        PlayerElement.Play()
        _positionTimer.Start()
        StatusText.Text = "Playing."
    End Sub

    Private Sub PauseButton_Click(sender As Object, e As RoutedEventArgs)
        If Not _isMediaLoaded Then
            Return
        End If

        PlayerElement.Pause()
        _positionTimer.Stop()
        StatusText.Text = "Paused."
    End Sub

    Private Sub StopButton_Click(sender As Object, e As RoutedEventArgs)
        If Not _isMediaLoaded Then
            Return
        End If

        PlayerElement.Stop()
        _positionTimer.Stop()
        PlayerElement.Position = TimeSpan.Zero
        _isSeekingProgrammatically = True
        ProgressSlider.Value = 0
        _isSeekingProgrammatically = False
        CurrentPositionText.Text = FormatTime(TimeSpan.Zero)
        StatusText.Text = "Stopped."
    End Sub

    Private Sub BackwardButton_Click(sender As Object, e As RoutedEventArgs)
        SeekBySeconds(-5)
    End Sub

    Private Sub ForwardButton_Click(sender As Object, e As RoutedEventArgs)
        SeekBySeconds(5)
    End Sub

    Private Sub SeekBySeconds(delta As Integer)
        If Not _isMediaLoaded Then
            Return
        End If

        Dim target = PlayerElement.Position.Add(TimeSpan.FromSeconds(delta))
        SeekTo(target)
    End Sub

    Private Sub SeekTo(target As TimeSpan)
        Dim bounded = target
        If bounded < TimeSpan.Zero Then
            bounded = TimeSpan.Zero
        End If
        If bounded > _duration Then
            bounded = _duration
        End If

        PlayerElement.Position = bounded
        _isSeekingProgrammatically = True
        ProgressSlider.Value = bounded.TotalSeconds
        _isSeekingProgrammatically = False
        CurrentPositionText.Text = FormatTime(bounded)
    End Sub

    Private Sub ProgressSlider_PreviewMouseLeftButtonDown(sender As Object, e As MouseButtonEventArgs)
        _isDraggingSlider = True
    End Sub

    Private Sub ProgressSlider_PreviewMouseLeftButtonUp(sender As Object, e As MouseButtonEventArgs)
        If Not _isMediaLoaded Then
            _isDraggingSlider = False
            Return
        End If

        SeekTo(TimeSpan.FromSeconds(ProgressSlider.Value))
        _isDraggingSlider = False
    End Sub

    Private Sub ProgressSlider_ValueChanged(sender As Object, e As RoutedPropertyChangedEventArgs(Of Double))
        If Not _isMediaLoaded OrElse _isSeekingProgrammatically Then
            Return
        End If

        If _isDraggingSlider Then
            CurrentPositionText.Text = FormatTime(TimeSpan.FromSeconds(ProgressSlider.Value))
        End If
    End Sub

    Private Sub RateComboBox_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)
        If Not _isMediaLoaded Then
            Return
        End If

        Dim selectedItem = TryCast(RateComboBox.SelectedItem, ComboBoxItem)
        If selectedItem Is Nothing Then
            Return
        End If

        Dim text = selectedItem.Content?.ToString()
        If String.IsNullOrWhiteSpace(text) Then
            Return
        End If

        Dim normalized = text.Replace("x", "", StringComparison.OrdinalIgnoreCase).Trim()
        Dim rate As Double
        If Double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, rate) Then
            PlayerElement.SpeedRatio = rate
            StatusText.Text = $"Rate changed to {rate:0.00}x."
        End If
    End Sub

    Private Sub PositionTimer_Tick(sender As Object, e As EventArgs)
        If Not _isMediaLoaded OrElse _isDraggingSlider Then
            Return
        End If

        Dim current = PlayerElement.Position
        If current < TimeSpan.Zero Then
            current = TimeSpan.Zero
        End If
        If current > _duration Then
            current = _duration
        End If

        _isSeekingProgrammatically = True
        ProgressSlider.Value = current.TotalSeconds
        _isSeekingProgrammatically = False
        CurrentPositionText.Text = FormatTime(current)
    End Sub

    Private Sub SetUiEnabled(isEnabled As Boolean)
        PlayButton.IsEnabled = isEnabled
        PauseButton.IsEnabled = isEnabled
        StopButton.IsEnabled = isEnabled
        BackwardButton.IsEnabled = isEnabled
        ForwardButton.IsEnabled = isEnabled
        ProgressSlider.IsEnabled = isEnabled
        RateComboBox.IsEnabled = isEnabled
    End Sub

    Private Shared Function FormatTime(value As TimeSpan) As String
        Return $"{CInt(Math.Floor(value.TotalHours)):00}:{value.Minutes:00}:{value.Seconds:00}"
    End Function
End Class
