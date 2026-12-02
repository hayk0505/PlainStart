using PlainStart.Core.Storage;
using PlainStart.Core.Usage;

namespace PlainStart.Tests.Usage;

public class UsageDataJsonTests
{
    [Fact]
    public void Keys_stay_case_insensitive_after_loading()
    {
        var path = Path.Combine(Path.GetTempPath(), "plainstart-tests", Guid.NewGuid().ToString("N"), "usage.json");
        var d = new UsageData();
        d.Apps["Microsoft.Paint_8wekyb3d8bbwe!App"] = new AppUsage { Score = 3 };
        JsonStore.Save(path, d);

        var loaded = JsonStore.LoadOrDefault(path, () => new UsageData());

        Assert.True(loaded.Apps.ContainsKey("microsoft.paint_8wekyb3d8bbwe!app"));
    }
}
