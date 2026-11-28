using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public enum WidgetMode { Clock,
        WorldClock, Countdown }
    public enum AutoCycleMode { Off, FiveMin,
    }

    public partial class MainWindow : Window
    {
        // ── Win32 resize ──────────────────────────────────────────────
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg,
                                                  IntPtr wParam, IntPtr lParam);
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_SIZE_BOTTOM_RIGHT = 0xF008;

        // ── Startup registry ──────────────────────────────────────────
        internal const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        // ── Aspect ratio ──────────────────────────────────────────────
        // 600 width / 150 height inner grid rendering ratio for tighter margins
        internal const double AspectRatio = 4.0;
        private bool _isResizing = false;

        // ── Widget mode ───────────────────────────────────────────────
        internal WidgetMode _mode = WidgetMode.Clock;

        // ── Clock state ───────────────────────────────────────────────
        internal bool _is24Hour = true;
        internal string _dateFormat = "dddd, d MMMM yyyy";

        // ── Theme state ───────────────────────────────────────────────
        internal string _currentTheme = "dark";
        internal double _bgOpacity = 0.90;
        internal double _textOpacity = 1.0;

        internal Color _bgColor = Color.FromRgb(0x1e, 0x1e, 0x1e);
        internal Color _textColor = Colors.White;
        internal Color _subColor = Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF);
        internal Color _dimColor = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);

        // ── Settings ──────────────────────────────────────────────────
        internal WidgetSettings _settings = new();
        internal bool _settingsLoaded = false;

        // ── Timers ────────────────────────────────────────────────────
        private readonly DispatcherTimer _menuCloseTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
        internal DispatcherTimer? _clockTimer;
        internal DispatcherTimer? _autoCycleTimer;

        // ── Alarms ────────────────────────────────────────────────────
        internal AlarmService _alarmService = null!;
        internal AlarmPopup? _activePopup;

        // ── Snooze ────────────────────────────────────────────────────
        internal DateTime? _snoozeUntil;

        // ── Weather ───────────────────────────────────────────────────

        // ── World Clock ───────────────────────────────────────────────
        internal TimeZoneInfo? _homeTz;
        internal TimeZoneInfo? _secondTz;

        // ── Countdown ─────────────────────────────────────────────────
        internal CountdownService _countdownService = new();
        internal CountdownEvent? _activeCountdownNotification;
        internal DateTime? _countdownNotificationFiredAt;
        internal const int CountdownAutoClearSeconds = 60;

        // ── Stopwatch ─────────────────────────────────────────────────
        private System.Windows.Forms.NotifyIcon? _trayIcon;

        // ── Timer ─────────────────────────────────────────────────────

        // ── Pulse animations ──────────────────────────────────────────
        internal Storyboard? _pulseStoryboard;
        internal enum PulseType { None, Alarm, Countdown }
        internal PulseType _activePulse = PulseType.None;

        // ═════════════════════════════════════════════════════════════
        // Constructor
        // ═════════════════════════════════════════════════════════════
        public MainWindow()
        {
            InitializeComponent();
            var iconResource = System.Windows.Application.GetResourceStream(new Uri("storeassets/clock.ico", UriKind.Relative));
            using (var stream = iconResource.Stream)
            {
                _trayIcon = new System.Windows.Forms.NotifyIcon { Icon = new System.Drawing.Icon(stream), Text = "ClockAlarmWidget", Visible = true };
            }
            _trayIcon.MouseUp += (sender, args) =>
            {
                if (args.Button == System.Windows.Forms.MouseButtons.Left)
                {
                    Show(); WindowState = System.Windows.WindowState.Normal; Activate();
                }
                else if (args.Button == System.Windows.Forms.MouseButtons.Right)
                {
                    Activate(); MainContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; MainContextMenu.IsOpen = true;
                }
            };
            _menuCloseTimer.Tick += (sender, args) => { _menuCloseTimer.Stop(); MainContextMenu.IsOpen = false; };
            MainContextMenu.Closed += (sender, args) => _menuCloseTimer.Stop();
            MainContextMenu.PreviewMouseDown += (sender, args) => _menuCloseTimer.Stop();
            MainContextMenu.PreviewKeyDown += (sender, args) => _menuCloseTimer.Stop();
            MainContextMenu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnMenuItemClick), true);
            LoadSettings();
            BuildPulseAnimations();
            StartClock();

            _alarmService = new AlarmService();
            _alarmService.AlarmFired += OnAlarmFired;
            _alarmService.AllDisabled = _settings.AllAlarmsDisabled;
            _alarmService.Start();
            UpdateAlarmDisplay();

            LoadWorldClockTimezones();

            _countdownService.Load();
            _countdownService.CountdownFired += OnCountdownFired;



            SizeChanged += OnSizeChanged;
            LocationChanged += (s, e) => SaveSettings();
            Closing += (s, e) =>
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
                _menuCloseTimer.Stop();
                SaveSettings();
                _alarmService.Stop();
                StopAutoCycle();
            };
        }

        // ═════════════════════════════════════════════════════════════
        // Pro menu visibility
        // ═════════════════════════════════════════════════════════════
        private void OnMenuItemClick(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource is MenuItem item && item.IsCheckable && !item.HasItems &&
                !(item.Header?.ToString()?.Contains("Custom", StringComparison.OrdinalIgnoreCase) ?? false))
                ScheduleMenuClose();
        }

        private void ScheduleMenuClose()
        {
            _menuCloseTimer.Stop();
            _menuCloseTimer.Start();
        }

        // ═════════════════════════════════════════════════════════════
        // Drag + double-click mode cycle
        // ═════════════════════════════════════════════════════════════
        private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.Source == ResizeHandle) return;

            if (e.ClickCount == 2)
            {
                var worldClockAvailable = _settings.WorldClockEnabled &&
                    _homeTz != null && _secondTz != null;
                var countdownAvailable = _countdownService.NextEvent() != null
                                       || _activeCountdownNotification != null;

                _mode = _mode switch
                {
                    WidgetMode.Clock when worldClockAvailable => WidgetMode.WorldClock,
                    WidgetMode.Clock when countdownAvailable => WidgetMode.Countdown,
                    WidgetMode.WorldClock when countdownAvailable => WidgetMode.Countdown,
                    WidgetMode.WorldClock => WidgetMode.Clock,
                    WidgetMode.Countdown => WidgetMode.Clock,
                    _ => WidgetMode.Clock
                };

                ApplyModeVisibility();
                if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
                if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();

                if (_autoCycleTimer != null)
                {
                    _autoCycleTimer.Stop();
                    _autoCycleTimer.Start();
                }

                e.Handled = true;
                return;
            }

            DragMove();
        }

        internal void ApplyModeVisibility()
        {
            ClockPanel.Visibility = _mode == WidgetMode.Clock ? Visibility.Visible : Visibility.Collapsed;
            WorldClockPanel.Visibility = _mode == WidgetMode.WorldClock ? Visibility.Visible : Visibility.Collapsed;
            CountdownPanel.Visibility = _mode == WidgetMode.Countdown ? Visibility.Visible : Visibility.Collapsed;
        }

        // ═════════════════════════════════════════════════════════════
        // Aspect ratio / resize
        // ═════════════════════════════════════════════════════════════
        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_isResizing) return;
            _isResizing = true;
            Height = Width / AspectRatio;
            _isResizing = false;
        }

        private void ResizeHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            SendMessage(hwnd, WM_SYSCOMMAND, (IntPtr)SC_SIZE_BOTTOM_RIGHT, IntPtr.Zero);
        }

        // ═════════════════════════════════════════════════════════════
        // Exit
        // ═════════════════════════════════════════════════════════════

        private void MenuExit_Click(object sender, RoutedEventArgs e)
            => System.Windows.Application.Current.Shutdown();
    }
}
