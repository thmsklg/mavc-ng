using System.Runtime.InteropServices;

namespace MavcNg.Tests.App;

/// <summary>
/// Keeps the windows of this thread from taking the keyboard focus, so someone can go on typing while the tests run.
/// Windows asks a hook before it activates a window, and this one says no.
/// </summary>
internal sealed class NoFocus : IDisposable
{
    private const int ComputerBasedTraining = 5;   // WH_CBT
    private const int Activate = 5;                // HCBT_ACTIVATE

    private readonly Hook _hook;   // kept, or it would be collected while Windows still calls it
    private readonly nint _handle;

    public NoFocus()
    {
        _hook = (code, w, l) => code == Activate ? 1 : CallNextHookEx(0, code, w, l);
        _handle = SetWindowsHookEx(ComputerBasedTraining, _hook, 0, GetCurrentThreadId());
    }

    public void Dispose() => UnhookWindowsHookEx(_handle);

    private delegate nint Hook(int code, nint w, nint l);

    [DllImport("user32.dll")] private static extern nint SetWindowsHookEx(int kind, Hook hook, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint handle);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint handle, int code, nint w, nint l);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
}
