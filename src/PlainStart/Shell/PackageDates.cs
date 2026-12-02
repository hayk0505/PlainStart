using PlainStart.Core.Diagnostics;
using Windows.Management.Deployment;

namespace PlainStart.Shell;

/// <summary>Install dates of Store/MSIX packages for the current user (read-only).</summary>
internal static class PackageDates
{
    public static IReadOnlyDictionary<string, DateTimeOffset> ByFamilyName()
    {
        var result = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var package in new PackageManager().FindPackagesForUser(""))
            {
                try
                {
                    var family = package.Id.FamilyName;
                    var installed = package.InstalledDate;
                    if (!result.TryGetValue(family, out var existing) || installed < existing)
                        result[family] = installed;
                }
                catch (Exception ex)
                {
                    Log.Write(ex, "Reading a package install date");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write(ex, "Listing packages");
        }
        return result;
    }
}
