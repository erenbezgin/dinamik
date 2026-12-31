using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace Dinamik.Pages;

/// <summary>Files dropped on the island. Drag one out, or all of them by the heading.</summary>
public sealed partial class TrayPage : UserControl, IIslandPage
{
    static readonly SolidColorBrush Tile = new(Windows.UI.Color.FromArgb(28, 255, 255, 255));
    readonly Dictionary<string, ImageSource> _pictures = [];
    readonly Tray _tray;
    readonly ClipboardHistory _clipboard;
    readonly nint _window;
    bool _shown, _sharing;

    public string Id => "Tray";
    public string Title => Dinamik.Text.Tray;
    public string Glyph => "\uE8B7";
    public bool Available => Settings.Current.Tray;
    public (double W, double H) Size => (380, 240);

    internal TrayPage(Tray tray, ClipboardHistory clipboard, nint window)
    {
        InitializeComponent();
        (_tray, _clipboard, _window) = (tray, clipboard, window);
        tray.Changed += () => { if (_shown) Fill(); };
        DragSource.Attach(AllHandle, window, () => [.. tray.Paths.Where(Tray.Exists)]);
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (shown) Fill(); else _pictures.Clear();
    }

    void Fill()
    {
        int count = _tray.Paths.Count;
        Heading.Text = count == 0 ? Title : Dinamik.Text.Files(count);
        EmptyText.Text = Dinamik.Text.TrayEmpty;
        Empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Actions.Visibility = Grip.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(CopyButton, Dinamik.Text.Copy);
        AutomationProperties.SetName(ShareButton, Dinamik.Text.Share);
        AutomationProperties.SetName(ClearButton, Dinamik.Text.Clear);
        List.Children.Clear();
        foreach (string path in _tray.Paths) List.Children.Add(TileFor(path));
    }

    Grid TileFor(string path)
    {
        bool exists = Tray.Exists(path);
        string name = System.IO.Path.GetFileName(path.TrimEnd('\\'));
        var picture = new Image { Width = 44, Height = 44, Margin = new Thickness(0, 9, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        var text = new TextBlock { Text = exists ? name : Dinamik.Text.Missing, FontSize = 11, LineHeight = 13, MaxLines = 2, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, Margin = new Thickness(5, 57, 5, 0) };
        var remove = new Button
        {
            Content = new FontIcon { Glyph = "\uE711", FontSize = 9 }, Width = 22, Height = 22, Padding = new Thickness(0), CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 3, 0), IsTabStop = false,
        };
        AutomationProperties.SetName(remove, $"{Dinamik.Text.Remove}: {name}");
        remove.Click += (_, _) => _tray.Remove(path);
        var tile = new Grid { Width = 84, Height = 90, CornerRadius = new CornerRadius(14), Background = Tile, Opacity = exists ? 1 : 0.5, Children = { picture, text, remove } };
        tile.DoubleTapped += (_, _) => Shell.Open(path);
        if (exists) DragSource.Attach(tile, _window, () => [path]);
        if (exists) _ = LoadAsync(picture, path);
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

    void OnCopy(object sender, RoutedEventArgs e) => _clipboard.Copy(Tray.ToClip([.. _tray.Paths.Where(Tray.Exists)]));
    void OnClear(object sender, RoutedEventArgs e) => _tray.Clear();

    void OnShare(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_sharing)
            {
                _sharing = true;
                DataTransferManagerInterop.GetForWindow(_window).DataRequested += async (_, a) =>
                {
                    var deferral = a.Request.GetDeferral();
                    try
                    {
                        a.Request.Data.Properties.Title = Dinamik.Text.Files(_tray.Paths.Count);
                        a.Request.Data.SetStorageItems(await Tray.ItemsAsync([.. _tray.Paths]));
                    }
                    catch (Exception error) { Log.Write(error); }
                    finally { deferral.Complete(); }
                };
            }
            Native.SetForegroundWindow(_window); // Windows only opens the share window for the active one
            DataTransferManagerInterop.ShowShareUIForWindow(_window);
        }
        catch (Exception error) { Log.Write(error); }
    }
}
