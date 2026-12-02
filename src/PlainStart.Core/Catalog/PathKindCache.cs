namespace PlainStart.Core.Catalog;

/// <summary>
/// Remembers whether pinned paths exist, without ever making the caller wait. A path seen for the
/// first time gets a guess (folder, or file if it has an extension) and is queued; a background
/// thread calls <see cref="ProbePending"/>, which does the real (possibly slow, e.g. a disconnected
/// network drive) check and raises <see cref="Changed"/> when an answer differs from what was shown.
/// </summary>
public sealed class PathKindCache
{
    readonly Func<string, PathKind> _probe;
    readonly object _gate = new();
    readonly Dictionary<string, PathKind> _known = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);

    public PathKindCache(Func<string, PathKind> probe) => _probe = probe;

    /// <summary>Raised (on the probing thread) when a probed answer differs from the shown one.</summary>
    public event Action? Changed;

    public bool HasPending
    {
        get { lock (_gate) return _pending.Count > 0; }
    }

    /// <summary>Never blocks: the cached answer, or a guess while the real check is queued.</summary>
    public PathKind Get(string path)
    {
        lock (_gate)
        {
            if (_known.TryGetValue(path, out var kind))
                return kind;
            kind = Guess(path);
            _known[path] = kind;
            _pending.Add(path);
            return kind;
        }
    }

    /// <summary>Checks every queued path. Call on a background thread.</summary>
    public void ProbePending()
    {
        var changed = false;
        while (true)
        {
            string path;
            lock (_gate)
            {
                if (_pending.Count == 0)
                    break;
                path = _pending.First();
                _pending.Remove(path);
            }

            PathKind kind;
            try { kind = _probe(path); }
            catch (Exception) { kind = PathKind.Missing; }

            lock (_gate)
            {
                if (!_known.TryGetValue(path, out var shown) || shown != kind)
                    changed = true;
                _known[path] = kind;
            }
        }
        if (changed)
            Changed?.Invoke();
    }

    /// <summary>Re-checks every known path (e.g. when the menu opens); current answers stay until then.</summary>
    public void InvalidateAll()
    {
        lock (_gate)
            _pending.UnionWith(_known.Keys);
    }

    public static PathKind Guess(string path) =>
        Path.HasExtension(Path.GetFileName(path.TrimEnd('\\'))) ? PathKind.File : PathKind.Folder;
}
