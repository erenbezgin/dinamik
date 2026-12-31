using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Dinamik.Pages;

/// <summary>One card for each extension that is turned on.</summary>
public sealed partial class ExtensionsPage : UserControl, IIslandPage
{
    const double CardHeight = 58, BarWidth = 290;
    readonly ExtensionService _extensions;
    bool _shown;

    public string Id => "Extensions";
    public string Title => Dinamik.Text.Extensions;
    public string Glyph => "\uEA86";
    public bool Available => _extensions.Active.Any();
    public (double W, double H) Size => (400, 50 + Math.Clamp(_extensions.Active.Count(), 1, 3) * (CardHeight + 4) + 6);

    internal ExtensionsPage(ExtensionService extensions)
    {
        InitializeComponent();
        _extensions = extensions;
        extensions.Changed += () => { if (_shown) Fill(); };
    }

    public void Show(bool shown)
    {
        if (shown == _shown) return;
        _shown = shown;
        if (shown) Fill();
    }

    void Fill()
    {
        List.Children.Clear();
        foreach (var e in _extensions.Active) List.Children.Add(Card(e));
    }

    static Button Card(Extension e)
    {
        string title = e.Output?.Title is { Length: > 0 } t ? t : e.Name;
        string note = e.Error ?? e.Output?.Text ?? Dinamik.Text.Loading;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1, Children = { new TextBlock { Text = title, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis } } };
        if (note.Length > 0) text.Children.Add(new TextBlock { Text = note, FontSize = 11, Opacity = 0.65, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap });
        if (e.Error is null && e.Output?.Progress is { } share && double.IsFinite(share))
            text.Children.Add(new Grid
            {
                Margin = new(0, 4, 0, 0), Width = BarWidth, HorizontalAlignment = HorizontalAlignment.Left,
                Children =
                {
                    new Border { Height = 4, CornerRadius = new(2), Background = new SolidColorBrush(Windows.UI.Color.FromArgb(56, 255, 255, 255)) },
                    new Border { Height = 4, CornerRadius = new(2), Background = new SolidColorBrush(Windows.UI.Color.FromArgb(230, 255, 255, 255)), Width = BarWidth * Math.Clamp(share, 0, 1), HorizontalAlignment = HorizontalAlignment.Left },
                },
            });
        var content = new Grid { ColumnSpacing = 14, Children = { new FontIcon { Glyph = e.Glyph, FontSize = 18 }, text } };
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new());
        Grid.SetColumn(text, 1);
        var card = new Button
        {
            Content = content, Height = CardHeight, Padding = new(14, 0, 14, 0), CornerRadius = new(14), BorderThickness = new(0), IsTabStop = false,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(card, $"{title}, {note}");
        card.Click += (_, _) =>
        {
            // Only the web: a link must not become a way to start something else.
            if (Uri.TryCreate(e.Output?.Link, UriKind.Absolute, out var link) && link.Scheme is ("https" or "http")) Shell.Open(link.AbsoluteUri);
        };
        return card;
    }
}
