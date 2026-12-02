using System.Text.Json;
using PlainStart.Core.Storage;

namespace PlainStart.Core.Layout;

/// <summary>The layout a new install starts with (seed-layout.json): one group, Essentials, with Calculator.</summary>
public static class SeedLayout
{
    const string ResourceName = "PlainStart.Core.seed-layout.json";

    public static LayoutDocument Create()
    {
        using var stream = typeof(SeedLayout).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing.");
        return JsonSerializer.Deserialize<LayoutDocument>(stream, JsonStore.Options)
            ?? throw new InvalidOperationException("Seed layout is empty.");
    }
}
