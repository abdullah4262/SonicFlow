namespace SonicFlow.DataStructures;

/// <summary>
/// A tiny growable list of text lines. Every structure writes what it is doing
/// here so the DSA Visualizer can replay the steps (pointer moves, rotations, swaps...).
/// Built on a plain array because built-in collections are not allowed.
/// </summary>
public class StepLog
{
    private string[] items = new string[16];
    private int count;

    public int Count => count;

    public void Add(string step)
    {
        if (count == items.Length)
        {
            string[] bigger = new string[items.Length * 2];
            for (int i = 0; i < count; i++) bigger[i] = items[i];
            items = bigger;
        }
        items[count++] = step;
    }

    public string[] ToArray()
    {
        string[] result = new string[count];
        for (int i = 0; i < count; i++) result[i] = items[i];
        return result;
    }

    public void Clear()
    {
        items = new string[16];
        count = 0;
    }
}