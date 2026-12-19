using System.Security.Cryptography;
using System.Text.RegularExpressions;
using SonicFlow.DataStructures;

namespace SonicFlow.Web;

public record Meta(int Id, string Title, string Artist, string Album, int Duration, string FilePath, int Owner);

/// <summary>
/// Shared part of SonicFlow: accounts, the audio files and the song catalogue.
/// Every signed-in person gets their own UserSession (their own hash table, AVL tree,
/// heap, stack, queue and playlist ring), so favourites, play counts, history and
/// playlists never mix between accounts.
/// </summary>
public class SonicEngine
{
    private static readonly string[] Allowed = { ".mp3", ".wav", ".ogg", ".m4a", ".flac", ".aac" };
    private static readonly string[] CoverExt = { ".jpg", ".png", ".webp" };

    public readonly object Gate = new();
    public Db Db { get; }
    private readonly string mediaDir;
    private readonly string coverDir;
    private readonly Dictionary<int, Meta> meta = new();
    private readonly HashSet<int> covered = new();
    private readonly Dictionary<int, UserSession> sessions = new();

    public SonicEngine(Db db, string mediaDir)
    {
        Db = db;
        this.mediaDir = mediaDir;
        Directory.CreateDirectory(mediaDir);
        coverDir = Path.Combine(mediaDir, "covers");
        Directory.CreateDirectory(coverDir);

        foreach (var m in db.Query("SELECT id,title,artist,album,duration,file_path,COALESCE(owner_id,0) FROM songs",
            r => new Meta(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetString(5), r.GetInt32(6))))
        {
            // The database keeps only the file name, so moving the project folder cannot break playback.
            string resolved = Resolve(m.FilePath);
            string name = Path.GetFileName(m.FilePath);
            if (m.FilePath != name && System.IO.File.Exists(resolved))
                db.Run("UPDATE songs SET file_path=$p WHERE id=$i", ("$p", name), ("$i", m.Id));
            meta[m.Id] = m with { FilePath = resolved };
        }

        // Pick up album art already embedded in the audio files (once per song).
        foreach (var m in meta.Values)
        {
            if (CoverPath(m.Id) != null) covered.Add(m.Id);
            else if (!System.IO.File.Exists(Path.Combine(coverDir, m.Id + ".noart"))) TryExtractCover(m.Id, m.FilePath);
        }
    }

    /// <summary>Old rows hold a full path from the original location; the file is looked up by name in Media.</summary>
    private string Resolve(string stored) =>
        Path.IsPathRooted(stored) && System.IO.File.Exists(stored) ? stored : Path.Combine(mediaDir, Path.GetFileName(stored));

    // ---------- shared catalogue helpers ----------
    public UserSession S(int uid)
    {
        lock (Gate)
        {
            if (!sessions.TryGetValue(uid, out var s)) sessions[uid] = s = new UserSession(this, uid, meta.Values.ToList());
            return s;
        }
    }
    public bool Exists(int id) { lock (Gate) return meta.ContainsKey(id); }
    public bool HasCover(int id) { lock (Gate) return covered.Contains(id); }
    public int OwnerOf(int id) { lock (Gate) return meta.TryGetValue(id, out var m) ? m.Owner : -1; }
    public string MediaFolder => mediaDir;
    public string? PathOf(int id) { lock (Gate) return meta.TryGetValue(id, out var m) ? m.FilePath : null; }

    public string? CoverPath(int id)
    {
        foreach (var ext in CoverExt)
        {
            string p = Path.Combine(coverDir, id + ext);
            if (System.IO.File.Exists(p)) return p;
        }
        return null;
    }

    private bool TryExtractCover(int id, string audioPath)
    {
        if (!System.IO.File.Exists(audioPath)) return false;   // missing audio: try again on the next start
        try
        {
            using var tf = TagLib.File.Create(audioPath);
            var pics = tf.Tag.Pictures;
            if (pics.Length > 0 && pics[0].Data.Count > 0)
            {
                string ext = (pics[0].MimeType ?? "").Contains("png") ? ".png" : ".jpg";
                System.IO.File.WriteAllBytes(Path.Combine(coverDir, id + ext), pics[0].Data.Data);
                covered.Add(id);
                return true;
            }
        }
        catch { }
        System.IO.File.WriteAllText(Path.Combine(coverDir, id + ".noart"), "");   // no embedded art: do not retry on every start
        return false;
    }

    // ---------- accounts ----------
    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);

    public int Register(string username, string password)
    {
        username = (username ?? "").Trim();
        if (!Regex.IsMatch(username, "^[A-Za-z0-9_.-]{3,24}$"))
            throw new InvalidOperationException("Username must be 3 to 24 characters: letters, numbers, dot, dash or underscore.");
        if ((password ?? "").Length < 6) throw new InvalidOperationException("Password must be at least 6 characters.");
        lock (Gate)
        {
            if (Db.Query("SELECT COUNT(*) FROM users WHERE username=$u", r => r.GetInt32(0), ("$u", username))[0] > 0)
                throw new InvalidOperationException("That username is taken.");
            bool first = Db.Query("SELECT COUNT(*) FROM users", r => r.GetInt32(0))[0] == 0;
            var salt = RandomNumberGenerator.GetBytes(16);
            int id = Db.Insert("INSERT INTO users(username,salt,hash) VALUES($u,$s,$h)",
                ("$u", username), ("$s", Convert.ToBase64String(salt)), ("$h", Convert.ToBase64String(Hash(password!, salt))));
            if (first) AdoptLegacyData(id);
            return id;
        }
    }

    /// <summary>Data saved before accounts existed goes to the very first account created.</summary>
    private void AdoptLegacyData(int uid)
    {
        Db.Run(@"UPDATE playlists SET user_id=$u WHERE user_id IS NULL OR user_id=0;
                 UPDATE history SET user_id=$u WHERE user_id IS NULL OR user_id=0;
                 UPDATE songs SET owner_id=$u WHERE owner_id IS NULL OR owner_id=0;
                 INSERT OR IGNORE INTO favourites(user_id,song_id) SELECT $u,id FROM songs WHERE is_favourite=1;
                 INSERT OR IGNORE INTO play_counts(user_id,song_id,count) SELECT $u,id,play_count FROM songs WHERE play_count>0;", ("$u", uid));
        foreach (var k in meta.Keys.ToList()) if (meta[k].Owner == 0) meta[k] = meta[k] with { Owner = uid };
    }

    public int? Login(string username, string password)
    {
        var rows = Db.Query("SELECT id,salt,hash FROM users WHERE username=$u",
            r => (Id: r.GetInt32(0), Salt: r.GetString(1), Hash: r.GetString(2)), ("$u", (username ?? "").Trim()));
        if (rows.Count == 0) return null;
        var calc = Hash(password ?? "", Convert.FromBase64String(rows[0].Salt));
        return CryptographicOperations.FixedTimeEquals(calc, Convert.FromBase64String(rows[0].Hash)) ? rows[0].Id : null;
    }

    public string? UserName(int id)
    {
        var r = Db.Query("SELECT username FROM users WHERE id=$i", x => x.GetString(0), ("$i", id));
        return r.Count == 0 ? null : r[0];
    }

    // ---------- library (shared) ----------
    public async Task<object> ImportAsync(int uid, IFormFile file)
    {
        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (Array.IndexOf(Allowed, ext) < 0)
            throw new InvalidOperationException("'" + file.FileName + "' is not supported. Use MP3, WAV, OGG, M4A, FLAC or AAC.");

        string path = Path.Combine(Path.GetDirectoryName(coverDir)!, Guid.NewGuid().ToString("N") + ext);
        await using (var fs = System.IO.File.Create(path)) await file.CopyToAsync(fs);

        string title = Path.GetFileNameWithoutExtension(file.FileName), artist = "Unknown", album = "Unknown";
        int duration = 0;
        try
        {
            using var tf = TagLib.File.Create(path);
            if (!string.IsNullOrWhiteSpace(tf.Tag.Title)) title = tf.Tag.Title.Trim();
            if (!string.IsNullOrWhiteSpace(tf.Tag.FirstPerformer)) artist = tf.Tag.FirstPerformer.Trim();
            if (!string.IsNullOrWhiteSpace(tf.Tag.Album)) album = tf.Tag.Album.Trim();
            duration = (int)Math.Round(tf.Properties.Duration.TotalSeconds);
        }
        catch
        {
            System.IO.File.Delete(path);
            throw new InvalidOperationException("'" + file.FileName + "' is damaged or is not a valid audio file.");
        }

        lock (Gate)
        {
            int id = Db.Insert("INSERT INTO songs(title,artist,album,duration,file_path,owner_id) VALUES($t,$a,$b,$d,$p,$o)",
                ("$t", title), ("$a", artist), ("$b", album), ("$d", duration), ("$p", Path.GetFileName(path)), ("$o", uid));
            var m = new Meta(id, title, artist, album, duration, path, uid);
            meta[id] = m;
            TryExtractCover(id, path);
            foreach (var s in sessions.Values) s.AddSong(m);
            return S(uid).One(id)!;
        }
    }

    public async Task SetCoverAsync(int uid, int id, IFormFile file)
    {
        lock (Gate)
        {
            if (!meta.TryGetValue(id, out var m)) throw new InvalidOperationException("That song is no longer in the library.");
            if (m.Owner != uid) throw new InvalidOperationException("Only the person who imported this song can change its cover.");
        }
        string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext == ".jpeg") ext = ".jpg";
        if (Array.IndexOf(CoverExt, ext) < 0) throw new InvalidOperationException("Use a JPG, PNG or WEBP image.");
        if (file.Length > 5_000_000) throw new InvalidOperationException("The image is too large (5 MB maximum).");
        lock (Gate)
        {
            foreach (var x in CoverExt) { var old = Path.Combine(coverDir, id + x); if (System.IO.File.Exists(old)) System.IO.File.Delete(old); }
            var none = Path.Combine(coverDir, id + ".noart"); if (System.IO.File.Exists(none)) System.IO.File.Delete(none);
        }
        await using (var fs = System.IO.File.Create(Path.Combine(coverDir, id + ext))) await file.CopyToAsync(fs);
        lock (Gate) covered.Add(id);
    }

    public bool Delete(int uid, int id)
    {
        lock (Gate)
        {
            if (!meta.TryGetValue(id, out var m)) return false;
            if (m.Owner != uid) throw new InvalidOperationException("Only the person who imported this song can delete it.");
            foreach (var s in sessions.Values) s.RemoveSong(id);
            meta.Remove(id);
            covered.Remove(id);
            Db.Run(@"DELETE FROM songs WHERE id=$i; DELETE FROM playlist_songs WHERE song_id=$i; DELETE FROM history WHERE song_id=$i;
                     DELETE FROM favourites WHERE song_id=$i; DELETE FROM play_counts WHERE song_id=$i", ("$i", id));
            try { if (System.IO.File.Exists(m.FilePath)) System.IO.File.Delete(m.FilePath); } catch { }
            try { var c = CoverPath(id); if (c != null) System.IO.File.Delete(c); } catch { }
            return true;
        }
    }
}

/// <summary>One person's data structures and playback state.</summary>
public class UserSession
{
    private readonly SonicEngine e;
    private readonly int uid;
    private Db db => e.Db;
    private object gate => e.Gate;

    public SongHashTable Table { get; } = new();
    public AvlTree Tree { get; } = new();
    public MaxHeap Heap { get; } = new();
    public HistoryStack History { get; } = new();
    public PlayQueue Queue { get; } = new();
    public CircularDoublyLinkedList Playing { get; } = new();

    public UserSession(SonicEngine e, int uid, List<Meta> metas)
    {
        this.e = e;
        this.uid = uid;
        var fav = db.Query("SELECT song_id FROM favourites WHERE user_id=$u", r => r.GetInt32(0), ("$u", uid)).ToHashSet();
        var counts = db.Query("SELECT song_id,count FROM play_counts WHERE user_id=$u", r => (Id: r.GetInt32(0), N: r.GetInt32(1)), ("$u", uid))
            .ToDictionary(x => x.Id, x => x.N);

        var songs = new List<Song>();
        foreach (var m in metas)
        {
            var s = new Song(m.Id, m.Title, m.Artist, m.Album, m.Duration, m.FilePath)
            { PlayCount = counts.TryGetValue(m.Id, out var n) ? n : 0, IsFavourite = fav.Contains(m.Id) };
            Table.Insert(s);
            Tree.Insert(s);
            songs.Add(s);
        }
        Heap.BuildFrom(songs.ToArray());

        var ids = db.Query("SELECT song_id FROM history WHERE user_id=$u ORDER BY id DESC LIMIT 200", r => r.GetInt32(0), ("$u", uid));
        ids.Reverse();                                   // oldest first, so the newest ends on top
        foreach (var id in ids) { var s = Table.Search(id); if (s != null) History.Push(s); }
    }

    // called by the engine (already inside the gate)
    public void AddSong(Meta m)
    {
        var s = new Song(m.Id, m.Title, m.Artist, m.Album, m.Duration, m.FilePath);
        Table.Insert(s); Tree.Insert(s); Heap.Insert(s);
    }
    public void RemoveSong(int id)
    {
        var s = Table.Search(id);
        if (s == null) return;
        Tree.Delete(s); Table.Delete(id); Heap.Remove(id); Playing.RemoveById(id);
    }

    public object Dto(Song s) => new
    {
        s.Id, s.Title, s.Artist, s.Album, s.DurationSeconds, s.PlayCount, s.IsFavourite,
        hasCover = e.HasCover(s.Id), mine = e.OwnerOf(s.Id) == uid
    };
    public object? One(int id) { lock (gate) { var s = Table.Search(id); return s == null ? null : Dto(s); } }
    private object[] Dtos(IEnumerable<Song> songs) => songs.Where(s => e.Exists(s.Id)).Select(Dto).ToArray();
    private static string[] Tail(string[] steps, int n = 60) => steps.Length <= n ? steps : steps[^n..];

    // ---------- library view ----------
    /// <summary>sort = title-avl | title-merge | title-quick | artist-merge | artist-quick</summary>
    public object[] Songs(string? q, string? sort)
    {
        lock (gate)
        {
            sort ??= "title-avl";
            var field = sort.StartsWith("artist") ? SortField.Artist : SortField.Title;
            Song[] source;
            if (sort == "title-avl") source = Tree.InOrder();
            else
            {
                var all = Table.GetAll();
                source = sort.EndsWith("quick") ? Sorting.QuickSort(all, field) : Sorting.MergeSort(all, field);
            }
            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                bool Has(string s) => s.Contains(q, StringComparison.OrdinalIgnoreCase);
                source = source.Where(s => Has(s.Title) || Has(s.Artist) || Has(s.Album)).ToArray();
            }
            return Dtos(source);
        }
    }

    public bool? ToggleFavourite(int id)
    {
        lock (gate)
        {
            var s = Table.Search(id);
            if (s == null) return null;
            s.IsFavourite = !s.IsFavourite;
            if (s.IsFavourite) db.Run("INSERT OR IGNORE INTO favourites(user_id,song_id) VALUES($u,$s)", ("$u", uid), ("$s", id));
            else db.Run("DELETE FROM favourites WHERE user_id=$u AND song_id=$s", ("$u", uid), ("$s", id));
            return s.IsFavourite;
        }
    }

    // ---------- playlists (private to this user) ----------
    private bool Owns(int pid) =>
        db.Query("SELECT COUNT(*) FROM playlists WHERE id=$p AND user_id=$u", r => r.GetInt32(0), ("$p", pid), ("$u", uid))[0] > 0;

    public object Playlists() => db.Query(
        "SELECT p.id, p.name, (SELECT COUNT(*) FROM playlist_songs WHERE playlist_id=p.id) FROM playlists p WHERE p.user_id=$u ORDER BY p.name COLLATE NOCASE",
        r => (object)new { id = r.GetInt32(0), name = r.GetString(1), count = r.GetInt32(2) }, ("$u", uid));

    public object CreatePlaylist(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new InvalidOperationException("Give the playlist a name.");
        int id = db.Insert("INSERT INTO playlists(name,user_id) VALUES($n,$u)", ("$n", name), ("$u", uid));
        return new { id, name, count = 0 };
    }

    public void DeletePlaylist(int id)
    {
        if (!Owns(id)) return;
        db.Run("DELETE FROM playlists WHERE id=$i; DELETE FROM playlist_songs WHERE playlist_id=$i", ("$i", id));
    }

    private List<int> PlaylistIds(int id) =>
        db.Query("SELECT song_id FROM playlist_songs WHERE playlist_id=$p ORDER BY position", r => r.GetInt32(0), ("$p", id));

    public object? Playlist(int id)
    {
        if (!Owns(id)) return null;
        var name = db.Query("SELECT name FROM playlists WHERE id=$i", r => r.GetString(0), ("$i", id))[0];
        lock (gate)
        {
            var songs = PlaylistIds(id).Select(i => Table.Search(i)).Where(s => s != null).Select(s => s!);
            return new { id, name, songs = Dtos(songs) };
        }
    }

    public void AddToPlaylist(int playlistId, int songId)
    {
        if (!Owns(playlistId)) throw new InvalidOperationException("Playlist not found.");
        if (!e.Exists(songId)) throw new InvalidOperationException("That song is no longer in the library.");
        int next = db.Query("SELECT COALESCE(MAX(position),-1)+1 FROM playlist_songs WHERE playlist_id=$p", r => r.GetInt32(0), ("$p", playlistId))[0];
        db.Run("INSERT OR IGNORE INTO playlist_songs(playlist_id,song_id,position) VALUES($p,$s,$n)", ("$p", playlistId), ("$s", songId), ("$n", next));
    }

    public void RemoveFromPlaylist(int playlistId, int songId)
    {
        if (!Owns(playlistId)) throw new InvalidOperationException("Playlist not found.");
        db.Run("DELETE FROM playlist_songs WHERE playlist_id=$p AND song_id=$s", ("$p", playlistId), ("$s", songId));
    }

    // ---------- playback ----------
    private void Register(Song song)
    {
        Heap.IncrementPlayCount(song.Id);
        History.Push(song);
        db.Run(@"INSERT INTO play_counts(user_id,song_id,count) VALUES($u,$s,$c) ON CONFLICT(user_id,song_id) DO UPDATE SET count=$c;
                 INSERT INTO history(song_id,user_id) VALUES($s,$u)", ("$u", uid), ("$s", song.Id), ("$c", song.PlayCount));
    }

    public Song Start(int songId, int? playlistId)
    {
        lock (gate)
        {
            var song = Table.Search(songId) ?? throw new InvalidOperationException("That song is no longer in the library.");
            string? path = e.PathOf(songId);
            if (path == null || !System.IO.File.Exists(path))
                throw new InvalidOperationException("Audio file '" + (path == null ? songId.ToString() : Path.GetFileName(path)) + "' was not found in the Media folder (" + e.MediaFolder + ").");
            Playing.Clear();
            if (playlistId is int pid && Owns(pid))
                foreach (int i in PlaylistIds(pid)) { var s = Table.Search(i); if (s != null) Playing.AddLast(s); }
            else
                foreach (var s in Tree.InOrder()) Playing.AddLast(s);

            if (!Playing.SetCurrent(songId)) { Playing.AddLast(song); Playing.SetCurrent(songId); }
            Register(song);
            return song;
        }
    }

    /// <summary>Play Next queue first (FIFO); otherwise the next song in the playlist ring.</summary>
    public Song? Next()
    {
        lock (gate)
        {
            Song? s = null;
            while (!Queue.IsEmpty)
            {
                var q = Queue.Dequeue();
                if (q != null && e.Exists(q.Id)) { s = q; break; }
            }
            if (s != null) Playing.SetCurrent(s.Id);
            else s = Playing.MoveNext();
            if (s != null) Register(s);
            return s;
        }
    }

    public Song? Previous()
    {
        lock (gate)
        {
            var s = Playing.MovePrevious();
            if (s != null) Register(s);
            return s;
        }
    }

    public bool SetRepeat(bool on) { lock (gate) { Playing.RepeatMode = on; return on; } }
    public object QueueItems() { lock (gate) return Dtos(Queue.ToArray()); }
    public object HistoryItems() { lock (gate) return Dtos(History.ToArray().Take(50)); }
    public object Top10() { lock (gate) return Dtos(Heap.GetTop10()); }

    public void Enqueue(int songId)
    {
        lock (gate)
        {
            var s = Table.Search(songId) ?? throw new InvalidOperationException("That song is no longer in the library.");
            Queue.Enqueue(s);
        }
    }
    public void ClearQueue() { lock (gate) Queue.Clear(); }

    // ---------- DSA visualizer ----------
    public object? Dsa(string name)
    {
        lock (gate)
        {
            switch (name)
            {
                case "list":
                    return new { items = Dtos(Playing.ToArrayForward().Where(s => s != null)), currentId = Playing.Current?.Id, repeat = Playing.RepeatMode, steps = Tail(Playing.Log.ToArray()) };
                case "stack":
                    return new { items = Dtos(History.ToArray()), steps = Tail(History.Log.ToArray()) };
                case "queue":
                    return new { items = Dtos(Queue.ToArray()), steps = Tail(Queue.Log.ToArray()) };
                case "hash":
                    return new { buckets = Table.BucketLengths(), count = Table.Count, capacity = Table.Capacity, loadFactor = Math.Round(Table.LoadFactor, 2), collisions = Table.CollisionCount, steps = Tail(Table.Log.ToArray()) };
                case "avl":
                    return new { lines = Table.Count == 0 ? Array.Empty<string>() : Tree.Describe(), height = Tree.Height, balance = Tree.RootBalanceFactor, count = Tree.Count, steps = Tail(Tree.Log.ToArray()) };
                case "heap":
                    return new { items = Dtos(Heap.ToArray()), steps = Tail(Heap.Log.ToArray()) };
                default:
                    return null;
            }
        }
    }

    /// <summary>Runs a sort on up to 16 songs (bucket order) and returns the recorded steps.</summary>
    public object DsaSort(string algo, string field)
    {
        lock (gate)
        {
            var f = field == "artist" ? SortField.Artist : SortField.Title;
            var sample = Table.GetAll().Take(16).ToArray();
            var log = new StepLog();
            var sorted = algo == "quick" ? Sorting.QuickSort(sample, f, log) : Sorting.MergeSort(sample, f, log);
            string Key(Song s) => f == SortField.Title ? s.Title : s.Artist;
            return new { before = sample.Select(Key).ToArray(), after = sorted.Select(Key).ToArray(), steps = log.ToArray() };
        }
    }
}
