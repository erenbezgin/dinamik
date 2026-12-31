using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Dinamik.Pages;

/// <summary>Liked songs; clicking one looks it up where it was played.</summary>
public sealed partial class FavoritesPage : UserControl, IIslandPage
{
    readonly Favorites _favorites;
    bool _shown;

    public string Id => "Favorites";
    public string Title => Dinamik.Text.Favorites;
    public string Glyph => "\uEB52";
    public bool Available => _favorites.Items.Count > 0;
    public (double W, double H) Size => (380, 236);

    internal FavoritesPage(Favorites favorites)
    {
        InitializeComponent();
        _favorites = favorites;
        favorites.Changed += () => { if (_shown) Fill(); };
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (shown) Fill(); else List.Children.Clear();
    }

    void Fill()
    {
        Heading.Text = Title;
        List.Children.Clear();
        foreach (var item in _favorites.Items) List.Children.Add(Row(item));
    }

    Grid Row(Favorite item)
    {
        var picture = new Border { Width = 34, Height = 34, CornerRadius = new(8), Background = new SolidColorBrush(Windows.UI.Color.FromArgb(56, 255, 255, 255)), Child = new FontIcon { Glyph = "\uE8D6", FontSize = 14 } };
        if (item.Cover is not null && File.Exists(item.Cover))
        {
            picture.Background = new ImageBrush { Stretch = Stretch.UniformToFill, ImageSource = new BitmapImage(new Uri(item.Cover)) { DecodePixelWidth = 68 } };
            picture.Child = null;
        }
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = item.Title, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis } } };
        if (item.Artist.Length > 0) text.Children.Add(new TextBlock { Text = item.Artist, FontSize = 11, Opacity = 0.65, TextTrimming = TextTrimming.CharacterEllipsis });
        var content = new Grid { ColumnSpacing = 12, Children = { picture, text } };
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new());
        Grid.SetColumn(text, 1);
        var open = new Button
        {
            Content = content, Height = 48, Padding = new(7, 0, 44, 0), CornerRadius = new(14), BorderThickness = new(0), IsTabStop = false,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(open, $"{item.Title}, {item.Artist}");
        open.Click += (_, _) => Favorites.Open(item);
        var remove = new Button
        {
            Content = new FontIcon { Glyph = "\uEB52", FontSize = 13, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 69, 58)) }, Width = 34, Height = 34, Padding = new(0), Margin = new(0, 0, 6, 0), CornerRadius = new(17),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new(0), IsTabStop = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(remove, $"{Dinamik.Text.Remove}: {item.Title}");
        remove.Click += (_, _) => _favorites.Remove(item);
        return new Grid { Children = { open, remove } };
    }
}
