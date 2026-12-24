namespace KeyDeck.Storage;

/// <summary>Bridges BLite's async-only document API to the synchronous store facade.</summary>
internal static class SyncWait
{
    public static T Get<T>(ValueTask<T> task) =>
        task.IsCompletedSuccessfully ? task.Result : task.AsTask().GetAwaiter().GetResult();

    public static void Get(ValueTask task)
    {
        if (task.IsCompletedSuccessfully)
        {
            task.GetAwaiter().GetResult();
            return;
        }

        task.AsTask().GetAwaiter().GetResult();
    }

    public static T Get<T>(Task<T> task) => task.GetAwaiter().GetResult();

    public static void Get(Task task) => task.GetAwaiter().GetResult();

    public static List<T> ToList<T>(IAsyncEnumerable<T> source)
    {
        var list = new List<T>();
        IAsyncEnumerator<T> enumerator = source.GetAsyncEnumerator(CancellationToken.None);
        try
        {
            while (ToBool(enumerator.MoveNextAsync()))
                list.Add(enumerator.Current);
        }
        finally
        {
            Get(enumerator.DisposeAsync());
        }

        return list;
    }

    static bool ToBool(ValueTask<bool> task) =>
        task.IsCompletedSuccessfully ? task.Result : task.AsTask().GetAwaiter().GetResult();
}
