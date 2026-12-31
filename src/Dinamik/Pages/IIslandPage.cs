namespace Dinamik.Pages;

/// <summary>A page of the open island. Its tab, size and place are looked after by <see cref="IslandWindow"/>.</summary>
interface IIslandPage
{
    /// <summary>Never shown; names the page in code.</summary>
    string Id { get; }
    string Title { get; }
    string Glyph { get; }
    /// <summary>Whether it has a tab right now.</summary>
    bool Available { get; }
    /// <summary>Of the whole island, tab strip included.</summary>
    (double W, double H) Size { get; }
    /// <summary>Called when it opens and closes; pages do no work in between.</summary>
    void Show(bool shown);
}
