using GamerRadio.Model;
using System.ComponentModel;
using System.Diagnostics;
using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace GamerRadio.Services;

/// <summary>
/// Connects the player to Windows' System Media Transport Controls: keyboard media keys,
/// headset buttons, the volume flyout and the lock screen all show and control the radio.
/// </summary>
public sealed class MediaControlsService : IDisposable
{
    private readonly PlayerService _player;
    private readonly ImageService _images;
    private readonly MediaPlayer? _mediaPlayer;
    private readonly SystemMediaTransportControls? _controls;

    public MediaControlsService(PlayerService player, ImageService images)
    {
        _player = player;
        _images = images;

        try
        {
            // A MediaPlayer with its command manager off gives us the SMTC without it playing anything.
            _mediaPlayer = new MediaPlayer();
            _mediaPlayer.CommandManager.IsEnabled = false;
            _controls = _mediaPlayer.SystemMediaTransportControls;
            _controls.IsEnabled = true;
            _controls.IsPlayEnabled = true;
            _controls.IsPauseEnabled = true;
            _controls.IsNextEnabled = true;
            _controls.IsPreviousEnabled = true;
            _controls.ButtonPressed += OnButtonPressed;
        }
        catch (Exception ex)
        {
            // Older Windows builds or restricted environments: the app works without it.
            Debug.WriteLine($"Media controls unavailable: {ex.Message}");
            return;
        }

        _player.PropertyChanged += OnPlayerPropertyChanged;
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerService.CurrentSong))
            _ = UpdateDisplayAsync(_player.CurrentSong);
        else if (e.PropertyName == nameof(PlayerService.IsPlaying))
            UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (_controls is null) return;
        _controls.PlaybackStatus = !_player.HasSong
            ? MediaPlaybackStatus.Stopped
            : _player.IsPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
    }

    private async Task UpdateDisplayAsync(SongImage song)
    {
        if (_controls is null || song.IsEmpty) return;

        try
        {
            SystemMediaTransportControlsDisplayUpdater updater = _controls.DisplayUpdater;
            updater.Type = MediaPlaybackType.Music;
            updater.MusicProperties.Title = song.Song.Title;
            updater.MusicProperties.Artist = song.Song.Game;
            updater.MusicProperties.AlbumTitle = song.Song.Game;
            updater.Thumbnail = await CreateThumbnailAsync(song.Song.Game);
            updater.Update();
            UpdateStatus();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Updating media controls failed: {ex.Message}");
        }
    }

    private async Task<RandomAccessStreamReference> CreateThumbnailAsync(string game)
    {
        byte[] bytes = _images.GetImageBytes(game);
        var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }
        stream.Seek(0);
        return RandomAccessStreamReference.CreateFromStream(stream);
    }

    private void OnButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        // Raised on a background thread.
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            switch (args.Button)
            {
                case SystemMediaTransportControlsButton.Play when !_player.IsPlaying:
                case SystemMediaTransportControlsButton.Pause when _player.IsPlaying:
                    _player.TogglePlayPause();
                    break;
                case SystemMediaTransportControlsButton.Next:
                    _player.Next();
                    break;
                case SystemMediaTransportControlsButton.Previous:
                    _player.Previous();
                    break;
            }
        });
    }

    public void Dispose()
    {
        if (_controls is not null)
            _controls.ButtonPressed -= OnButtonPressed;
        _mediaPlayer?.Dispose();
    }
}
