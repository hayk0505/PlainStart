using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;
using PlainStart.Interop;

namespace PlainStart.Shell;

/// <summary>Reads the Start Menu "Programs" folders (per-user and all-users). Call on an STA thread.</summary>
internal static class ShortcutScanner
{
    public static IReadOnlyList<string> ProgramsRoots() =>
        new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
        }
        .Where(p => !string.IsNullOrEmpty(p) && Directory.Exists(p))
        .ToList();

    public static IReadOnlyList<ShortcutInfo> Scan(IEnumerable<string> roots)
    {
        var result = new List<ShortcutInfo>();
        foreach (var root in roots)
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                    .Where(f => f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch (Exception ex)
            {
                Log.Write(ex, $"Scanning {root}");
                continue;
            }

            var rootPath = root;
            result.AddRange(Resilient.Select(files, file =>
            {
                var relative = Path.GetRelativePath(rootPath, Path.GetDirectoryName(file)!);
                if (relative == ".")
                    relative = "";
                var name = Path.GetFileNameWithoutExtension(file);
                string? aumid = null, target = null;
                if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    (aumid, target) = ReadLink(file);
                return new ShortcutInfo(file, relative, name, aumid, target);
            }, (file, ex) => Log.Write(ex, $"Shortcut {file}")));
        }
        return result;
    }

    /// <summary>Reads the AUMID and target path without resolving the link (no disk or network search).</summary>
    static (string? aumid, string? target) ReadLink(string path)
    {
        object? link = null;
        try
        {
            link = new ShellLinkCoClass();
            ((IPersistFile)link).Load(path, 0 /* STGM_READ */);

            var sb = new StringBuilder(1024);
            var target = ((IShellLinkW)link).GetPath(sb, sb.Capacity, IntPtr.Zero, 0) == 0 && sb.Length > 0 ? sb.ToString() : null;

            string? aumid = null;
            var key = PropertyKey.AppUserModelId;
            if (((IPropertyStore)link).GetValue(ref key, out var pv) == 0)
            {
                aumid = pv.AsString();
                ShellApi.PropVariantClear(ref pv);
            }
            return (string.IsNullOrWhiteSpace(aumid) ? null : aumid, target);
        }
        catch (Exception ex)
        {
            Log.Write(ex, $"Reading shortcut {path}");
            return (null, null);
        }
        finally
        {
            if (link is not null)
                Marshal.ReleaseComObject(link);
        }
    }
}
