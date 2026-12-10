using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DockSprig.Core;
using DockSprig.Models;
using DockSprig.Services;

namespace DockSprig.Views;

/// <summary>
/// 顶部胶囊（灵动岛那种），两种形态：
///
/// - **时间**：屏幕上方正中间一小条玻璃，默认显示 HH:mm，可选显示日期与星期；单击弹出迷你月历。
/// - **正在播放**：系统里有媒体会话在跑（播放中或暂停）时，胶囊横向拉长，
///   露出「专辑封面 / 应用图标 + 曲名 / 歌手 + 上一首 / 播放暂停 / 下一首」，点左侧切回播放器。
/// </summary>
public partial class ClockPillWindow : Window
{
    private const double TopGap = 6;

    private const double ClockWidth = 84;
    private const double ClockHeight = 26;
    private const double ClockWithDateMinWidth = 164;

    private const double PlayerWidthDefault = 248;
    private const double PlayerHeightDefault = 30;

    private const double ShadowX = 20;
    private const double ShadowY = 16;

    private static readonly CultureInfo ZhCulture = CultureInfo.GetCultureInfo("zh-CN");

    /// <summary>胶囊圆角半径，始终取胶囊高度的一半（真正的胶囊形），XAML 里的玻璃层都绑它。</summary>
    public static readonly DependencyProperty PillCornerRadiusProperty =
        DependencyProperty.Register(nameof(PillCornerRadius), typeof(double), typeof(ClockPillWindow),
            new PropertyMetadata(13.0));

    public double PillCornerRadius
    {
        get => (double)GetValue(PillCornerRadiusProperty);
        set => SetValue(PillCornerRadiusProperty, value);
    }

    private readonly DispatcherTimer _clockTick = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromSeconds(1)
    };

    private readonly MediaSessionService _media;
    private readonly AppSettings _settings;

    private DispatcherTimer? _widthTween;
    private DispatcherTimer? _calendarWatch;
    private MediaSnapshot? _snapshot;
    private bool _showingPlayer;
    private DateTime _calendarMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    /// <summary>拖动灵动岛时记下的鼠标起点（屏幕绝对坐标，DIP）。</summary>
    private Point? _dragStart;
    private double _dragOriginLeft;
    private double _dragOriginTop;
    private bool _dragMoved;

    public ClockPillWindow(AppSettings settings, MediaSessionService media)
    {
        InitializeComponent();

        DataContext = settings;

        _media = media;
        _settings = settings;

        Loaded += OnLoaded;
        SizeChanged += (_, _) => PositionTopCenter();

        Closed += (_, _) =>
        {
            _clockTick.Stop();
            _widthTween?.Stop();
            CloseCalendar();
            _media.Changed -= OnMediaChanged;
            _settings.PropertyChanged -= OnSettingChanged;
        };

        _clockTick.Tick += (_, _) => RefreshClock();
        _media.Changed += OnMediaChanged;
        _settings.PropertyChanged += OnSettingChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NonActivatingWindow.Apply(this, clickThrough: ShouldClickThrough());

        ApplyCustomSize();
        RefreshClock();
        PositionTopCenter();
        ApplySnapshot(_media.Current);

        _clockTick.Start();

        if (!_settings.ShowIsland) Visibility = Visibility.Collapsed;
    }

    private bool ShouldClickThrough() =>
        _settings.IslandClickThrough && _settings.IslandFixed && !_showingPlayer;

    private double EffectiveTimeWidth() =>
        _settings.IslandShowDate
            ? Math.Max(_settings.IslandWidth, ClockWithDateMinWidth)
            : _settings.IslandWidth;

    /// <summary>把自定义宽高套到时间 / 播放两种形态上。</summary>
    private void ApplyCustomSize()
    {
        SetPillWidth(_showingPlayer ? _settings.IslandPlayerWidth : EffectiveTimeWidth());
        SetPillHeight(_showingPlayer ? _settings.IslandPlayerHeight : ClockHeight);
    }

    private void RefreshClock()
    {
        var now = DateTime.Now;
        ClockText.Text = _settings.IslandShowDate
            ? now.ToString("M月d日 ddd HH:mm", ZhCulture)
            : now.ToString("HH:mm");
    }

    private void PositionTopCenter()
    {
        if (ActualWidth <= 0) return;

        var wa = SystemParameters.WorkArea;

        Left = _settings.IslandX >= 0
            ? wa.Left + _settings.IslandX
            : wa.Left + (wa.Width - ActualWidth) / 2;

        Top = _settings.IslandY >= 0
            ? wa.Top + _settings.IslandY
            : wa.Top + TopGap;

        App.Trace($"时间胶囊：{Left:F0},{Top:F0} {ActualWidth:F0}×{ActualHeight:F0}" +
                  $"（Pill={Pill.ActualWidth:F0} 设定={Pill.Width:F0} 形态={(_showingPlayer ? "播放" : "时间")}）");
    }

    // ---------------- 正在播放 ----------------

    private void OnMediaChanged(MediaSnapshot? snapshot) =>
        Dispatcher.BeginInvoke(new Action(() => ApplySnapshot(snapshot)), DispatcherPriority.Background);

    private void ApplySnapshot(MediaSnapshot? snapshot)
    {
        _snapshot = snapshot;

        var hasTrack = snapshot is { Title.Length: > 0 };

        if (hasTrack) UpdatePlayer(snapshot!);

        if (hasTrack == _showingPlayer) return;

        _showingPlayer = hasTrack;
        if (hasTrack) EnterPlayer();
        else LeavePlayer();
    }

    private void UpdatePlayer(MediaSnapshot snapshot)
    {
        TrackTitle.Text = snapshot.Title;
        TrackArtist.Text = snapshot.Artist;
        TrackArtist.Visibility = string.IsNullOrWhiteSpace(snapshot.Artist)
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (snapshot.Thumbnail is not null)
        {
            AlbumArtBrush.ImageSource = snapshot.Thumbnail;
            AlbumArtRect.Visibility = Visibility.Visible;
            AppIcon.Source = null;
            AppIcon.Visibility = Visibility.Collapsed;
            AppIconFallback.Visibility = Visibility.Collapsed;
        }
        else if (snapshot.Icon is not null)
        {
            AlbumArtBrush.ImageSource = null;
            AlbumArtRect.Visibility = Visibility.Collapsed;
            AppIcon.Source = snapshot.Icon;
            AppIcon.Visibility = Visibility.Visible;
            AppIconFallback.Visibility = Visibility.Collapsed;
        }
        else
        {
            AlbumArtBrush.ImageSource = null;
            AlbumArtRect.Visibility = Visibility.Collapsed;
            AppIcon.Source = null;
            AppIcon.Visibility = Visibility.Collapsed;
            AppIconFallback.Visibility = Visibility.Visible;
        }

        SetPlayGlyph(snapshot.IsPlaying);

        PrevButton.IsEnabled = snapshot.CanPrevious;
        PlayPauseButton.IsEnabled = snapshot.CanPlayPause;
        NextButton.IsEnabled = snapshot.CanNext;
    }

    private void SetPlayGlyph(bool playing)
    {
        PauseGlyph.Visibility = playing ? Visibility.Visible : Visibility.Collapsed;
        PlayGlyph.Visibility = playing ? Visibility.Collapsed : Visibility.Visible;
        PlayPauseButton.ToolTip = playing ? "暂停" : "播放";
    }

    private void EnterPlayer()
    {
        CloseCalendar();

        PlayerState.BeginAnimation(OpacityProperty, null);
        PlayerState.Opacity = 0;
        PlayerState.Visibility = Visibility.Visible;
        ClockText.Visibility = Visibility.Collapsed;

        SetPillHeight(_settings.IslandPlayerHeight);

        NonActivatingWindow.SetClickThrough(this, false);

        TweenWidth(_settings.IslandPlayerWidth, () => FadeTo(PlayerState, 1, 120));
    }

    private void LeavePlayer()
    {
        FadeTo(PlayerState, 0, 110, () =>
        {
            PlayerState.Visibility = Visibility.Collapsed;
            ClockText.Visibility = Visibility.Visible;
            SetPillHeight(ClockHeight);

            NonActivatingWindow.SetClickThrough(this, ShouldClickThrough());

            RefreshClock();
            TweenWidth(EffectiveTimeWidth());
        });
    }

    private void TweenWidth(double target, Action? done = null)
    {
        _widthTween?.Stop();

        var from = Pill.Width;
        if (double.IsNaN(from) || from <= 0) from = target;

        if (Math.Abs(from - target) < 0.5)
        {
            SetPillWidth(target);
            done?.Invoke();
            return;
        }

        var started = NetFxShims.TickCount64;
        var timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(15)
        };

        timer.Tick += (_, _) =>
        {
            var t = NetFxShims.Clamp((NetFxShims.TickCount64 - started) / 190.0, 0, 1);
            var eased = 1 - Math.Pow(1 - t, 3);

            SetPillWidth(from + (target - from) * eased);

            if (t < 1) return;

            timer.Stop();
            SetPillWidth(target);
            done?.Invoke();
        };

        timer.Start();
        _widthTween = timer;
    }

    private void SetPillWidth(double width)
    {
        if (!_showingPlayer) width = EffectiveTimeWidth();

        Pill.Width = width;
        Width = width + ShadowX;
    }

    private void SetPillHeight(double height)
    {
        if (!_showingPlayer) height = _settings.IslandHeight;

        Pill.Height = height;
        Height = height + ShadowY;
        PillCornerRadius = Math.Max(8, height / 2.0);
    }

    private static void FadeTo(UIElement element, double to, int milliseconds, Action? done = null)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        if (done is not null) animation.Completed += (_, _) => done();

        element.BeginAnimation(OpacityProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    // ---------------- 播放控制与切回播放器 ----------------

    private void OnPlayPause(object sender, RoutedEventArgs e)
    {
        _media.TogglePlayPause();
        SetPlayGlyph(!(_snapshot?.IsPlaying ?? false));
    }

    private void OnPrevious(object sender, RoutedEventArgs e) => _media.Previous();

    private void OnNext(object sender, RoutedEventArgs e) => _media.Next();

    private void OnPlayerInfoClick(object sender, MouseButtonEventArgs e)
    {
        if (_dragMoved) return;
        _media.TryActivatePlayer();
        e.Handled = true;
    }

    // ---------------- 迷你月历 ----------------

    private void ToggleCalendar()
    {
        if (CalendarPopup.IsOpen)
        {
            CloseCalendar();
            return;
        }

        _calendarMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        RenderCalendar(_calendarMonth);

        CalendarPopup.PlacementTarget = Pill;
        CalendarPopup.CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
        {
            var x = (targetSize.Width - popupSize.Width) / 2;
            return new[] { new CustomPopupPlacement(new Point(x, targetSize.Height + 6), PopupPrimaryAxis.Horizontal) };
        };
        CalendarPopup.IsOpen = true;
        AnimateCalendarIn();
        StartCalendarWatch();
    }

    private void AnimateCalendarIn()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(180);

        CalendarCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        CalendarScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1.0, dur) { EasingFunction = ease });
        CalendarScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1.0, dur) { EasingFunction = ease });
        CalendarSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, dur) { EasingFunction = ease });
    }

    private void CloseCalendar()
    {
        _calendarWatch?.Stop();
        _calendarWatch = null;
        if (CalendarPopup.IsOpen) CalendarPopup.IsOpen = false;
    }

    private void RenderCalendar(DateTime monthStart)
    {
        CalendarMonthText.Text = monthStart.ToString("yyyy年M月", ZhCulture);
        CalendarTodayFooter.Text = DateTime.Today.ToString("今天 · yyyy年M月d日 dddd", ZhCulture);

        CalendarGrid.Children.Clear();

        var today = DateTime.Today;
        var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);

        // 周一 = 0 ... 周日 = 6
        var offset = ((int)monthStart.DayOfWeek + 6) % 7;

        for (var i = 0; i < offset; i++)
        {
            CalendarGrid.Children.Add(new Border { Height = 28 });
        }

        for (var day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(monthStart.Year, monthStart.Month, day);
            var isToday = date == today;
            var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

            var cell = new Border
            {
                Width = 30,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(1),
                Background = isToday
                    ? new SolidColorBrush(Color.FromRgb(0x24, 0x67, 0x6D))
                    : Brushes.Transparent,
                Child = new TextBlock
                {
                    Text = day.ToString(CultureInfo.InvariantCulture),
                    FontSize = 12,
                    FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = isToday
                        ? new SolidColorBrush(Colors.White)
                        : new SolidColorBrush(isWeekend ? Color.FromRgb(0x24, 0x67, 0x6D) : Color.FromRgb(0x1A, 0x31, 0x38)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };

            CalendarGrid.Children.Add(cell);
        }
    }

    private void OnPrevMonth(object sender, RoutedEventArgs e)
    {
        _calendarMonth = _calendarMonth.AddMonths(-1);
        RenderCalendar(_calendarMonth);
    }

    private void OnNextMonth(object sender, RoutedEventArgs e)
    {
        _calendarMonth = _calendarMonth.AddMonths(1);
        RenderCalendar(_calendarMonth);
    }

    private void OnTodayMonth(object sender, RoutedEventArgs e)
    {
        _calendarMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        RenderCalendar(_calendarMonth);
    }

    private void StartCalendarWatch()
    {
        _calendarWatch?.Stop();
        _calendarWatch = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(80)
        };

        _calendarWatch.Tick += (_, _) =>
        {
            if (!CalendarPopup.IsOpen)
            {
                CloseCalendar();
                return;
            }

            var leftDown = (NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0;
            var rightDown = (NativeMethods.GetAsyncKeyState(0x02) & 0x8000) != 0;
            if (!leftDown && !rightDown) return;

            if (!NativeMethods.GetCursorPos(out var pt)) return;
            if (IsInsideElement(CalendarPopup.Child as FrameworkElement, pt) || IsInsideElement(Pill, pt)) return;

            CloseCalendar();
        };

        _calendarWatch.Start();
    }

    private static bool IsInsideElement(FrameworkElement? element, NativeMethods.POINT screenPoint)
    {
        if (element is null || !element.IsVisible || element.ActualWidth <= 0) return false;

        var tl = element.PointToScreen(new Point(0, 0));
        var dpi = VisualTreeHelper.GetDpi(element);
        var rect = new Rect(tl.X, tl.Y, element.ActualWidth * dpi.DpiScaleX, element.ActualHeight * dpi.DpiScaleY);
        return rect.Contains(screenPoint.X, screenPoint.Y);
    }

    // ---------------- 灵动岛：拖动 / 点击 / 设置响应 ----------------

    private void OnSettingChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.ShowIsland):
                if (!_settings.ShowIsland)
                {
                    CloseCalendar();
                    Visibility = Visibility.Collapsed;
                }
                else
                {
                    Visibility = Visibility.Visible;
                    NonActivatingWindow.SetClickThrough(this, ShouldClickThrough());
                    ApplyCustomSize();
                    PositionTopCenter();
                }
                break;

            case nameof(AppSettings.IslandShowDate):
                RefreshClock();
                ApplyCustomSize();
                PositionTopCenter();
                break;

            case nameof(AppSettings.IslandWidth):
            case nameof(AppSettings.IslandHeight):
            case nameof(AppSettings.IslandPlayerWidth):
            case nameof(AppSettings.IslandPlayerHeight):
                ApplyCustomSize();
                PositionTopCenter();
                break;

            case nameof(AppSettings.IslandX):
            case nameof(AppSettings.IslandY):
                PositionTopCenter();
                break;

            case nameof(AppSettings.IslandFixed):
            case nameof(AppSettings.IslandClickThrough):
                NonActivatingWindow.SetClickThrough(this, ShouldClickThrough());
                break;
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _dragMoved = false;

        if (_settings.IslandFixed) return;
        if (_showingPlayer && IsOnButton(e.OriginalSource)) return;

        _dragStart = PointToScreen(e.GetPosition(this));
        _dragOriginLeft = Left;
        _dragOriginTop = Top;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragStart is not Point start) return;

        var now = PointToScreen(e.GetPosition(this));
        var dx = now.X - start.X;
        var dy = now.Y - start.Y;
        if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4) _dragMoved = true;

        Left = _dragOriginLeft + dx;
        Top = _dragOriginTop + dy;
    }

    private bool IsOnButton(object? source)
    {
        var d = source as DependencyObject;
        while (d is not null && d is not Window)
        {
            if (ReferenceEquals(d, PrevButton) ||
                ReferenceEquals(d, PlayPauseButton) ||
                ReferenceEquals(d, NextButton))
            {
                return true;
            }

            d = VisualTreeHelper.GetParent(d);
        }

        return false;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);

        if (_dragStart is not null)
        {
            _dragStart = null;
            ReleaseMouseCapture();

            if (_dragMoved)
            {
                var wa = SystemParameters.WorkArea;
                _settings.IslandX = NetFxShims.Clamp(Left - wa.Left, 0, wa.Width - ActualWidth);
                _settings.IslandY = NetFxShims.Clamp(Top - wa.Top, 0, wa.Height - ActualHeight);
                PositionTopCenter();
                return;
            }
        }

        if (!_showingPlayer && !_settings.IslandClickThrough)
        {
            ToggleCalendar();
        }
    }

    public void ResetIslandPosition()
    {
        _settings.IslandX = -1;
        _settings.IslandY = -1;
        _settings.IslandWidth = ClockWidth;
        _settings.IslandHeight = ClockHeight;
        _settings.IslandPlayerWidth = PlayerWidthDefault;
        _settings.IslandPlayerHeight = PlayerHeightDefault;

        ApplyCustomSize();
        PositionTopCenter();
    }
}
