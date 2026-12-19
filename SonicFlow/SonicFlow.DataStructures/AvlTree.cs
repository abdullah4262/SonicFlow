using System;

namespace SonicFlow.DataStructures;

/// <summary>
/// Sorted library: a self-balancing binary search tree ordered by song title
/// (case-insensitive; ties broken by Id so two songs with the same title can coexist).
/// After every insert/delete the tree rebalances using the four rotations
/// (LL, RR, LR, RL), so height stays O(log n) and everything below is O(log n).
/// </summary>
public class AvlTree
{
    private class Node
    {
        public Song Song;
        public Node? Left;
        public Node? Right;
        public int Height = 1;   // a leaf has height 1, an empty subtree 0

        public Node(Song song)
        {
            Song = song;
        }
    }

    private Node? root;
    private bool changed;   // set by Insert/Delete so the public methods know what happened

    public int Count { get; private set; }

    /// <summary>Height of the whole tree (0 when empty).</summary>
    public int Height => HeightOf(root);

    /// <summary>Balance factor of the root: height(left) - height(right). Always -1, 0 or 1.</summary>
    public int RootBalanceFactor => BalanceFactorOf(root);

    public StepLog Log { get; } = new StepLog();

    // ---------- comparison ----------

    private static int Compare(Song a, Song b)
    {
        int c = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
        if (c != 0) return c;
        return a.Id.CompareTo(b.Id);
    }

    // ---------- height / balance ----------

    private static int HeightOf(Node? n)
    {
        return n == null ? 0 : n.Height;
    }

    private static int BalanceFactorOf(Node? n)
    {
        return n == null ? 0 : HeightOf(n.Left) - HeightOf(n.Right);
    }

    private static void UpdateHeight(Node n)
    {
        int l = HeightOf(n.Left);
        int r = HeightOf(n.Right);
        n.Height = 1 + (l > r ? l : r);
    }

    // ---------- rotations ----------

    //        y                x
    //       / \              / \
    //      x   C    ==>     A   y
    //     / \                  / \
    //    A   B                B   C
    private Node RotateRight(Node y)
    {
        Node x = y.Left!;
        y.Left = x.Right;
        x.Right = y;
        UpdateHeight(y);
        UpdateHeight(x);
        Log.Add("RotateRight at '" + y.Song.Title + "': '" + x.Song.Title + "' becomes the subtree root");
        return x;
    }

    private Node RotateLeft(Node x)
    {
        Node y = x.Right!;
        x.Right = y.Left;
        y.Left = x;
        UpdateHeight(x);
        UpdateHeight(y);
        Log.Add("RotateLeft at '" + x.Song.Title + "': '" + y.Song.Title + "' becomes the subtree root");
        return y;
    }

    /// <summary>Recompute the height and fix any imbalance with one of the four rotation cases.</summary>
    private Node Rebalance(Node node)
    {
        UpdateHeight(node);
        int balance = BalanceFactorOf(node);

        if (balance > 1)   // left side too tall
        {
            if (BalanceFactorOf(node.Left) >= 0)
            {
                Log.Add("Imbalance at '" + node.Song.Title + "': Left-Left case");
                return RotateRight(node);
            }
            Log.Add("Imbalance at '" + node.Song.Title + "': Left-Right case");
            node.Left = RotateLeft(node.Left!);
            return RotateRight(node);
        }

        if (balance < -1)  // right side too tall
        {
            if (BalanceFactorOf(node.Right) <= 0)
            {
                Log.Add("Imbalance at '" + node.Song.Title + "': Right-Right case");
                return RotateLeft(node);
            }
            Log.Add("Imbalance at '" + node.Song.Title + "': Right-Left case");
            node.Right = RotateRight(node.Right!);
            return RotateLeft(node);
        }

        return node;
    }

    // ---------- insert ----------

    /// <summary>Add a song. Returns false if the same song (title + Id) is already there.</summary>
    public bool Insert(Song song)
    {
        changed = false;
        root = Insert(root, song);
        if (changed) Count++;
        return changed;
    }

    private Node Insert(Node? node, Song song)
    {
        if (node == null)
        {
            changed = true;
            Log.Add("Insert: '" + song.Title + "' placed as a new leaf");
            return new Node(song);
        }

        int c = Compare(song, node.Song);
        if (c < 0) node.Left = Insert(node.Left, song);
        else if (c > 0) node.Right = Insert(node.Right, song);
        else return node;   // duplicate: nothing to do

        return Rebalance(node);
    }

    // ---------- delete ----------

    /// <summary>Remove a song (matched by title + Id). Returns false if it is not in the tree.</summary>
    public bool Delete(Song song)
    {
        changed = false;
        root = Delete(root, song);
        if (changed) Count--;
        return changed;
    }

    private Node? Delete(Node? node, Song song)
    {
        if (node == null) return null;

        int c = Compare(song, node.Song);
        if (c < 0)
        {
            node.Left = Delete(node.Left, song);
        }
        else if (c > 0)
        {
            node.Right = Delete(node.Right, song);
        }
        else
        {
            changed = true;
            Log.Add("Delete: found '" + node.Song.Title + "'");

            if (node.Left == null) return node.Right;    // 0 or 1 child: splice it out
            if (node.Right == null) return node.Left;

            // two children: replace with the in-order successor (smallest in the right subtree)
            Node successor = node.Right;
            while (successor.Left != null) successor = successor.Left;
            node.Song = successor.Song;
            node.Right = Delete(node.Right, successor.Song);
        }

        return Rebalance(node);
    }

    // ---------- search ----------

    /// <summary>Find a song by exact title (case-insensitive). If several share the title, one of them is returned. O(log n).</summary>
    public Song? Search(string title)
    {
        Node? node = root;
        while (node != null)
        {
            int c = string.Compare(title, node.Song.Title, StringComparison.OrdinalIgnoreCase);
            if (c == 0) return node.Song;
            node = c < 0 ? node.Left : node.Right;
        }
        return null;
    }

    /// <summary>All songs whose title starts with the text, in title order (for search-as-you-type).</summary>
    public Song[] SearchPrefix(string prefix)
    {
        Song[] buffer = new Song[Count];
        int n = 0;
        CollectPrefix(root, prefix, buffer, ref n);

        Song[] result = new Song[n];
        for (int i = 0; i < n; i++) result[i] = buffer[i];
        return result;
    }

    private static void CollectPrefix(Node? node, string prefix, Song[] buffer, ref int n)
    {
        if (node == null) return;

        string title = node.Song.Title;
        string head = title.Length >= prefix.Length ? title.Substring(0, prefix.Length) : title;
        int c = string.Compare(prefix, head, StringComparison.OrdinalIgnoreCase);

        // Titles are sorted, so we only need to visit the side that can contain matches.
        if (c <= 0) CollectPrefix(node.Left, prefix, buffer, ref n);
        if (c == 0) buffer[n++] = node.Song;
        if (c >= 0) CollectPrefix(node.Right, prefix, buffer, ref n);
    }

    public bool Contains(string title)
    {
        return Search(title) != null;
    }

    // ---------- traversal ----------

    /// <summary>All songs sorted by title (left, node, right). O(n).</summary>
    public Song[] InOrder()
    {
        Song[] result = new Song[Count];
        int n = 0;
        InOrder(root, result, ref n);
        return result;
    }

    private static void InOrder(Node? node, Song[] result, ref int n)
    {
        if (node == null) return;
        InOrder(node.Left, result, ref n);
        result[n++] = node.Song;
        InOrder(node.Right, result, ref n);
    }

    /// <summary>
    /// Tree shape as text lines (one per node, indented by depth, with height and balance factor)
    /// so the Visualizer can draw it.
    /// </summary>
    public string[] Describe()
    {
        string[] lines = new string[Count];
        int n = 0;
        Describe(root, 0, lines, ref n);
        return lines;
    }

    private static void Describe(Node? node, int depth, string[] lines, ref int n)
    {
        if (node == null) return;
        Describe(node.Right, depth + 1, lines, ref n);   // right first so the printout reads like a sideways tree
        lines[n++] = new string(' ', depth * 4) + node.Song.Title +
                     " (h=" + node.Height + ", bf=" + BalanceFactorOf(node) + ")";
        Describe(node.Left, depth + 1, lines, ref n);
    }

    public void Clear()
    {
        root = null;
        Count = 0;
        Log.Add("Clear: tree emptied");
    }
}