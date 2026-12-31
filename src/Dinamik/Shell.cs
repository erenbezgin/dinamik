using System.Diagnostics;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Dinamik;

/// <summary>Opening files, and their pictures as Explorer shows them.</summary>
static class Shell
{
    public static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) { Log.Write(e); }
    }

    public static void Explore(string arguments)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = false })?.Dispose(); }
        catch (Exception e) { Log.Write(e); }
    }

    public static async Task<BitmapImage?> PictureAsync(string path, uint size)
    {
        try
        {
            StorageItemThumbnail? found = Directory.Exists(path)
                ? await (await StorageFolder.GetFolderFromPathAsync(path)).GetThumbnailAsync(ThumbnailMode.SingleItem, size)
                : await (await StorageFile.GetFileFromPathAsync(path)).GetThumbnailAsync(ThumbnailMode.SingleItem, size);
            if (found is null) return null;
            using (found)
            {
                var image = new BitmapImage();
                await image.SetSourceAsync(found);
                return image;
            }
        }
        catch (Exception e) { Log.Write(e); return null; }
    }
}
