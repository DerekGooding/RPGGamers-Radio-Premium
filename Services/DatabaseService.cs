using GamerRadio.Model;
using System.IO;

namespace GamerRadio.Services;

public class DatabaseService
{
    private const char separator = '|';

    private readonly Uri _database = new("Assets\\Links\\database.csv", UriKind.Relative);

    public List<Song> Read()
    {
        using Stream stream = Application.GetContentStream(_database).Stream;
        using StreamReader reader = new(stream);

        // ReadLine handles both CRLF and LF, so a line-ending change can't break parsing.
        List<Song> songs = [];
        while (reader.ReadLine() is string line)
        {
            if (!string.IsNullOrWhiteSpace(line))
                songs.Add(LineToSong(line));
        }
        return songs;
    }

    private Song LineToSong(string line)
    {
        string[] parts = line.Split(separator);
        return new Song(int.Parse(parts[0]), parts[1], parts[2], parts[3]);
    }
}
