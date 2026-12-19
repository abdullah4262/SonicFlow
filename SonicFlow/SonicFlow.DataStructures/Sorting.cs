using System;

namespace SonicFlow.DataStructures;

public enum SortField
{
    Title,
    Artist
}

/// <summary>
/// Merge Sort (stable, O(n log n), O(n) extra space) and Quick Sort
/// (partition based, average O(n log n), worst case O(n^2)).
/// Both return a NEW sorted array and leave the input untouched.
/// Pass a StepLog if you want the steps recorded for the Visualizer.
/// </summary>
public static class Sorting
{
    // ---------- shared helpers ----------

    private static string KeyOf(Song s, SortField field)
    {
        return field == SortField.Title ? s.Title : s.Artist;
    }

    private static int Compare(Song a, Song b, SortField field)
    {
        return string.Compare(KeyOf(a, field), KeyOf(b, field), StringComparison.OrdinalIgnoreCase);
    }

    private static Song[] Copy(Song[] source)
    {
        Song[] copy = new Song[source.Length];
        for (int i = 0; i < source.Length; i++) copy[i] = source[i];
        return copy;
    }

    // ---------- Merge Sort ----------

    public static Song[] MergeSort(Song[] songs, SortField field, StepLog? log = null)
    {
        Song[] data = Copy(songs);
        if (data.Length < 2) return data;

        Song[] temp = new Song[data.Length];
        MergeSortRange(data, temp, 0, data.Length - 1, field, log);
        return data;
    }

    private static void MergeSortRange(Song[] data, Song[] temp, int left, int right, SortField field, StepLog? log)
    {
        if (left >= right) return;

        int mid = left + (right - left) / 2;
        log?.Add("Split [" + left + ".." + right + "] into [" + left + ".." + mid + "] and [" + (mid + 1) + ".." + right + "]");

        MergeSortRange(data, temp, left, mid, field, log);
        MergeSortRange(data, temp, mid + 1, right, field, log);
        Merge(data, temp, left, mid, right, field, log);
    }

    private static void Merge(Song[] data, Song[] temp, int left, int mid, int right, SortField field, StepLog? log)
    {
        int i = left;        // walks the left half
        int j = mid + 1;     // walks the right half
        int k = left;        // writes into temp

        while (i <= mid && j <= right)
        {
            // "<=" takes from the left half on ties, which keeps equal items in their original order (stable)
            if (Compare(data[i], data[j], field) <= 0) temp[k++] = data[i++];
            else temp[k++] = data[j++];
        }
        while (i <= mid) temp[k++] = data[i++];
        while (j <= right) temp[k++] = data[j++];

        for (int x = left; x <= right; x++) data[x] = temp[x];
        log?.Add("Merged [" + left + ".." + mid + "] with [" + (mid + 1) + ".." + right + "]");
    }

    // ---------- Quick Sort ----------

    public static Song[] QuickSort(Song[] songs, SortField field, StepLog? log = null)
    {
        Song[] data = Copy(songs);
        if (data.Length < 2) return data;

        QuickSortRange(data, 0, data.Length - 1, field, log);
        return data;
    }

    private static void QuickSortRange(Song[] data, int low, int high, SortField field, StepLog? log)
    {
        if (low >= high) return;

        int p = Partition(data, low, high, field, log);
        QuickSortRange(data, low, p - 1, field, log);
        QuickSortRange(data, p + 1, high, field, log);
    }

    private static int Partition(Song[] data, int low, int high, SortField field, StepLog? log)
    {
        // Use the middle element as pivot (swapped to the end) so already-sorted
        // libraries don't hit the O(n^2) worst case.
        int mid = low + (high - low) / 2;
        Swap(data, mid, high);
        Song pivot = data[high];
        log?.Add("Partition [" + low + ".." + high + "] with pivot '" + KeyOf(pivot, field) + "'");

        int boundary = low;   // everything before 'boundary' is smaller than the pivot
        for (int i = low; i < high; i++)
        {
            if (Compare(data[i], pivot, field) < 0)
            {
                Swap(data, i, boundary);
                boundary++;
            }
        }

        Swap(data, boundary, high);   // drop the pivot into its final position
        log?.Add("Pivot '" + KeyOf(pivot, field) + "' fixed at index " + boundary);
        return boundary;
    }

    private static void Swap(Song[] data, int a, int b)
    {
        if (a == b) return;
        Song t = data[a];
        data[a] = data[b];
        data[b] = t;
    }
}