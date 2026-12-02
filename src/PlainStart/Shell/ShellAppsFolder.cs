using System.Runtime.InteropServices;
using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;
using PlainStart.Interop;

namespace PlainStart.Shell;

/// <summary>Lists shell:AppsFolder — everything Windows considers an installed app. Call on an STA thread.</summary>
internal static class ShellAppsFolder
{
    public static IReadOnlyList<ShellAppItem> Enumerate()
    {
        var result = new List<ShellAppItem>();
        var folderId = ShellApi.FOLDERID_AppsFolder;
        var iidItem = ShellApi.IID_IShellItem;
        ShellApi.SHGetKnownFolderItem(ref folderId, 0, IntPtr.Zero, ref iidItem, out var folder);
        try
        {
            var bhid = ShellApi.BHID_EnumItems;
            var iidEnum = ShellApi.IID_IEnumShellItems;
            folder.BindToHandler(IntPtr.Zero, ref bhid, ref iidEnum, out var enumPtr);
            var enumerator = (IEnumShellItems)Marshal.GetObjectForIUnknown(enumPtr);
            Marshal.Release(enumPtr);
            try
            {
                var batch = new IShellItem[1];
                while (enumerator.Next(1, batch, out var fetched) == 0 && fetched == 1)
                {
                    var item = batch[0];
                    try
                    {
                        var name = ShellApi.DisplayName(item, SIGDN.NormalDisplay);
                        var parsing = ShellApi.DisplayName(item, SIGDN.ParentRelativeParsing);
                        if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(parsing))
                            result.Add(new ShellAppItem(parsing, name, ShellApi.ResolveKnownFolderPath(parsing)));
                    }
                    catch (Exception ex)
                    {
                        // .NET maps many HRESULTs to non-COM exception types; any one bad item is skipped.
                        Log.Write(ex, "AppsFolder item");
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(item);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(enumerator);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(folder);
        }
        return result;
    }
}
