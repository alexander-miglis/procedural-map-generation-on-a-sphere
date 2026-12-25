using System.Runtime.InteropServices;

namespace PlanetGen.App;

/// <summary>
/// The moments at which the screen a window is on goes on to its next picture. Windows can also be asked to say when
/// it has put its windows together, but it does that for every screen: with two of them that do not run in step it
/// reports twice as often as either, and every other picture is made for nobody.
/// </summary>
internal sealed class ScreenBeat : IDisposable
{
    private IntPtr _screen;
    private uint _adapter, _source;
    private bool _open;

    /// <summary>Waits for the next such moment. False if there is no knowing, as over a remote connection.</summary>
    public bool Wait(IntPtr window)
    {
        IntPtr screen = MonitorFromWindow(window, 2 /* the nearest */);
        if (screen != _screen)
        {
            _screen = screen;
            Close();
            var named = new OpenAdapter { Name = Screen.FromHandle(window).DeviceName };
            if (D3DKMTOpenAdapterFromGdiDisplayName(ref named) == 0) (_adapter, _source, _open) = (named.Adapter, named.Source, true);
        }
        if (!_open) return false;
        var wait = new WaitForBlank { Adapter = _adapter, Source = _source };
        return D3DKMTWaitForVerticalBlankEvent(ref wait) == 0;
    }

    private void Close()
    {
        if (!_open) return;
        _open = false;
        D3DKMTCloseAdapter(ref _adapter);
    }

    public void Dispose() => Close();

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenAdapter
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        public uint Adapter;
        public uint LuidLow;
        public int LuidHigh;
        public uint Source;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaitForBlank
    {
        public uint Adapter, Device, Source;
    }

    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint otherwise);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref OpenAdapter it);
    [DllImport("gdi32.dll")] private static extern int D3DKMTWaitForVerticalBlankEvent(ref WaitForBlank it);
    [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref uint adapter);
}
