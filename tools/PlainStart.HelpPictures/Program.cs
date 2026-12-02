using System.Windows;
using System.Windows.Threading;
using PlainStart.UI;

namespace PlainStart.HelpPictures;

/// <summary>
/// Writes the "How to use PlainStart" pictures into src/PlainStart/Help and the README's pictures
/// into docs/images (or the folders given as the first and second arguments). Uses sample content
/// only and never writes to PlainStart's data folder. While it runs, menus open on screen for a
/// moment while they are captured.
/// </summary>
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var outDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(RepositoryFolder(), "src", "PlainStart", "Help");
        var showcaseDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(RepositoryFolder(), "docs", "images");
        Directory.CreateDirectory(outDir);
        Console.WriteLine($"Writing help pictures to {outDir}");

        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.Dark };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/PlainStart;component/UI/Theme.xaml") });
        RailView.ShowAccountPicture = false;

        var code = 0;
        try
        {
            new Shots(outDir, showcaseDir).All();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            code = 1;
        }
        // Worker threads (icons, path checks) would keep the process alive.
        Environment.Exit(code);
        return code;
    }

    /// <summary>The repository this tool was built from.</summary>
    static string RepositoryFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PlainStart.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("PlainStart.sln not found above the tool; pass the output folders.");
    }

    /// <summary>Lets queued work (layout, rendering, icons arriving) run for a while.</summary>
    public static void Pump(int milliseconds)
    {
        var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < end)
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(15);
        }
    }
}
