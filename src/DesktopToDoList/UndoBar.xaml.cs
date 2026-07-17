using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DesktopToDoList.Core.Model;

namespace DesktopToDoList;

/// <summary>
/// 「已删除 [撤销]」提示条（T7）。删除后调用 <see cref="Show"/> 弹出，数秒计时器到点
/// 自动隐藏（超时纯 UI 职责：仅丢弃对被删条目的引用、隐藏自身，不碰服务层——删除早已落盘）。
/// 撤销窗口内再次删除会覆盖为最新一条（旧引用被丢弃，符合「撤销针对最近一次删除」直觉）。
/// 主挂件与归档窗口共用此控件，避免两处各抄一遍计时器逻辑。
/// </summary>
public partial class UndoBar : UserControl
{
    /// <summary>撤销倒计时时长（秒）。给足手滑误删的反应时间。</summary>
    private static readonly TimeSpan UndoWindow = TimeSpan.FromSeconds(5);

    private readonly DispatcherTimer _timer;

    /// <summary>当前可撤销的被删条目；null = 无（提示条已隐藏或已撤销/超时）。</summary>
    private Item? _pending;

    /// <summary>点「撤销」时触发，携带待恢复的条目。宿主窗口订阅它调用 ViewModel.UndoDelete。</summary>
    public event Action<Item>? UndoRequested;

    public UndoBar()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = UndoWindow };
        _timer.Tick += (_, _) => Dismiss();
        // 控件卸载（如归档窗关闭）时停表，免得计时器在已卸载控件上空跑一轮。
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>弹出提示条，开始倒计时。<paramref name="deleted"/> 为刚被删、可撤销的条目。</summary>
    public void Show(Item deleted)
    {
        _pending = deleted;
        Visibility = Visibility.Visible;
        // 重启计时器：连续删除时以最新一次为准，倒计时重新计。
        _timer.Stop();
        _timer.Start();
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        var item = _pending;
        Dismiss();
        if (item is not null)
        {
            UndoRequested?.Invoke(item);
        }
    }

    /// <summary>隐藏提示条、停表、丢弃待撤销引用（撤销机会到此结束）。</summary>
    private void Dismiss()
    {
        _timer.Stop();
        _pending = null;
        Visibility = Visibility.Collapsed;
    }
}
