using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GamerRadio.Services;

/// <summary>
/// Finds and decodes the embedded background art for a game. Images are decoded lazily
/// and scaled down, so only art that is actually shown costs memory.
/// </summary>
public class ImageService
{
    /// <summary>Largest width any view needs; bigger source images are decoded down to this.</summary>
    private const int MaxDecodeWidth = 640;
    private const string FolderMarker = ".Backgrounds.";

    private readonly Assembly _assembly = Assembly.GetExecutingAssembly();
    private readonly Dictionary<string, string> _resourcesByGame = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BitmapSource> _cache = [];
    private readonly string _fallbackResource;

    public ImageService()
    {
        foreach (string name in _assembly.GetManifestResourceNames())
        {
            int start = name.IndexOf(FolderMarker, StringComparison.Ordinal);
            if (start < 0 || !name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                continue;

            string fileName = name[(start + FolderMarker.Length)..^".jpg".Length];
            _resourcesByGame.TryAdd(NormalizeGameName(fileName), name);
        }

        _fallbackResource = _resourcesByGame["ComingSoon"];
    }

    public ImageSource GetImage(string game)
    {
        string resource = ResourceFor(game);
        if (_cache.TryGetValue(resource, out BitmapSource? cached))
            return cached;

        BitmapSource bitmap = Decode(resource);
        _cache[resource] = bitmap;
        return bitmap;
    }

    /// <summary>The original JPEG bytes, for consumers outside WPF (Windows media controls).</summary>
    public byte[] GetImageBytes(string game)
    {
        using Stream stream = OpenResource(ResourceFor(game));
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private string ResourceFor(string game)
        => _resourcesByGame.GetValueOrDefault(NormalizeGameName(game), _fallbackResource);

    private Stream OpenResource(string resource)
        => _assembly.GetManifestResourceStream(resource)
           ?? throw new FileNotFoundException($"Resource '{resource}' not found in assembly.");

    private BitmapSource Decode(string resource)
    {
        using Stream stream = OpenResource(resource);

        // Read just the header to learn the size, so small images are never scaled up.
        BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        int width = decoder.Frames[0].PixelWidth;
        stream.Position = 0;

        BitmapImage bitmap = new();
        bitmap.BeginInit();
        bitmap.StreamSource = stream;
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        if (width > MaxDecodeWidth)
            bitmap.DecodePixelWidth = MaxDecodeWidth;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Strips characters that can't appear in file names and removes accents (Pokémon -> Pokemon)
    /// so database game names line up with image file names.
    /// </summary>
    private static string NormalizeGameName(string name)
    {
        StringBuilder builder = new(name.Length);
        foreach (char c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (c is ':' or '/' or '\\' or '<' or '>' or '?' or '*' or '"' or '|')
                continue;
            builder.Append(c);
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
