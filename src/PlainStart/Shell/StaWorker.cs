using System.Collections.Concurrent;
using PlainStart.Core.Diagnostics;

namespace PlainStart.Shell;

/// <summary>One background STA thread for all shell COM work (enumeration, shortcuts, icons).</summary>
public sealed class StaWorker : IDisposable
{
    readonly BlockingCollection<Action> _queue = new();
    readonly Thread _thread;

    public StaWorker(string name = "PlainStart shell worker")
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = name };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public Task<T> Run<T>(Func<T> work)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _queue.Add(() =>
            {
                try { tcs.SetResult(work()); }
                catch (Exception ex) { tcs.SetException(ex); }
            });
        }
        catch (InvalidOperationException ex)
        {
            tcs.SetException(ex); // disposed
        }
        return tcs.Task;
    }

    void Loop()
    {
        foreach (var action in _queue.GetConsumingEnumerable())
        {
            try { action(); }
            catch (Exception ex) { Log.Write(ex, "Shell worker"); }
        }
    }

    public void Dispose() => _queue.CompleteAdding();
}
