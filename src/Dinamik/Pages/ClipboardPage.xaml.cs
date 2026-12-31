using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Dinamik.Pages;

/// <summary>What was copied, newest first. Clicking an item copies it again.</summary>
public sealed partial class ClipboardPage : UserControl, IIslandPage
{
    const int PreviewLength = 160;
    ClipboardHistory? _history;
    ClipItem? _copied;
    bool _shown;

    public string Id => "Clipboard";
    public string Title => Dinamik.Text.Clipboard;
    public string Glyph => "\uE77F";
    public bool Available => Settings.Current.Clipboard;
    public (double W, double H) Size => (380, 236);

    public ClipboardPage() => InitializeComponent();

    internal void Attach(ClipboardHistory history)
    {
        _history = history;
        history.Changed += () => { if (_shown) Fill(); };
    }

    /// <summary>Rows exist only while the page is open, so copying costs nothing the rest of the time.</summary>
    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        _copied = null;
        if (shown) Fill();
    }

    void Fill()
    {
        if (_history is null) return;
        Heading.Text = Dinamik.Text.Clipboard;
        ClearButton.Content = Dinamik.Text.Clear;
        Empty.Text = Dinamik.Text.ClipboardEmpty;
        bool any = _history.Items.Count > 0;
        Empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        ClearButton.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        List.Children.Clear();
        foreach (var item in _history.Items) List.Children.Add(Row(item));
    }

    Grid Row(ClipItem item)
    {
        string preview = item.Text.Length > PreviewLength ? item.Text[..PreviewLength] : item.Text;
        preview = string.Join(' ', preview.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        var content = new Grid { ColumnSpacing = 12 };
        content.ColumnDefinitions.Add(new() { Width = new GridLength(32) });
        content.ColumnDefinitions.Add(new());
        var picture = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 58, 58, 60)) };
        if (item == _copied) picture.Child = IconOf("\uE73E");
        else if (item.IsImage) _ = LoadAsync(picture, item);
        else picture.Child = IconOf(item.IsFiles ? "\uE8A5" : "\uE8D2");
        var text = new TextBlock { Text = item == _copied ? Dinamik.Text.Copied : item.IsImage ? $"{Dinamik.Text.Image}  {preview}" : preview, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(text, 1);
        content.Children.Add(picture);
        content.Children.Add(text);

        var copy = new Button
        {
            Content = content, Height = 46, Padding = new Thickness(8, 0, 40, 0), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(0), IsTabStop = false,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(copy, $"{Dinamik.Text.Copy}: {(preview.Length > 0 ? preview : Dinamik.Text.Image)}");
        copy.Click += (_, _) =>
        {
            var before = _copied;
            _copied = item; // set first: copying refreshes the list
            if (!_history!.Copy(item)) _copied = before;
        };
        var remove = new Button
        {
            Content = new FontIcon { Glyph = "\uE711", FontSize = 11 }, Width = 32, Height = 32, Padding = new Thickness(0), Margin = new Thickness(0, 0, 6, 0), CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new Thickness(0), Opacity = 0.7, IsTabStop = false, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(remove, Dinamik.Text.Remove);
        remove.Click += (_, _) => _history!.Remove(item);
        return new Grid { Children = { copy, remove } };
    }

    static FontIcon IconOf(string glyph) => new() { Glyph = glyph, FontSize = 15 };

    static async Task LoadAsync(Border target, ClipItem item)
    {
        try
        {
            var image = new BitmapImage { DecodePixelHeight = 64 };
            using var stream = await ClipboardHistory.AsBmpAsync(item);
            await image.SetSourceAsync(stream);
            target.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
        }
        catch (Exception e) { Log.Write(e); target.Child = IconOf("\uEB9F"); }
    }

    void OnClear(object sender, RoutedEventArgs e) => _history?.Clear();
}
