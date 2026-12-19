namespace SonicFlow.DataStructures;

/// <summary>
/// Top Charts: a binary max heap stored in an array, ordered by play count
/// (ties go to the lower Id so results are predictable).
/// Peek is O(1); insert / extract are O(log n).
/// IMPORTANT: change play counts only through IncrementPlayCount, otherwise the heap order breaks.
/// </summary>
public class MaxHeap
{
    private Song[] items = new Song[16];
    private int count;

    public int Count => count;
    public bool IsEmpty => count == 0;

    public StepLog Log { get; } = new StepLog();

    // ---------- index helpers (array layout of a binary tree) ----------
    private static int Parent(int i) { return (i - 1) / 2; }
    private static int LeftChild(int i) { return 2 * i + 1; }
    private static int RightChild(int i) { return 2 * i + 2; }

    /// <summary>True if a should sit above b in the heap.</summary>
    private static bool Outranks(Song a, Song b)
    {
        if (a.PlayCount != b.PlayCount) return a.PlayCount > b.PlayCount;
        return a.Id < b.Id;
    }

    // ---------- core operations ----------

    /// <summary>Add a song, then bubble it up to its place. O(log n).</summary>
    public void Insert(Song song)
    {
        if (count == items.Length) Grow();
        items[count] = song;
        count++;
        Log.Add("Insert: '" + song.Title + "' (" + song.PlayCount + " plays) added at the bottom");
        SiftUp(count - 1);
    }

    /// <summary>The most-played song, without removing it, or null if empty. O(1).</summary>
    public Song? Peek()
    {
        return count == 0 ? null : items[0];
    }

    /// <summary>Remove and return the most-played song, or null if empty. O(log n).</summary>
    public Song? ExtractMax()
    {
        if (count == 0) return null;

        Song max = items[0];
        count--;
        items[0] = items[count];   // move the last item to the root...
        items[count] = null!;
        if (count > 0) SiftDown(0);   // ...and let it sink to where it belongs
        Log.Add("ExtractMax: '" + max.Title + "' removed from the root");
        return max;
    }

    /// <summary>
    /// Add one play to a song and move it up if it now outranks its parent.
    /// Finding the song is O(n); the re-ordering is O(log n). Returns false if the song is not in the heap.
    /// </summary>
    public bool IncrementPlayCount(int songId)
    {
        int index = IndexOf(songId);
        if (index < 0) return false;

        items[index].PlayCount++;
        Log.Add("IncrementPlayCount: '" + items[index].Title + "' now has " + items[index].PlayCount + " plays");
        SiftUp(index);   // the count only went up, so it can only move up
        return true;
    }

    /// <summary>Remove a song (e.g. it was deleted from the library). Returns false if absent.</summary>
    public bool Remove(int songId)
    {
        int index = IndexOf(songId);
        if (index < 0) return false;

        Song removed = items[index];
        count--;
        if (index != count)
        {
            items[index] = items[count];   // fill the hole with the last item
            items[count] = null!;
            SiftUp(index);                 // it may need to go either way
            SiftDown(index);
        }
        else
        {
            items[count] = null!;
        }
        Log.Add("Remove: '" + removed.Title + "' taken out of the heap");
        return true;
    }

    // ---------- Top N ----------

    /// <summary>
    /// The N most-played songs, best first. Works on a COPY of the heap so this heap is left
    /// exactly as it was. O(n + N log n).
    /// </summary>
    public Song[] GetTopN(int n)
    {
        if (n > count) n = count;
        if (n < 0) n = 0;

        MaxHeap working = new MaxHeap();
        working.items = new Song[items.Length];
        for (int i = 0; i < count; i++) working.items[i] = items[i];
        working.count = count;

        Song[] top = new Song[n];
        for (int i = 0; i < n; i++) top[i] = working.ExtractMax()!;
        return top;
    }

    /// <summary>Convenience for the Top Charts screen.</summary>
    public Song[] GetTop10()
    {
        return GetTopN(10);
    }

    // ---------- build ----------

    /// <summary>
    /// Replace the heap's contents with these songs (used when rebuilding from the database on startup).
    /// Bottom-up heapify: O(n), faster than inserting one by one.
    /// </summary>
    public void BuildFrom(Song[] songs)
    {
        items = new Song[songs.Length < 16 ? 16 : songs.Length];
        for (int i = 0; i < songs.Length; i++) items[i] = songs[i];
        count = songs.Length;

        for (int i = Parent(count - 1); i >= 0 && count > 1; i--) SiftDown(i);
        Log.Add("BuildFrom: heapified " + count + " songs");
    }

    public void Clear()
    {
        items = new Song[16];
        count = 0;
        Log.Add("Clear: heap emptied");
    }

    /// <summary>The raw array layout (index 0 is the root) so the Visualizer can draw the tree.</summary>
    public Song[] ToArray()
    {
        Song[] result = new Song[count];
        for (int i = 0; i < count; i++) result[i] = items[i];
        return result;
    }

    // ---------- internals ----------

    private int IndexOf(int songId)
    {
        for (int i = 0; i < count; i++)
            if (items[i].Id == songId) return i;
        return -1;
    }

    private void SiftUp(int i)
    {
        while (i > 0 && Outranks(items[i], items[Parent(i)]))
        {
            Log.Add("SiftUp: swap '" + items[i].Title + "' with parent '" + items[Parent(i)].Title + "'");
            Swap(i, Parent(i));
            i = Parent(i);
        }
    }

    private void SiftDown(int i)
    {
        while (true)
        {
            int left = LeftChild(i);
            int right = RightChild(i);
            int biggest = i;

            if (left < count && Outranks(items[left], items[biggest])) biggest = left;
            if (right < count && Outranks(items[right], items[biggest])) biggest = right;

            if (biggest == i) return;   // heap property restored

            Log.Add("SiftDown: swap '" + items[i].Title + "' with child '" + items[biggest].Title + "'");
            Swap(i, biggest);
            i = biggest;
        }
    }

    private void Swap(int a, int b)
    {
        Song t = items[a];
        items[a] = items[b];
        items[b] = t;
    }

    private void Grow()
    {
        Song[] bigger = new Song[items.Length * 2];
        for (int i = 0; i < count; i++) bigger[i] = items[i];
        items = bigger;
    }
}