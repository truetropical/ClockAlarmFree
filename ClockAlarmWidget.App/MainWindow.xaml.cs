using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public enum WidgetMode { Clock, Weather, WorldClock, Countdown }
    public enum AutoCycleMode { Off, FiveMin }

    public partial class MainWindow : Window
    {
        // ── Win32 resize ──────────────────────────────────────────────
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_SIZE_BOTTOM_RIGHT = 0xF008;

        // ── Startup registry ──────────────────────────────────────────
        internal const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        internal const string AppName = "ClockAlarmWidget";

        // ── Aspect ratio ──────────────────────────────────────────────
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
        internal DispatcherTimer? _clockTimer;
        internal DispatcherTimer? _weatherTimer;
        internal DispatcherTimer? _autoCycleTimer;

        // ── Alarms ────────────────────────────────────────────────────
        internal AlarmService _alarmService = null!;
        internal AlarmPopup? _activePopup;

        // ── Snooze ────────────────────────────────────────────────────
        internal DateTime? _snoozeUntil;

        // ── Weather ───────────────────────────────────────────────────
        internal WeatherService _weatherService = new();

        // ── World Clock ───────────────────────────────────────────────
        internal TimeZoneInfo? _homeTz;
        internal TimeZoneInfo? _secondTz;

        // ── Countdown ─────────────────────────────────────────────────
        internal CountdownService _countdownService = new();
        internal CountdownEvent? _activeCountdownNotification;
        internal DateTime? _countdownNotificationFiredAt;
        internal const int CountdownAutoClearSeconds = 60;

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
            LoadSettings();
            BuildPulseAnimations();
            StartClock();

            _alarmService = new AlarmService();
            _alarmService.AlarmFired += OnAlarmFired;
            _alarmService.AllDisabled = _settings.AllAlarmsDisabled;
            _alarmService.Start();
            UpdateAlarmDisplay();

            if (_settings.WeatherEnabled &&
                !string.IsNullOrWhiteSpace(_settings.WeatherApiKey))
            {
                StartWeatherTimer();
                _ = RefreshWeatherAsync();
            }

            LoadWorldClockTimezones();

            _countdownService.Load();
            _countdownService.CountdownFired += OnCountdownFired;

            SizeChanged += OnSizeChanged;
            LocationChanged += (s, e) => SaveSettings();
            Closing += (s, e) =>
            {
                SaveSettings();
                _alarmService.Stop();
                StopAutoCycle();
            };
        }

        private void MenuGetPro_Click(object sender, RoutedEventArgs e)
        {
            new ProUpsellWindow { Owner = this }.ShowDialog();
        }

        // ═════════════════════════════════════════════════════════════
        // Drag + double-click mode cycle
        // ═════════════════════════════════════════════════════════════
        private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.Source == ResizeHandle) return;

            if (e.ClickCount == 2)
            {
                var weatherAvailable = _settings.WeatherEnabled &&
                    !string.IsNullOrWhiteSpace(_settings.WeatherApiKey);
                var worldClockAvailable = _settings.WorldClockEnabled &&
                    _homeTz != null && _secondTz != null;
                var countdownAvailable = _countdownService.NextEvent() != null
                                       || _activeCountdownNotification != null;

                _mode = _mode switch
                {
                    WidgetMode.Clock when weatherAvailable => WidgetMode.Weather,
                    WidgetMode.Clock when worldClockAvailable => WidgetMode.WorldClock,
                    WidgetMode.Clock when countdownAvailable => WidgetMode.Countdown,
                    WidgetMode.Weather when worldClockAvailable => WidgetMode.WorldClock,
                    WidgetMode.Weather when countdownAvailable => WidgetMode.Countdown,
                    WidgetMode.Weather => WidgetMode.Clock,
                    WidgetMode.WorldClock when countdownAvailable => WidgetMode.Countdown,
                    WidgetMode.WorldClock => WidgetMode.Clock,
                    WidgetMode.Countdown => WidgetMode.Clock,
                    _ => WidgetMode.Clock
                };

                ApplyModeVisibility();
                if (_mode == WidgetMode.Weather) UpdateWeatherDisplay();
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
            WeatherPanel.Visibility = _mode == WidgetMode.Weather ? Visibility.Visible : Visibility.Collapsed;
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

        private void MenuExit_Click(object sender, RoutedEventArgs e)
            => Application.Current.Shutdown();
    }
}