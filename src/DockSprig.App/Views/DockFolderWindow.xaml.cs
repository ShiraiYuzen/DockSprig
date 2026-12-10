using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DockSprig.Models;
using DockSprig.Services;
using DockSprig.ViewModels;

namespace DockSprig.Views;

/// <summary>
/// Dock 上的文件夹弹层：紧贴对应文件夹图标上方（或停靠边内侧）弹出的紧凑玻璃卡片，
/// 支持 4 列图标网格、圆角磁贴、搜索、拖入添加、点击外部或 Esc 自动收起。
/// </summary>
public partial class DockFolderWindow : Window
{
    private const double AnchorGap = 10;
    private const double ScreenMargin = 8;

    private readonly DockViewModel _vm;
    private readonly DockItem _folder;
    private readonly Rect _anchorRect;
    private readonly DockEdge _edge;

    private readonly List<LaunchpadItem> _all = new();
    private readonly ObservableCollection<LaunchpadItem> _visible = new();

    private bool _menuOpen;
    private bool _closing;

    public DockFolderWindow(
        DockViewModel vm,
        DockItem folder,
        Rect anchorRect = default,
        DockEdge edge = DockEdge.Bottom)
    {
        _vm = vm;
        _folder = folder;
        _anchorRect = anchorRect;
        _edge = edge;

        InitializeComponent();
        ItemGrid.ItemsSource = _visible;

        TitleText.Text = folder.Name;

        Loaded += OnLoaded;
        SizeChanged += (_, _) => PositionNearAnchor();
        PreviewKeyDown += OnKeyDown;
        Deactivated += (_, _) =>
        {
            if (!_menuOpen) CloseSafely();
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Reload();
        PositionNearAnchor();

        Activate();
        SearchBox.Focus();
    }

    /// <summary>贴着触发它的 Dock 图标（或玻璃条）定位，不跑出当前工作区。</summary>
    private void PositionNearAnchor()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        var wa = SystemParameters.WorkArea;
        double left;
        double top;

        if (_anchorRect.IsEmpty)
        {
            left = wa.Left + (wa.Width - ActualWidth) / 2;
            top = _edge switch
            {
                DockEdge.Top => wa.Top + 88,
                _ => wa.Bottom - ActualHeight - 96
            };
        }
        else
        {
            switch (_edge)
            {
                case DockEdge.Top:
                    left = _anchorRect.Left + (_anchorRect.Width - ActualWidth) / 2;
                    top = _anchorRect.Bottom + AnchorGap;
                    break;
                case DockEdge.Left:
                    left = _anchorRect.Right + AnchorGap;
                    top = _anchorRect.Top + (_anchorRect.Height - ActualHeight) / 2;
                    break;
                case DockEdge.Right:
                    left = _anchorRect.Left - ActualWidth - AnchorGap;
                    top = _anchorRect.Top + (_anchorRect.Height - ActualHeight) / 2;
                    break;
                default:
                    left = _anchorRect.Left + (_anchorRect.Width - ActualWidth) / 2;
                    top = _anchorRect.Top - ActualHeight - AnchorGap;
                    break;
            }
        }

        var maxLeft = Math.Max(wa.Left + ScreenMargin, wa.Right - ActualWidth - ScreenMargin);
        var maxTop = Math.Max(wa.Top + ScreenMargin, wa.Bottom - ActualHeight - ScreenMargin);

        Left = NetFxShims.Clamp(left, wa.Left + ScreenMargin, maxLeft);
        Top = NetFxShims.Clamp(top, wa.Top + ScreenMargin, maxTop);
    }

    /// <summary>从文件夹配置重新读一遍内容。</summary>
    private void Reload()
    {
        _all.Clear();

        foreach (var child in _folder.Children)
        {
            if (string.IsNullOrWhiteSpace(child.ShortcutPath)) continue;
            _all.Add(LaunchpadItem.FromDockItem(child));
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var raw = SearchBox.Text;
        var keyword = raw.Trim();

        _visible.Clear();

        foreach (var item in _all)
        {
            if (keyword.Length > 0
                && !item.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _visible.Add(item);
        }

        var emptyInput = raw.Length == 0;
        SearchPlaceholder.Visibility = emptyInput ? Visibility.Visible : Visibility.Collapsed;
        ClearSearchButton.Visibility = emptyInput ? Visibility.Collapsed : Visibility.Visible;

        CountText.Text = _all.Count == 0
            ? "空文件夹"
            : $"{_all.Count} 个项目";

        EmptyHint.Visibility = _all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoResultHint.Visibility = _all.Count > 0 && _visible.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        SearchBox.Focus();
    }

    // ---------------- 交互 ----------------

    private void OnEntryClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LaunchpadItem item }) return;

        Launch(item.Target);
    }

    private void Launch(string? target)
    {
        if (string.IsNullOrWhiteSpace(target)) return;

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[DockSprig] 文件夹启动失败 {target}: {ex.Message}");
        }

        CloseSafely();
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => CloseSafely();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) CloseSafely();
    }

    private void CloseSafely()
    {
        if (_closing) return;
        _closing = true;

        try
        {
            Close();
        }
        catch (InvalidOperationException)
        {
            // 正在关闭中，忽略
        }
    }

    // ---------------- 右键菜单 ----------------

    private void OnContextMenuOpened(object sender, RoutedEventArgs e) => _menuOpen = true;

    private void OnContextMenuClosed(object sender, RoutedEventArgs e) => _menuOpen = false;

    private void OnMenuOpenEntry(object sender, RoutedEventArgs e)
    {
        if (ResolveEntry(sender) is { } entry) Launch(entry.Target);
    }

    private void OnMenuRemoveEntry(object sender, RoutedEventArgs e)
    {
        if (ResolveEntry(sender) is not { } entry) return;

        _vm.RemoveFromFolder(_folder, entry.Target);

        // 只改本地列表：_folder.Children 是打开窗口那一刻的快照，重读它反而会把刚删的项又捞回来。
        // Dock 上的图标在窗口关闭时统一重建。
        _all.RemoveAll(i => string.Equals(i.Target, entry.Target, StringComparison.OrdinalIgnoreCase));
        ApplyFilter();
    }

    /// <summary>ContextMenu 不在可视树里，DataContext 未必能拿到，从 PlacementTarget 上取。</summary>
    private static LaunchpadItem? ResolveEntry(object sender)
    {
        if (sender is not MenuItem menuItem) return null;
        if (menuItem.DataContext is LaunchpadItem direct) return direct;

        if (menuItem.Parent is ContextMenu { PlacementTarget: FrameworkElement target }
            && target.DataContext is LaunchpadItem fromTarget)
        {
            return fromTarget;
        }

        return null;
    }

    // ---------------- 拖文件进来 ----------------

    private void OnDragOverFiles(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;

        e.Handled = true;
    }

    private void OnDropFiles(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;

        var added = false;

        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            if (!_vm.AddToFolder(_folder, file)) continue;

            // 同样只往本地列表里补，不重读 _folder.Children（那是旧快照，读回来新项就没了）
            _all.Add(LaunchpadItem.Create(
                Path.GetFileNameWithoutExtension(file),
                file,
                IconExtractor.FromShortcut(file)));

            added = true;
        }

        if (added) ApplyFilter();

        e.Handled = true;
    }
}
