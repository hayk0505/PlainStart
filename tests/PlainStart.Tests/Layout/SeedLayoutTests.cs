using PlainStart.Core.Layout;

namespace PlainStart.Tests.Layout;

public class SeedLayoutTests
{
    [Fact]
    public void Seed_is_one_Essentials_group_with_Calculator()
    {
        var d = SeedLayout.Create();
        var group = Assert.Single(d.Groups);
        Assert.Equal(("essentials", "Essentials", 0, 0, 0), (group.Id, group.Name, group.Page, group.Column, group.Order));
        Assert.Equal(new[] { "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" }, group.Tiles);
        Assert.Empty(d.TileSizes);
    }

    [Fact]
    public void Seed_returns_independent_copies()
    {
        var a = SeedLayout.Create();
        a.Groups.Clear();
        Assert.Single(SeedLayout.Create().Groups);
    }
}
