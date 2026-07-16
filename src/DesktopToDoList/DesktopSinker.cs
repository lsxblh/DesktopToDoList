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

    private const uint SwpNoMove = 0x0002;

    private const uint SwpNoSize = 0x0001;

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

        // 启动时显式沉底一次：钩子只在后续消息里纠正 Z 序，首帧需主动压底，
        // 否则窗口以默认层级出现、要等第一条带 Z 序变化的消息才沉下去。
        SetWindowPos(windowHandle, HwndBottom, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmWindowPosChanging)
        {
            var pos = Marshal.PtrToStructure<WindowPos>(lParam);

            // 纯移动/尺寸变更（系统带了 SWP_NOZORDER，不改层级）无需重排——拖动时系统会连发
            // 大量这类消息，若每条都强制重排 Z 序会导致挂件与其后桌面反复重绘、拖动闪烁。
            // 只在系统真要改动 Z 序（激活/点击抬升，此时不带 NOZORDER）时才压回最底层。
            var zOrderUnchanged = (pos.flags & SwpNoZOrder) != 0;
            if (!zOrderUnchanged)
            {
                pos.hwndInsertAfter = HwndBottom;
                pos.flags |= SwpNoActivate;
                Marshal.StructureToPtr(pos, lParam, fDeleteOld: false);
            }
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}
