using DiscordRPC;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace GamerRadio.Services;

/// <summary>
/// Shows "Listening to Game – Title" on the user's Discord profile while the setting is on.
/// </summary>
public sealed class DiscordPresenceService : IDisposable
{
    /// <summary>
    /// The Discord application ID (Discord Developer Portal → Applications → New Application).
    /// Empty disables the feature and hides its setting. Upload an art asset named "radio" to the
    /// application for the large image.
    /// </summary>
    public const string ClientId = "";

    private const int MaxFieldBytes = 128;

    private readonly PlayerService _player;
    private readonly SettingsService _settings;
    private DiscordRpcClient? _client;

    public DiscordPresenceService(PlayerService player, SettingsService settings)
    {
        _player = player;
        _settings = settings;
        _player.PropertyChanged += OnPlayerPropertyChanged;
        Apply();
    }

    public static bool IsAvailable => ClientId.Length > 0;

    /// <summary>Starts or stops the Discord connection to match the setting.</summary>
    public void Apply()
    {
        bool wanted = IsAvailable && _settings.Current.DiscordPresence;
        if (wanted && _client is null)
        {
            try
            {
                _client = new DiscordRpcClient(ClientId);
                _client.Initialize();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Discord presence failed to start: {ex.Message}");
                _client = null;
                return;
            }
        }
        else if (!wanted && _client is not null)
        {
            _client.ClearPresence();
            _client.Dispose();
            _client = null;
            return;
        }

        Update();
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerService.CurrentSong) or nameof(PlayerService.IsPlaying))
            Update();
    }

    private void Update()
    {
        if (_client is null) return;

        if (!_player.HasSong || !_player.IsPlaying)
        {
            _client.ClearPresence();
            return;
        }

        _client.SetPresence(new RichPresence
        {
            Details = Truncate(_player.CurrentSong.Song.Title),
            State = Truncate(_player.CurrentSong.Song.Game),
            Timestamps = new Timestamps(DateTime.UtcNow - _player.Position),
            Assets = new Assets { LargeImageKey = "radio", LargeImageText = "RPGGamer Radio" },
        });
    }

    /// <summary>Discord limits text fields to 128 bytes of UTF-8.</summary>
    private static string Truncate(string text)
    {
        if (Encoding.UTF8.GetByteCount(text) <= MaxFieldBytes) return text;
        while (Encoding.UTF8.GetByteCount(text + "…") > MaxFieldBytes)
            text = text[..^1];
        return text + "…";
    }

    public void Dispose()
    {
        _client?.ClearPresence();
        _client?.Dispose();
    }
}
