namespace SonicFlow.DataStructures;

/// <summary>
/// "Play Next" queue (FIFO): songs play in the order they were added.
/// Circular-array queue: front/back indexes wrap around so no shifting is ever needed.
/// Enqueue / Dequeue are O(1) (Enqueue is amortised O(1)).
/// </summary>
public class PlayQueue
{
    private Song[] items = new Song[8];
    private int front;   // index of the oldest item
    private int count;

    public int Count => count;
    public bool IsEmpty => count == 0;

    public StepLog Log { get; } = new StepLog();

    public void Enqueue(Song song)
    {
        if (count == items.Length) Grow();
        int back = (front + count) % items.Length;
        items[back] = song;
        count++;
        Log.Add("Enqueue: '" + song.Title + "' added at the back (size " + count + ")");
    }

    /// <summary>Remove and return the song at the front, or null if the queue is empty.</summary>
    public Song? Dequeue()
    {
        if (count == 0)
        {
            Log.Add("Dequeue: queue is empty");
            return null;
        }
        Song song = items[front];
        items[front] = null!;
        front = (front + 1) % items.Length;
        count--;
        Log.Add("Dequeue: '" + song.Title + "' removed from the front (size " + count + ")");
        return song;
    }

    /// <summary>Look at the next song to play without removing it, or null if empty.</summary>
    public Song? Peek()
    {
        return count == 0 ? null : items[front];
    }

    /// <summary>Queue contents in play order (front first). Does not change the queue.</summary>
    public Song[] ToArray()
    {
        Song[] result = new Song[count];
        for (int i = 0; i < count; i++) result[i] = items[(front + i) % items.Length];
        return result;
    }

    public void Clear()
    {
        items = new Song[8];
        front = 0;
        count = 0;
        Log.Add("Clear: queue emptied");
    }

    private void Grow()
    {
        Song[] bigger = new Song[items.Length * 2];
        for (int i = 0; i < count; i++) bigger[i] = items[(front + i) % items.Length];
        items = bigger;
        front = 0;   // unrolled: the oldest item is now at index 0
    }
}