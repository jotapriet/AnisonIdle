using System.Runtime.InteropServices;

namespace AnimeScreenSaver;
internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size; public uint Time; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput input);
    public static uint InputTick { get { var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() }; return GetLastInputInfo(ref input) ? input.Time : unchecked((uint)Environment.TickCount); } }
    public static TimeSpan Idle => TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - InputTick));
}

