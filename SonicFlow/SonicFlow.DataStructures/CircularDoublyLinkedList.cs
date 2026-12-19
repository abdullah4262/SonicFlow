namespace SonicFlow.DataStructures;

/// <summary>
/// Playlist navigation. Every node points to the next AND previous node, and the
/// last node points back to the first, so movement can wrap around (repeat mode).
/// Next / Previous are O(1); search is O(n).
/// </summary>
public class CircularDoublyLinkedList
{
    private class Node
    {
        public Song Data;
        public Node Next;
        public Node Prev;

        public Node(Song data)
        {
            Data = data;
            Next = this;   // a lone node is a circle of one
            Prev = this;
        }
    }

    private Node? head;
    private Node? current;

    public int Count { get; private set; }

    /// <summary>When true, Next on the last song wraps to the first (and Previous the other way).</summary>
    public bool RepeatMode { get; set; }

    /// <summary>Steps taken by the last operations, for the Visualizer.</summary>
    public StepLog Log { get; } = new StepLog();

    public bool IsEmpty => Count == 0;
    public Song? Current => current?.Data;

    // ---------- insert ----------

    /// <summary>Add at the end of the playlist. O(1).</summary>
    public void AddLast(Song song)
    {
        Node node = new Node(song);
        if (head == null)
        {
            head = node;
            current = node;
        }
        else
        {
            Node tail = head.Prev;
            tail.Next = node;
            node.Prev = tail;
            node.Next = head;
            head.Prev = node;
        }
        Count++;
        Log.Add("AddLast: '" + song.Title + "' linked after the tail; its Next points back to the head");
    }

    /// <summary>Add at the start of the playlist. O(1).</summary>
    public void AddFirst(Song song)
    {
        AddLast(song);
        head = head!.Prev;   // the new node is the tail; making it head puts it first
        Log.Add("AddFirst: '" + song.Title + "' became the new head");
    }

    /// <summary>Insert so the song ends up at the given index (0 = first). O(n).</summary>
    public void InsertAt(int index, Song song)
    {
        if (index <= 0) { AddFirst(song); return; }
        if (index >= Count) { AddLast(song); return; }

        Node target = NodeAt(index);          // new node goes just before this one
        Node node = new Node(song);
        node.Prev = target.Prev;
        node.Next = target;
        target.Prev.Next = node;
        target.Prev = node;
        Count++;
        Log.Add("InsertAt(" + index + "): '" + song.Title + "' inserted before '" + target.Data.Title + "'");
    }

    // ---------- delete ----------

    /// <summary>Remove the song with this Id. Returns false if it is not in the playlist. O(n).</summary>
    public bool RemoveById(int songId)
    {
        Node? node = FindNode(songId);
        if (node == null) return false;
        Unlink(node);
        return true;
    }

    /// <summary>Remove the song at this index. Returns false if the index is invalid. O(n).</summary>
    public bool RemoveAt(int index)
    {
        if (index < 0 || index >= Count) return false;
        Unlink(NodeAt(index));
        return true;
    }

    public void Clear()
    {
        head = null;
        current = null;
        Count = 0;
        Log.Add("Clear: playlist emptied");
    }

    private void Unlink(Node node)
    {
        if (Count == 1)
        {
            head = null;
            current = null;
        }
        else
        {
            node.Prev.Next = node.Next;
            node.Next.Prev = node.Prev;
            if (node == head) head = node.Next;
            if (node == current) current = node.Next;
        }
        Count--;
        Log.Add("Remove: '" + node.Data.Title + "' unlinked; neighbours now point to each other");
    }

    // ---------- search ----------

    /// <summary>Find a song by Id. O(n).</summary>
    public Song? Search(int songId)
    {
        return FindNode(songId)?.Data;
    }

    /// <summary>Position of a song (0-based), or -1 if absent. O(n).</summary>
    public int IndexOf(int songId)
    {
        if (head == null) return -1;
        Node node = head;
        for (int i = 0; i < Count; i++)
        {
            if (node.Data.Id == songId) return i;
            node = node.Next;
        }
        return -1;
    }

    private Node? FindNode(int songId)
    {
        if (head == null) return null;
        Node node = head;
        for (int i = 0; i < Count; i++)   // loop Count times: the list never ends with null
        {
            if (node.Data.Id == songId) return node;
            node = node.Next;
        }
        return null;
    }

    private Node NodeAt(int index)
    {
        Node node = head!;
        for (int i = 0; i < index; i++) node = node.Next;
        return node;
    }

    // ---------- navigation ----------

    /// <summary>Make this song the current one (e.g. the user clicked it). Returns false if absent.</summary>
    public bool SetCurrent(int songId)
    {
        Node? node = FindNode(songId);
        if (node == null) return false;
        current = node;
        Log.Add("SetCurrent: pointer moved to '" + node.Data.Title + "'");
        return true;
    }

    /// <summary>
    /// Move to the next song and return it. At the end of the playlist it wraps to the
    /// first song only if RepeatMode is on; otherwise it returns null and stays put. O(1).
    /// </summary>
    public Song? MoveNext()
    {
        if (current == null) return null;
        if (!RepeatMode && current.Next == head)
        {
            Log.Add("Next: end of playlist reached (repeat is off)");
            return null;
        }
        Node from = current;
        current = current.Next;
        Log.Add("Next: '" + from.Data.Title + "' -> '" + current.Data.Title + "'");
        return current.Data;
    }

    /// <summary>Move to the previous song and return it. Mirrors MoveNext. O(1).</summary>
    public Song? MovePrevious()
    {
        if (current == null) return null;
        if (!RepeatMode && current == head)
        {
            Log.Add("Previous: already at the first song (repeat is off)");
            return null;
        }
        Node from = current;
        current = current.Prev;
        Log.Add("Previous: '" + from.Data.Title + "' -> '" + current.Data.Title + "'");
        return current.Data;
    }

    // ---------- traversal ----------

    /// <summary>All songs from head to tail. O(n).</summary>
    public Song[] ToArrayForward()
    {
        Song[] result = new Song[Count];
        if (head == null) return result;
        Node node = head;
        for (int i = 0; i < Count; i++)
        {
            result[i] = node.Data;
            node = node.Next;
        }
        return result;
    }

    /// <summary>All songs from tail back to head. O(n).</summary>
    public Song[] ToArrayBackward()
    {
        Song[] result = new Song[Count];
        if (head == null) return result;
        Node node = head.Prev;
        for (int i = 0; i < Count; i++)
        {
            result[i] = node.Data;
            node = node.Prev;
        }
        return result;
    }
}