using System.Globalization;
using System.Windows.Media;
using DockSprig.Services;

namespace DockSprig.Models;

/// <summary>启动台 / 文件夹里的一个应用条目。图标和底板画刷在后台线程提前 Freeze 好，可以直接跨线程用。</summary>
public sealed class LaunchpadItem
{
    public required string Name { get; init; }

    /// <summary>.lnk / .exe / 文件路径，点击时交给 Shell 启动。</summary>
    public required string Target { get; init; }

    public ImageSource? Icon { get; init; }

    public IconLayout Layout { get; init; } = IconLayout.Fill;

    public Brush? PlateBrush { get; init; }

    public string Initial { get; init; } = "?";

    public bool Fill => Layout == IconLayout.Fill;

    public bool Inset => Layout == IconLayout.Inset;

    /// <summary>搜索用的归一化文本（小写）。</summary>
    public string SearchKey => Name.ToLowerInvariant();

    public static LaunchpadItem Create(string name, string target, ImageSource? icon)
    {
        var layout = IconLayout.Fill;
        Brush? plateBrush = null;

        if (icon is not null)
        {
            var (analyzed, plateColor) = IconAnalyzer.Analyze(icon);
            layout = analyzed;
            if (plateColor.A > 0)
            {
                var brush = new SolidColorBrush(plateColor);
                brush.Freeze();
                plateBrush = brush;
            }
        }

        return new LaunchpadItem
        {
            Name = name,
            Target = target,
            Icon = icon,
            Layout = layout,
            PlateBrush = plateBrush,
            Initial = GetInitial(name)
        };
    }

    public static LaunchpadItem FromDockItem(DockItem child) => new()
    {
        Name = child.Name,
        Target = child.ShortcutPath,
        Icon = child.Icon,
        Layout = child.Layout,
        PlateBrush = child.PlateBrush,
        Initial = child.Initial
    };

    private static string GetInitial(string name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return "?";
        return StringInfo.GetNextTextElement(trimmed).ToUpperInvariant();
    }
}

/// <summary>底部的分页圆点。</summary>
public sealed class LaunchpadPageDot
{
    public int Index { get; init; }

    public bool IsCurrent { get; init; }
}
