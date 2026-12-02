namespace PlainStart.Core.Diagnostics;

/// <summary>Processes a list where any single item may fail, without losing the rest.</summary>
public static class Resilient
{
    /// <summary>Maps each item; items that throw are reported to <paramref name="onError"/> and skipped, null results dropped.</summary>
    public static List<TOut> Select<TIn, TOut>(IEnumerable<TIn> items, Func<TIn, TOut?> selector, Action<TIn, Exception> onError)
        where TOut : class
    {
        var result = new List<TOut>();
        foreach (var item in items)
        {
            try
            {
                if (selector(item) is { } mapped)
                    result.Add(mapped);
            }
            catch (Exception ex)
            {
                onError(item, ex);
            }
        }
        return result;
    }
}
