using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ConsoleOS.App.Services;
using ConsoleOS.Core.Models;

namespace ConsoleOS.App.Views;

public partial class MediaView : System.Windows.Controls.UserControl
{
    public sealed class MediaItemVm
    {
        public MediaItemInfo Item { get; init; } = null!;
        public string Title => Item.Title;
        public string Subtitle => $"{Item.Kind} • {Item.Album}";
        public string? ThumbnailPath => Item.ThumbnailPath;
    }

    private ConsoleRuntime? _runtime;
    private List<MediaItemInfo> _allMedia = new();
    private List<MediaItemVm> _filtered = new();
    private MediaKind? _kindFilter;
    private bool _isPlaying;

    public MediaView()
    {
        InitializeComponent();
    }

    public async void Bind(ConsoleRuntime runtime)
    {
        _runtime = runtime;
        SupportedFormatsText.Text = runtime.L.T("Media.SupportedFormats");
        EmptyMediaText.Text = runtime.L.T("Media.Empty");
        await RefreshMediaAsync();
    }

    public async Task RefreshMediaAsync()
    {
        if (_runtime is null) return;
        _allMedia = (await _runtime.MediaLibrary.ScanFoldersAsync(_runtime.Settings.MediaFolders)).ToList();
        ApplyFilter();
    }

    public void TogglePlayPause() => OnPlayPauseClick(this, new RoutedEventArgs());

    public bool HandleControllerAction(ControllerAction action)
    {
        switch (action)
        {
            case ControllerAction.Up when MediaListBox.Items.Count > 0:
                MediaListBox.SelectedIndex = Math.Max(0, MediaListBox.SelectedIndex - 1);
                MediaListBox.ScrollIntoView(MediaListBox.SelectedItem);
                return true;
            case ControllerAction.Down when MediaListBox.Items.Count > 0:
                MediaListBox.SelectedIndex = Math.Min(MediaListBox.Items.Count - 1, MediaListBox.SelectedIndex + 1);
                MediaListBox.ScrollIntoView(MediaListBox.SelectedItem);
                return true;
            case ControllerAction.Confirm:
                OnPlayPauseClick(this, new RoutedEventArgs());
                return true;
        }
        return false;
    }

    private void ApplyFilter()
    {
        var query = _kindFilter.HasValue ? _allMedia.Where(m => m.Kind == _kindFilter.Value) : _allMedia;
        _filtered = query.Select(m => new MediaItemVm { Item = m }).ToList();
        MediaListBox.ItemsSource = _filtered;
        EmptyMediaText.Visibility = _filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnMediaSelected(object sender, SelectionChangedEventArgs e)
    {
        if (MediaListBox.SelectedItem is not MediaItemVm vm || _runtime is null) return;
        var item = vm.Item;
        StagePlaceholder.Visibility = Visibility.Collapsed;
        PhotoStage.Visibility = Visibility.Collapsed;
        PlayerStage.Visibility = Visibility.Collapsed;
        AudioCoverStage.Visibility = Visibility.Collapsed;
        PlayerStage.Stop();

        _runtime.CurrentPlayingMedia = item;

        if (item.Kind == MediaKind.Photo)
        {
            try
            {
                PhotoStage.Source = new BitmapImage(new Uri(item.FilePath));
                PhotoStage.Visibility = Visibility.Visible;
                TransportStatusText.Text = item.Title;
                _isPlaying = false;
                _runtime.IsMediaPlaying = false;
            }
            catch { }
        }
        else if (item.Kind == MediaKind.Video)
        {
            PlayerStage.Source = new Uri(item.FilePath);
            PlayerStage.Volume = VolumeSlider.Value;
            PlayerStage.Visibility = Visibility.Visible;
            PlayerStage.Play();
            _isPlaying = true;
            _runtime.IsMediaPlaying = true;
            TransportStatusText.Text = $"▶ {item.Title}";
        }
        else
        {
            PlayerStage.Source = new Uri(item.FilePath);
            PlayerStage.Volume = VolumeSlider.Value;
            PlayerStage.Play();
            _isPlaying = true;
            _runtime.IsMediaPlaying = true;

            AudioCoverStage.Visibility = Visibility.Visible;
            NowPlayingTitle.Text = item.Title;
            NowPlayingAlbum.Text = item.Album ?? string.Empty;
            AudioArtImage.Source = !string.IsNullOrWhiteSpace(item.ThumbnailPath) && File.Exists(item.ThumbnailPath)
                ? new BitmapImage(new Uri(item.ThumbnailPath))
                : null;
            TransportStatusText.Text = $"♫ {item.Title}";
        }
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string tag }) return;
        _kindFilter = tag switch
        {
            "Photo" => MediaKind.Photo,
            "Video" => MediaKind.Video,
            "Audio" => MediaKind.Audio,
            _ => null
        };
        ApplyFilter();
    }

    private async void OnAddFolderClick(object sender, RoutedEventArgs e)
    {
        if (_runtime is null) return;
        using var dlg = new System.Windows.Forms.FolderBrowserDialog();
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
            !_runtime.Settings.MediaFolders.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
        {
            _runtime.Settings.MediaFolders.Add(dlg.SelectedPath);
            _runtime.SaveSettings();
            await RefreshMediaAsync();
        }
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RefreshMediaAsync();

    private void OnPlayPauseClick(object sender, RoutedEventArgs e)
    {
        if (PlayerStage.Source is null) return;
        if (_isPlaying)
        {
            PlayerStage.Pause();
            _isPlaying = false;
            if (_runtime is not null) _runtime.IsMediaPlaying = false;
            TransportStatusText.Text = "Duraklatıldı / Paused";
        }
        else
        {
            PlayerStage.Play();
            _isPlaying = true;
            if (_runtime is not null) _runtime.IsMediaPlaying = true;
            TransportStatusText.Text = $"▶ {_runtime?.CurrentPlayingMedia?.Title}";
        }
    }

    private void OnStopClick(object sender, RoutedEventArgs e)
    {
        PlayerStage.Stop();
        _isPlaying = false;
        if (_runtime is not null) _runtime.IsMediaPlaying = false;
        TransportStatusText.Text = "Durduruldu / Stopped";
    }

    private void OnPrevClick(object sender, RoutedEventArgs e)
    {
        if (MediaListBox.Items.Count == 0) return;
        MediaListBox.SelectedIndex = Math.Max(0, MediaListBox.SelectedIndex - 1);
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        if (MediaListBox.Items.Count == 0) return;
        MediaListBox.SelectedIndex = Math.Min(MediaListBox.Items.Count - 1, MediaListBox.SelectedIndex + 1);
    }

    private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PlayerStage is not null)
            PlayerStage.Volume = e.NewValue;
    }
}
