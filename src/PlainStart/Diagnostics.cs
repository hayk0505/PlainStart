using System.Text;
using PlainStart.Core.Catalog;
using PlainStart.Core.Layout;
using PlainStart.Shell;

namespace PlainStart;

/// <summary>
/// Command-line checks that run without the menu:
/// <c>--dump-catalog &lt;file&gt;</c> writes every app found and how each seed tile resolves;
/// <c>--launch &lt;key&gt;</c> launches one app key.
/// </summary>
internal static class Diagnostics
{
    public static bool TryRun(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--dump-catalog")
        {
            DumpCatalog(args[1]);
            return true;
        }
        if (args.Length >= 2 && args[0] == "--dump-icons")
        {
            DumpIcons(args[1]);
            return true;
        }
        if (args.Length >= 2 && args[0] == "--launch")
        {
            using var sta = new StaWorker();
            var snapshot = sta.Run(AppCatalogLoader.Load).GetAwaiter().GetResult();
            var app = snapshot.Index.Resolve(args[1]) ?? new AppEntry(args[1], args[1], null, null, null, false);
            sta.Run(() => Launcher.LaunchNow(app)).GetAwaiter().GetResult();
            return true;
        }
        return false;
    }

    /// <summary>Writes the raw shell icons of the pinned tiles as PNGs plus a report of their alpha format.</summary>
    static void DumpIcons(string folder)
    {
        Directory.CreateDirectory(folder);
        using var sta = new StaWorker();
        var report = sta.Run(() =>
        {
            var snapshot = AppCatalogLoader.Load();
            var sb = new StringBuilder();
            foreach (var key in SeedLayout.Create().Groups.SelectMany(g => g.Tiles))
            {
                if (snapshot.Index.Resolve(key) is not { } app || key.StartsWith("builtin:", StringComparison.Ordinal))
                    continue;
                var name = string.Concat(app.DisplayName.Where(char.IsLetterOrDigit));
                var parsing = EnvPathKeyToParsing(app);
                foreach (var size in new[] { 24, 32, 48, 64 })
                {
                    var raw = IconLoader.LoadRaw(parsing, size);
                    if (raw is not { } r)
                    {
                        sb.AppendLine($"{app.DisplayName} @{size}: none");
                        continue;
                    }
                    var translucent = 0;
                    for (var i = 3; i < r.Bgra.Length; i += 4)
                        if (r.Bgra[i] is > 0 and < 255) translucent++;
                    sb.AppendLine($"{app.DisplayName} @{size}: {r.Width}x{r.Height} premultiplied={r.WasPremultiplied} translucent={translucent}");
                    var copy = (byte[])r.Bgra.Clone();
                    if (!r.WasPremultiplied)
                        PlainStart.Core.Catalog.IconPixels.Premultiply(copy);
                    var bmp = System.Windows.Media.Imaging.BitmapSource.Create(r.Width, r.Height, 96, 96,
                        System.Windows.Media.PixelFormats.Pbgra32, null, copy, r.Width * 4);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                    using var fs = File.Create(Path.Combine(folder, $"{name}-{size}.png"));
                    encoder.Save(fs);
                }
            }
            return sb.ToString();
        }).GetAwaiter().GetResult();
        File.WriteAllText(Path.Combine(folder, "report.txt"), report, Encoding.UTF8);
    }

    static string EnvPathKeyToParsing(AppEntry app) =>
        PlainStart.Core.Storage.EnvPath.IsPathKey(app.Key)
            ? PlainStart.Core.Storage.EnvPath.Expand(app.ShortcutPath ?? app.Key)
            : @"shell:AppsFolder\" + app.Key;

    static void DumpCatalog(string file)
    {
        using var sta = new StaWorker();
        var snapshot = sta.Run(AppCatalogLoader.Load).GetAwaiter().GetResult();
        var sb = new StringBuilder();
        foreach (var app in snapshot.Index.Apps.OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            snapshot.RealInstallDates.TryGetValue(app.Key, out var date);
            sb.AppendLine($"{app.Key} | {app.DisplayName} | {app.Folder} | {app.ShortcutPath} | {app.IsPackaged} | {date:yyyy-MM-dd}");
        }
        sb.AppendLine();
        sb.AppendLine("SEED");
        foreach (var key in SeedLayout.Create().Groups.SelectMany(g => g.Tiles))
            sb.AppendLine($"{key} -> {snapshot.Index.Resolve(key)?.DisplayName ?? "UNRESOLVED"}");
        File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
    }
}
