namespace SonicFlow.DataStructures;

/// <summary>
/// Song lookup by Id. Collisions (two keys landing in the same bucket) are handled with
/// separate chaining: each bucket is a small linked list of entries.
/// The table doubles (to a prime size) and rehashes when it gets too full, so
/// insert / search / delete stay O(1) on average (worst case O(n) if everything collides).
/// </summary>
public class SongHashTable
{
    private class Entry
    {
        public int Key;
        public Song Value;
        public Entry? Next;

        public Entry(int key, Song value, Entry? next)
        {
            Key = key;
            Value = value;
            Next = next;
        }
    }

    private const double MaxLoadFactor = 0.75;

    private Entry?[] buckets = new Entry?[11];   // start with a prime size

    public int Count { get; private set; }
    public int Capacity => buckets.Length;
    public double LoadFactor => (double)Count / buckets.Length;

    /// <summary>How many inserts landed in an already-used bucket (for the Visualizer / report).</summary>
    public int CollisionCount { get; private set; }

    public StepLog Log { get; } = new StepLog();

    // ---------- hash function ----------

    private int Hash(int key, int size)
    {
        // Spread the bits a little, then fold into [0, size).
        uint h = (uint)key * 2654435761u;
        return (int)(h % (uint)size);
    }

    // ---------- operations ----------

    /// <summary>Add a song, or replace it if its Id is already stored.</summary>
    public void Insert(Song song)
    {
        int index = Hash(song.Id, buckets.Length);

        for (Entry? e = buckets[index]; e != null; e = e.Next)
        {
            if (e.Key == song.Id)
            {
                e.Value = song;
                Log.Add("Insert: Id " + song.Id + " already existed, value replaced");
                return;
            }
        }

        if (buckets[index] != null)
        {
            CollisionCount++;
            Log.Add("Insert: collision at bucket " + index + ", chaining Id " + song.Id + " onto the list");
        }
        else
        {
            Log.Add("Insert: Id " + song.Id + " stored in empty bucket " + index);
        }

        buckets[index] = new Entry(song.Id, song, buckets[index]);   // new entry goes at the chain's front
        Count++;

        if (LoadFactor > MaxLoadFactor) Resize();
    }

    /// <summary>Find a song by Id, or null if absent.</summary>
    public Song? Search(int songId)
    {
        int index = Hash(songId, buckets.Length);
        for (Entry? e = buckets[index]; e != null; e = e.Next)
        {
            if (e.Key == songId)
            {
                Log.Add("Search: Id " + songId + " found in bucket " + index);
                return e.Value;
            }
        }
        Log.Add("Search: Id " + songId + " not found (bucket " + index + ")");
        return null;
    }

    public bool ContainsKey(int songId)
    {
        return Search(songId) != null;
    }

    /// <summary>Remove a song by Id. Returns false if it was not stored.</summary>
    public bool Delete(int songId)
    {
        int index = Hash(songId, buckets.Length);
        Entry? previous = null;

        for (Entry? e = buckets[index]; e != null; e = e.Next)
        {
            if (e.Key == songId)
            {
                if (previous == null) buckets[index] = e.Next;   // removing the chain's first entry
                else previous.Next = e.Next;
                Count--;
                Log.Add("Delete: Id " + songId + " removed from bucket " + index);
                return true;
            }
            previous = e;
        }
        return false;
    }

    public void Clear()
    {
        buckets = new Entry?[11];
        Count = 0;
        CollisionCount = 0;
        Log.Add("Clear: table emptied");
    }

    // ---------- helpers for display ----------

    /// <summary>Every stored song (bucket order, not sorted).</summary>
    public Song[] GetAll()
    {
        Song[] result = new Song[Count];
        int n = 0;
        for (int i = 0; i < buckets.Length; i++)
            for (Entry? e = buckets[i]; e != null; e = e.Next)
                result[n++] = e.Value;
        return result;
    }

    /// <summary>Length of the chain in every bucket, so the Visualizer can draw the table.</summary>
    public int[] BucketLengths()
    {
        int[] lengths = new int[buckets.Length];
        for (int i = 0; i < buckets.Length; i++)
        {
            int len = 0;
            for (Entry? e = buckets[i]; e != null; e = e.Next) len++;
            lengths[i] = len;
        }
        return lengths;
    }

    // ---------- resizing ----------

    private void Resize()
    {
        int newSize = NextPrime(buckets.Length * 2);
        Entry?[] bigger = new Entry?[newSize];

        // Every key must be hashed again, because the modulus changed.
        for (int i = 0; i < buckets.Length; i++)
        {
            Entry? e = buckets[i];
            while (e != null)
            {
                Entry? next = e.Next;
                int index = Hash(e.Key, newSize);
                e.Next = bigger[index];
                bigger[index] = e;
                e = next;
            }
        }

        Log.Add("Resize: " + buckets.Length + " -> " + newSize + " buckets, all keys rehashed");
        buckets = bigger;
    }

    private static int NextPrime(int n)
    {
        while (!IsPrime(n)) n++;
        return n;
    }

    private static bool IsPrime(int n)
    {
        if (n < 2) return false;
        for (int i = 2; (long)i * i <= n; i++)
            if (n % i == 0) return false;
        return true;
    }
}