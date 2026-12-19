namespace SonicFlow.DataStructures;

/// <summary>
/// Listening history (LIFO): the most recently played song is on top.
/// Dynamic stack: backed by an array that doubles when it fills up.
/// Push / Pop / Peek are O(1) (Push is amortised O(1)).
/// </summary>
public class HistoryStack
{
    private Song[] items = new Song[8];
    private int top;   // number of items; also the index where the next push goes

    public int Count => top;
    public bool IsEmpty => top == 0;

    public StepLog Log { get; } = new StepLog();

    public void Push(Song song)
    {
        if (top == items.Length) Grow();
        items[top] = song;
        top++;
        Log.Add("Push: '" + song.Title + "' placed on top (size " + top + ")");
    }

    /// <summary>Remove and return the top song, or null if the history is empty.</summary>
    public Song? Pop()
    {
        if (top == 0)
        {
            Log.Add("Pop: stack is empty");
            return null;
        }
        top--;
        Song song = items[top];
        items[top] = null!;   // let go of the reference
        Log.Add("Pop: '" + song.Title + "' removed from top (size " + top + ")");
        return song;
    }

    /// <summary>Look at the top song without removing it, or null if empty.</summary>
    public Song? Peek()
    {
        return top == 0 ? null : items[top - 1];
    }

    /// <summary>History as an array, most recent first (top to bottom). Does not change the stack.</summary>
    public Song[] ToArray()
    {
        Song[] result = new Song[top];
        for (int i = 0; i < top; i++) result[i] = items[top - 1 - i];
        return result;
    }

    public void Clear()
    {
        items = new Song[8];
        top = 0;
        Log.Add("Clear: history emptied");
    }

    private void Grow()
    {
        Song[] bigger = new Song[items.Length * 2];
        for (int i = 0; i < top; i++) bigger[i] = items[i];
        items = bigger;
    }
}