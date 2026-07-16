using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DesktopToDoList;

/// <summary>
/// 让挂件表现为桌面小组件：始终沉在所有窗口最底层，工作时被其他窗口自然盖住、不打扰，
/// 回到桌面即可见、可交互（见 ADR-0001）。
/// 手法：拦截 WM_WINDOWPOSCHANGING，每次窗口位置/层级变化时强制置于 HWND_BOTTOM。
/// 不使用 SetParent（那会让窗口沦为子窗口、丢失键盘焦点与拖动能力，实测不可交互），
/// 也不使用 Topmost（ADR-0001 明确不置顶）。这是可稳定交互的桌面挂件形态。
/// </summary>
internal static class DesktopSinker
{
    private static readonly IntPtr HwndBottom = new(1);

    private const uint SwpNoActivate = 0x0010;

    private const uint SwpNoZOrder = 0x0004;

    private const int WmWindowPosChanging = 0x0046;

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public IntPtr hwnd;
        public IntPtr hwndInsertAfter;
        public int x;
        public int y;
        public int cx;
        public int cy;
        public uint flags;
    }

    /// <summary>
    /// 给窗口挂上"沉底"钩子。调用后窗口每次层级变动都会被压回最底层。
    /// 需在窗口 SourceInitialized 之后调用（此时 HwndSource 已就绪）。
    /// </summary>
    public static void Sink(IntPtr windowHandle)
    {
        var source = HwndSource.FromHwnd(windowHandle);
        source?.AddHook(WndProc);
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmWindowPosChanging)
        {
            var pos = Marshal.PtrToStructure<WindowPos>(lParam);
            // 强制插到最底层，不激活；保留系统给出的移动/尺寸。
            // 必须清掉 SWP_NOZORDER：若系统在本次消息里带了它，hwndInsertAfter 会被忽略、
            // 沉底静默失效（WPF 纯移动/尺寸变更常只带 NOZORDER），故每次都强制重排到底。
            pos.hwndInsertAfter = HwndBottom;
            pos.flags = (pos.flags | SwpNoActivate) & ~SwpNoZOrder;
            Marshal.StructureToPtr(pos, lParam, fDeleteOld: false);
        }

        return IntPtr.Zero;
    }
}
