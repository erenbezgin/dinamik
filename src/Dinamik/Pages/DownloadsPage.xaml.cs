using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik.Pages;

public sealed partial class DownloadsPage : UserControl, IIslandPage
{
    public const int RowHeight = 48;
    static readonly SolidColorBrush Dim = new(Windows.UI.Color.FromArgb(160, 255, 255, 255)), Blue = new(Windows.UI.Color.FromArgb(255, 10, 132, 255)), Dark = new(Windows.UI.Color.FromArgb(255, 44, 44, 46));

    readonly List<(Border Badge, TextBlock Name, TextBlock State)> _rows = [];
    DownloadService? _downloads;
    bool _shown;

    public string Id => "Downloads";
    public string Title => Dinamik.Text.Downloads;
    public string Glyph => "\uE896";
    public bool Available => _downloads?.Items.Count > 0;
    public (double W, double H) Size => (360, 58 + RowHeight * Math.Clamp(_downloads?.Items.Count ?? 1, 1, 3));

    public DownloadsPage() => InitializeComponent();

    internal void Attach(DownloadService downloads)
    {
        _downloads = downloads;
        downloads.Changed += () => { if (_shown) Fill(); };
    }

    public void Show(bool shown)
    {
        _shown = shown;
        if (shown) Fill();
    }

    /// <summary>Runs every second, so rows are reused.</summary>
    void Fill()
    {
        var items = _downloads!.Items;
        while (_rows.Count < items.Count) AddRow();
        for (int i = 0; i < _rows.Count; i++)
        {
            ((FrameworkElement)List.Children[i]).Visibility = i < items.Count ? Visibility.Visible : Visibility.Collapsed;
            if (i >= items.Count) continue;
            var (badge, name, state) = _rows[i];
            var d = items[i];
            badge.Background = d.Speed > 0 ? Blue : Dark;
            name.Text = d.Name.Length > 0 ? d.Name : Dinamik.Text.Downloading;
            state.Text = $"{Dinamik.Text.Bytes(d.Size)} · {(d.Speed > 0 ? Dinamik.Text.Bytes((long)d.Speed) + Dinamik.Text.PerSecond : Dinamik.Text.Waiting)}";
        }
    }

    void AddRow()
    {
        var badge = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Child = new FontIcon { Glyph = "\uE896", FontSize = 15 } };
        var name = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
        var state = new TextBlock { FontSize = 11, Foreground = Dim };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, state } };
        Grid.SetColumn(text, 1);
        var row = new Grid { Height = RowHeight, ColumnSpacing = 12, Children = { badge, text } };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        List.Children.Add(row);
        _rows.Add((badge, name, state));
    }
}
