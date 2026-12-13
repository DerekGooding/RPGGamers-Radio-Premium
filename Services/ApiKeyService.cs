using GamerRadio.ViewModel.Windows;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace GamerRadio.Services;

public enum ApiKeyStatus { Valid, Invalid, Missing, Unreachable }

/// <summary>
/// Stores the GitHub API key encrypted for the current Windows user (DPAPI),
/// prompts for it, and checks whether it can reach the song repository.
/// </summary>
public class ApiKeyService
{
    public const string SongRepoApiUrl = "https://api.github.com/repos/DerekGooding/SongBackup";

    private readonly string _keyPath;
    private readonly string _legacyKeyPath;
    private string? _key;
    private bool _isPrompting;

    public ApiKeyService(SettingsService settings)
    {
        _keyPath = Path.Combine(settings.AppFolder, "apikey.bin");
        _legacyKeyPath = Path.Combine(settings.AppFolder, "apikey.txt");
    }

    public string Key => _key ??= Load();

    public bool HasKey => Key.Length > 0;

    /// <summary>The key with all but the last four characters hidden, for display.</summary>
    public string MaskedKey => Key.Length <= 4 ? new string('•', Key.Length) : new string('•', 12) + Key[^4..];

    public event EventHandler? KeyChanged;

    public void Save(string key)
    {
        _key = key.Trim();
        Directory.CreateDirectory(Path.GetDirectoryName(_keyPath)!);

        if (_key.Length == 0)
        {
            File.Delete(_keyPath);
        }
        else
        {
            byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(_key), null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(_keyPath, encrypted);
        }

        KeyChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Shows the key dialog. Returns true if the user entered a key.</summary>
    public bool Prompt()
    {
        // The dialog runs a nested message loop; never stack a second prompt on top of it.
        if (_isPrompting)
            return false;

        _isPrompting = true;
        try
        {
            var dialog = new InputTextWindow(Key);
            if (Application.Current.MainWindow is { IsVisible: true } owner)
                dialog.Owner = owner;

            if (dialog.ShowDialog() != true)
                return false; // Cancel keeps the existing key.

            Save(dialog.Result);
            return HasKey;
        }
        finally
        {
            _isPrompting = false;
        }
    }

    public Task<ApiKeyStatus> TestAsync(CancellationToken token = default) => TestAsync(Key, token);

    /// <summary>Checks whether the key can see the song repository.</summary>
    public static async Task<ApiKeyStatus> TestAsync(string key, CancellationToken token = default)
    {
        if (key.Length == 0)
            return ApiKeyStatus.Missing;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, SongRepoApiUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using HttpResponseMessage response = await Http.Client.SendAsync(request, token);
            return response.IsSuccessStatusCode ? ApiKeyStatus.Valid : ApiKeyStatus.Invalid;
        }
        catch (HttpRequestException)
        {
            return ApiKeyStatus.Unreachable;
        }
    }

    private string Load()
    {
        try
        {
            if (File.Exists(_keyPath))
            {
                byte[] decrypted = ProtectedData.Unprotect(File.ReadAllBytes(_keyPath), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted).Trim();
            }

            // Earlier versions stored the key as plain text: encrypt it and remove the old file.
            if (File.Exists(_legacyKeyPath))
            {
                string legacy = File.ReadAllText(_legacyKeyPath).Trim();
                Save(legacy);
                File.Delete(_legacyKeyPath);
                return legacy;
            }
        }
        catch (Exception ex) when (ex is IOException or CryptographicException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Loading API key failed: {ex}");
        }

        return string.Empty;
    }
}

/// <summary>One HttpClient shared by the whole app.</summary>
public static class Http
{
    public static HttpClient Client { get; } = Create();

    private static HttpClient Create()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("RPGGamerRadio", "1.0"));
        return client;
    }
}
