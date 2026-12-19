namespace SonicFlow.DataStructures;

/// <summary>
/// The data every structure in this project stores.
/// Plain class: no logic, just properties.
/// </summary>
public class Song
{
    public int Id { get; set; }
    public string Title { get; set; }
    public string Artist { get; set; }
    public string Album { get; set; }
    public int DurationSeconds { get; set; }
    public string FilePath { get; set; }
    public int PlayCount { get; set; }
    public bool IsFavourite { get; set; }

    public Song(int id, string title, string artist = "Unknown", string album = "Unknown",
                int durationSeconds = 0, string filePath = "")
    {
        Id = id;
        Title = title;
        Artist = artist;
        Album = album;
        DurationSeconds = durationSeconds;
        FilePath = filePath;
    }

    public override string ToString()
    {
        return Title + " - " + Artist;
    }
}