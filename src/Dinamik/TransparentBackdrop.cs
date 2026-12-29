using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Dinamik;

/// <summary>Makes everything the window does not draw fully see-through.</summary>
sealed partial class TransparentBackdrop : SystemBackdrop
{
    static Windows.UI.Composition.Compositor? _compositor;
    static Windows.System.DispatcherQueueController? _queue;

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnTargetConnected(target, root);
        if (Windows.System.DispatcherQueue.GetForCurrentThread() is null)
            _queue = CreateQueue();
        _compositor ??= new Windows.UI.Composition.Compositor();
        target.SystemBackdrop = _compositor.CreateColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        base.OnTargetDisconnected(target);
        target.SystemBackdrop = null;
    }

    static Windows.System.DispatcherQueueController CreateQueue()
    {
        var options = new QueueOptions { Size = System.Runtime.InteropServices.Marshal.SizeOf<QueueOptions>(), ThreadType = 2, ApartmentType = 0 };
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out var ptr));
        return Windows.System.DispatcherQueueController.FromAbi(ptr);
    }

    struct QueueOptions { public int Size, ThreadType, ApartmentType; }

    [System.Runtime.InteropServices.DllImport("CoreMessaging")]
    static extern int CreateDispatcherQueueController(QueueOptions options, out nint controller);
}
