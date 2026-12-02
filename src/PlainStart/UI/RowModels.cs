using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using PlainStart.Core.Catalog;

namespace PlainStart.UI;

/// <summary>Rows of the middle column: section headers, apps and expandable folders.</summary>
public abstract class RowModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class HeaderRow(string text, bool isLetter) : RowModel
{
    public string Text { get; } = text;
    public Thickness Margin { get; } = isLetter ? new Thickness(14, 10, 0, 4) : new Thickness(14, 12, 0, 6);
}

public sealed class AppRow(AppEntry app, bool isNew, bool indented) : RowModel
{
    ImageSource? _icon;

    public AppEntry App { get; } = app;
    public string Name => App.DisplayName;
    public Visibility NewVisibility { get; } = isNew ? Visibility.Visible : Visibility.Collapsed;
    public Thickness Padding { get; } = new(indented ? 34 : 10, 0, 8, 0);

    public ImageSource? Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            Raise();
        }
    }
}

public sealed class FolderRow(FolderItem folder) : RowModel
{
    const string ChevronDown = "\uE70D";
    const string ChevronUp = "\uE70E";
    bool _expanded;

    public FolderItem Folder { get; } = folder;
    public string Name => Folder.Name;
    public string Chevron => _expanded ? ChevronUp : ChevronDown;

    public bool IsExpanded
    {
        get => _expanded;
        set
        {
            _expanded = value;
            Raise();
            Raise(nameof(Chevron));
        }
    }
}
