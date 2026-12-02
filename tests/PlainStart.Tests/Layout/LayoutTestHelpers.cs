using PlainStart.Core.Layout;

namespace PlainStart.Tests.Layout;

static class LayoutTestHelpers
{
    /// <summary>Builds a document from (id, column, order, "comma,separated,tiles"); Name = id.</summary>
    public static LayoutDocument Doc(params (string id, int column, int order, string tiles)[] groups) => new()
    {
        Groups = groups.Select(g => new GroupModel
        {
            Id = g.id,
            Name = g.id,
            Column = g.column,
            Order = g.order,
            Tiles = g.tiles.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
        }).ToList(),
    };

    /// <summary>
    /// Seven groups over three stored columns, for tests that need a full layout (the shape of the
    /// layout PlainStart was first built for, with neutral apps; the shipped default is just Essentials).
    /// </summary>
    public static LayoutDocument Sample()
    {
        var d = Doc(
            ("system", 0, 0, @"%APPDATA%\Microsoft\Windows\Start Menu\Programs\This PC.lnk,windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel,Microsoft.WindowsStore_8wekyb3d8bbwe!App,builtin:windows-start,%APPDATA%\Microsoft\Windows\Start Menu\Programs\File Explorer.lnk"),
            ("communication", 0, 1, "Contoso.Chat!App,Contoso.Mail!App,Contoso.Call!App,Contoso.Talk!App"),
            ("media", 0, 2, "Contoso.Music!App,Microsoft.Windows.Photos_8wekyb3d8bbwe!App"),
            ("misc", 0, 3, "Microsoft.WindowsScan_8wekyb3d8bbwe!App,Microsoft.WindowsCalculator_8wekyb3d8bbwe!App,Microsoft.Paint_8wekyb3d8bbwe!App,Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"),
            ("browsers", 1, 0, @"Contoso.Browser!App,%ALLUSERSPROFILE%\Microsoft\Windows\Start Menu\Programs\Microsoft Edge.lnk,Contoso.Web!App"),
            ("dev", 1, 1, "Contoso.Code!App,Microsoft.ScreenSketch_8wekyb3d8bbwe!App,Microsoft.WindowsTerminal_8wekyb3d8bbwe!App"),
            ("ai", 2, 0, "Contoso.Assistant!App,Contoso.Helper!App"));
        foreach (var g in d.Groups)
            g.Name = g.Id switch { "ai" => "AI", var id => char.ToUpperInvariant(id[0]) + id[1..] };
        return d;
    }

    public static string[] Names(IReadOnlyList<IReadOnlyList<GroupModel>> columns) =>
        columns.Select(c => string.Join(",", c.Select(g => g.Name))).ToArray();

    public static string Tiles(LayoutDocument d, string groupId) =>
        string.Join(",", d.Groups.Single(g => g.Id == groupId).Tiles);
}
