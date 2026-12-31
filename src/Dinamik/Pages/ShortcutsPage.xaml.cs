using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik.Pages;

/// <summary>Programs, folders and files one click away.</summary>
public sealed partial class ShortcutsPage : UserControl, IIslandPage
{
    readonly Dictionary<string, ImageSource> _pictures = [];
    readonly nint _window;
    bool _shown;

    public string Id => "Shortcuts";
    public string Title => Dinamik.Text.Shortcuts;
    public string Glyph => "\uE71D";
    public bool Available => Settings.Current.Shortcuts;
    public (double W, double H) Size => (400, List.Children.Count > 5 ? 226 : 144);

    public ShortcutsPage(nint window)
    {
        InitializeComponent();
        _window = window;
        Fill();
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (shown) Fill();
    }

    /// <summary>The island follows its size, so it has to look again.</summary>
    public event Action? Resized;

    internal void Add(IEnumerable<string> paths)
    {
        var added = paths.Where(p => !Settings.Current.ShortcutPaths.Contains(p, StringComparer.OrdinalIgnoreCase)).ToList();
        if (added.Count > 0) Settings.Update(s => s.ShortcutPaths.AddRange(added));
        Fill();
        Resized?.Invoke();
    }

    void Fill()
    {
        var paths = Settings.Current.ShortcutPaths;
        EmptyText.Text = Dinamik.Text.ShortcutsEmpty;
        EmptyText.Visibility = paths.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        List.Children.Clear();
        foreach (string path in paths) List.Children.Add(TileFor(path));
        var add = Tile(Dinamik.Text.Add, new FontIcon { Glyph = "\uE710", FontSize = 18, Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(160, 255, 255, 255)) });
        add.Click += OnAdd;
        List.Children.Add(add);
    }

    static Button Tile(string name, FrameworkElement picture)
    {
        picture.Height = 36;
        var text = new TextBlock { Text = name, FontSize = 11, LineHeight = 13, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center };
        var tile = new Button
        {
            Width = 70, Height = 78, Padding = new(3, 6, 3, 2), CornerRadius = new(14), BorderThickness = new(0), IsTabStop = false, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(28, 255, 255, 255)),
            Content = new StackPanel { Spacing = 7, Children = { picture, text } },
        };
        AutomationProperties.SetName(tile, name);
        return tile;
    }

    Grid TileFor(string path)
    {
        bool exists = Tray.Exists(path);
        string name = Path.GetFileName(path.TrimEnd('\\'));
        if (Path.GetExtension(name).ToLowerInvariant() is ".lnk" or ".exe" or ".url") name = Path.GetFileNameWithoutExtension(name);
        var picture = new Image { Width = 36 };
        var open = Tile(name, picture);
        open.Opacity = exists ? 1 : 0.5;
        open.Click += (_, _) => { if (exists) Shell.Open(path); };
        if (exists) _ = LoadAsync(picture, path);
        var remove = new Button
        {
            Content = new FontIcon { Glyph = "\uE711", FontSize = 8 }, Width = 20, Height = 20, Padding = new(0), CornerRadius = new(10), BorderThickness = new(0), IsTabStop = false, Opacity = 0,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 2, 6, 0),
        };
        AutomationProperties.SetName(remove, $"{Dinamik.Text.Remove}: {name}");
        remove.Click += (_, _) =>
        {
            Settings.Update(s => s.ShortcutPaths.Remove(path));
            Fill();
            Resized?.Invoke();
        };
        var tile = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { open, remove } };
        tile.PointerEntered += (_, _) => remove.Opacity = 1;
        tile.PointerExited += (_, _) => remove.Opacity = 0;
        return tile;
    }

    async Task LoadAsync(Image target, string path)
    {
        if (!_pictures.TryGetValue(path, out var image))
        {
            if (await Shell.PictureAsync(path, 96) is not { } loaded) return;
            _pictures[path] = image = loaded;
        }
        target.Source = image;
    }

    async void OnAdd(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker { SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Desktop };
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _window);
            Add((await picker.PickMultipleFilesAsync()).Select(f => f.Path).Where(p => p.Length > 0));
        }
        catch (Exception error) { Log.Write(error); }
    }
}
