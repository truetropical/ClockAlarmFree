using System;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public enum WidgetMode { Clock, Weather, WorldClock, Countdown }

    public partial class MainWindow : Window
    {
        // ── Win32 resize ──────────────────────────────────────────────
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg,
                                                  IntPtr wParam, IntPtr lParam);
        private const int WM_SYSCOMMAND        = 0x0112;
        private const int SC_SIZE_BOTTOM_RIGHT = 0xF008;

        // ── Startup registry ──────────────────────────────────────────
        private const string RunKey  = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "ClockAlarmWidget";

        // ── Aspect ratio ──────────────────────────────────────────────
        private const double AspectRatio = 16.0 / 7.0;
        private bool _isResizing = false;

        // ── Widget mode ───────────────────────────────────────────────
        private WidgetMode _mode = WidgetMode.Clock;

        // ── Clock state ───────────────────────────────────────────────
        private bool   _is24Hour   = true;
        private string _dateFormat = "dddd, d MMMM yyyy";

        // ── Theme state ───────────────────────────────────────────────
        private string _currentTheme = "dark";
        private double _bgOpacity    = 0.90;
        private double _textOpacity  = 1.0;

        private Color _bgColor   = Color.FromRgb(0x1e, 0x1e, 0x1e);
        private Color _textColor = Colors.White;
        private Color _subColor  = Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF);
        private Color _dimColor  = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);

        // ── Settings ──────────────────────────────────────────────────
        private WidgetSettings _settings      = new();
        private bool           _settingsLoaded = false;

        // ── Timers ────────────────────────────────────────────────────
        private DispatcherTimer? _clockTimer;
        private DispatcherTimer? _weatherTimer;

        // ── Alarms ────────────────────────────────────────────────────
        private AlarmService _alarmService = null!;
        private AlarmPopup?  _activePopup;

        // ── Snooze ────────────────────────────────────────────────────
        private DateTime? _snoozeUntil;

        // ── Weather ───────────────────────────────────────────────────
        private WeatherService _weatherService = new();

        // ── World Clock ───────────────────────────────────────────────
        private TimeZoneInfo? _homeTz;
        private TimeZoneInfo? _secondTz;

        // ── Countdown ─────────────────────────────────────────────────
        private CountdownService _countdownService = new();

        // Active countdown notification state
        private CountdownEvent? _activeCountdownNotification;
        private DateTime?       _countdownNotificationFiredAt;
        private const int       CountdownAutoClearSeconds = 60;

        // ── Pulse animations ──────────────────────────────────────────
        // Red  = alarm pulse
        // Orange = countdown pulse
        private Storyboard? _pulseStoryboard;
        private enum PulseType { None, Alarm, Countdown }
        private PulseType _activePulse = PulseType.None;

        public MainWindow()
        {
            InitializeComponent();
            LoadSettings();
            BuildPulseAnimations();
            StartClock();

            _alarmService              = new AlarmService();
            _alarmService.AlarmFired  += OnAlarmFired;
            _alarmService.AllDisabled  = _settings.AllAlarmsDisabled;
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

            SizeChanged     += OnSizeChanged;
            LocationChanged += (s, e) => SaveSettings();
            Closing         += (s, e) => { SaveSettings(); _alarmService.Stop(); };
        }

        // ════════════════════════════════════════════════════════════════
        // Drag + double-click mode cycle
        // ════════════════════════════════════════════════════════════════
        private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.Source == ResizeHandle) return;

            if (e.ClickCount == 2)
            {
                var weatherAvailable    = _settings.WeatherEnabled &&
                    !string.IsNullOrWhiteSpace(_settings.WeatherApiKey);
                var worldClockAvailable = _settings.WorldClockEnabled &&
                    _homeTz != null && _secondTz != null;
                var countdownAvailable  = _countdownService.NextEvent() != null
                                       || _activeCountdownNotification != null;

                _mode = _mode switch
                {
                    WidgetMode.Clock      when weatherAvailable    => WidgetMode.Weather,
                    WidgetMode.Clock      when worldClockAvailable => WidgetMode.WorldClock,
                    WidgetMode.Clock      when countdownAvailable  => WidgetMode.Countdown,
                    WidgetMode.Weather    when worldClockAvailable => WidgetMode.WorldClock,
                    WidgetMode.Weather    when countdownAvailable  => WidgetMode.Countdown,
                    WidgetMode.Weather                             => WidgetMode.Clock,
                    WidgetMode.WorldClock when countdownAvailable  => WidgetMode.Countdown,
                    WidgetMode.WorldClock                          => WidgetMode.Clock,
                    WidgetMode.Countdown                           => WidgetMode.Clock,
                    _                                              => WidgetMode.Clock
                };

                ApplyModeVisibility();
                if (_mode == WidgetMode.Weather)    UpdateWeatherDisplay();
                if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
                if (_mode == WidgetMode.Countdown)  UpdateCountdownDisplay();

                e.Handled = true;
                return;
            }

            DragMove();
        }

        private void ApplyModeVisibility()
        {
            ClockPanel.Visibility      = _mode == WidgetMode.Clock      ? Visibility.Visible : Visibility.Collapsed;
            WeatherPanel.Visibility    = _mode == WidgetMode.Weather     ? Visibility.Visible : Visibility.Collapsed;
            WorldClockPanel.Visibility = _mode == WidgetMode.WorldClock  ? Visibility.Visible : Visibility.Collapsed;
            CountdownPanel.Visibility  = _mode == WidgetMode.Countdown   ? Visibility.Visible : Visibility.Collapsed;
        }

        // ════════════════════════════════════════════════════════════════
        // Startup registry
        // ════════════════════════════════════════════════════════════════
        private static bool GetStartWithWindows()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                return key?.GetValue(AppName) != null;
            }
            catch { return false; }
        }

        private static void SetStartWithWindows(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (key == null) return;
                if (enable)
                {
                    var exe = System.Diagnostics.Process
                        .GetCurrentProcess().MainModule?.FileName ?? "";
                    if (!string.IsNullOrEmpty(exe))
                        key.SetValue(AppName, $"\"{exe}\"");
                }
                else
                {
                    key.DeleteValue(AppName, throwOnMissingValue: false);
                }
            }
            catch { }
        }

        // ════════════════════════════════════════════════════════════════
        // Pulse animations
        // ════════════════════════════════════════════════════════════════
        private void BuildPulseAnimations()
        {
            // Will be built on demand with the correct target colour
            _pulseStoryboard = null;
        }

        private void StartPulse(PulseType type)
        {
            if (_activePulse == type) return;

            StopPulseInternal();

            var targetColor = type == PulseType.Alarm
                ? Color.FromRgb(0x8B, 0x00, 0x00)   // dark red
                : Color.FromRgb(0xCC, 0x66, 0x00);  // orange

            var current = WidgetBorder.Background as SolidColorBrush;
            WidgetBorder.Background = new SolidColorBrush(
                current?.Color ?? Color.FromRgb(0x1e, 0x1e, 0x1e));

            var anim = new ColorAnimation
            {
                To             = targetColor,
                Duration       = new Duration(TimeSpan.FromSeconds(0.6)),
                AutoReverse    = true,
                RepeatBehavior = RepeatBehavior.Forever
            };
            Storyboard.SetTarget(anim, WidgetBorder);
            Storyboard.SetTargetProperty(anim,
                new PropertyPath("(Border.Background).(SolidColorBrush.Color)"));

            _pulseStoryboard = new Storyboard();
            _pulseStoryboard.Children.Add(anim);
            _pulseStoryboard.Begin(this, isControllable: true);
            _activePulse = type;
        }

        private void StopPulseInternal()
        {
            _pulseStoryboard?.Stop(this);
            _pulseStoryboard = null;
            _activePulse     = PulseType.None;
        }

        private void StopPulse()
        {
            StopPulseInternal();
            ApplyColours();
        }

        // ════════════════════════════════════════════════════════════════
        // Settings
        // ════════════════════════════════════════════════════════════════
        private void LoadSettings()
        {
            _settings = SettingsService.Load();

            Width  = _settings.WindowWidth;
            Height = _settings.WindowWidth / AspectRatio;

            if (_settings.WindowLeft >= 0 && _settings.WindowTop >= 0)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = _settings.WindowLeft;
                Top  = _settings.WindowTop;
            }

            _is24Hour   = _settings.Is24Hour;
            _dateFormat = _settings.DateFormat;
            Menu24Hour.IsChecked      = _is24Hour;
            Menu12Hour.IsChecked      = !_is24Hour;
            MenuDateLong.IsChecked    = _dateFormat == "dddd, d MMMM yyyy";
            MenuDateShort.IsChecked   = _dateFormat == "ddd, d MMM yyyy";
            MenuDateLongUS.IsChecked  = _dateFormat == "dddd, MMMM d, yyyy";
            MenuDateShortUS.IsChecked = _dateFormat == "ddd, MMM d, yyyy";

            Topmost = _settings.AlwaysOnTop;
            MenuAlwaysOnTop.IsChecked = _settings.AlwaysOnTop;

            bool stw = GetStartWithWindows();
            MenuStartWithWindows.IsChecked = stw;
            _settings.StartWithWindows     = stw;

            MenuTurnOffAllAlarms.IsChecked = _settings.AllAlarmsDisabled;

            _bgOpacity   = _settings.BgOpacity;
            _textOpacity = _settings.TextOpacity;
            BgOpacitySlider.Value   = _bgOpacity   * 100;
            TextOpacitySlider.Value = _textOpacity  * 100;

            if (_settings.Theme == "custom")
            {
                try
                {
                    _bgColor   = (Color)ColorConverter.ConvertFromString(_settings.CustomBg);
                    _textColor = (Color)ColorConverter.ConvertFromString(_settings.CustomText);
                    _subColor  = Color.FromArgb(0xAA, _textColor.R, _textColor.G, _textColor.B);
                    _dimColor  = Color.FromArgb(0x66, _textColor.R, _textColor.G, _textColor.B);
                    _currentTheme = "custom";
                    SetThemeChecked("custom");
                    ApplyColours();
                }
                catch { ApplyTheme("dark"); }
            }
            else
            {
                ApplyTheme(_settings.Theme);
                SetThemeChecked(_settings.Theme);
            }

            _settingsLoaded = true;
        }

        private void SaveSettings()
        {
            if (!_settingsLoaded) return;
            try
            {
                var bounds = RestoreBounds;
                _settings.Theme             = _currentTheme;
                _settings.BgOpacity         = _bgOpacity;
                _settings.TextOpacity       = _textOpacity;
                _settings.Is24Hour          = _is24Hour;
                _settings.DateFormat        = _dateFormat;
                _settings.AlwaysOnTop       = Topmost;
                _settings.StartWithWindows  = GetStartWithWindows();
                _settings.AllAlarmsDisabled = MenuTurnOffAllAlarms.IsChecked;
                _settings.WindowLeft        = double.IsNaN(bounds.Left)  ? Left  : bounds.Left;
                _settings.WindowTop         = double.IsNaN(bounds.Top)   ? Top   : bounds.Top;
                _settings.WindowWidth       = double.IsNaN(bounds.Width) ? Width : bounds.Width;
                _settings.CustomBg          = $"#{_bgColor.R:X2}{_bgColor.G:X2}{_bgColor.B:X2}";
                _settings.CustomText        = $"#{_textColor.R:X2}{_textColor.G:X2}{_textColor.B:X2}";
                SettingsService.Save(_settings);
            }
            catch { }
        }

        // ════════════════════════════════════════════════════════════════
        // Aspect ratio / resize
        // ════════════════════════════════════════════════════════════════
        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_isResizing) return;
            _isResizing = true;
            Height      = Width / AspectRatio;
            _isResizing = false;
        }

        private void ResizeHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            SendMessage(hwnd, WM_SYSCOMMAND, (IntPtr)SC_SIZE_BOTTOM_RIGHT, IntPtr.Zero);
        }

        // ════════════════════════════════════════════════════════════════
        // Clock
        // ════════════════════════════════════════════════════════════════
        private void StartClock()
        {
            UpdateClock();
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) =>
            {
                UpdateClock();
                UpdateAlarmDisplay();
                _countdownService.Tick();
                if (_mode == WidgetMode.Weather)    UpdateWeatherStaleLine();
                if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
                if (_mode == WidgetMode.Countdown)  UpdateCountdownDisplay();
                CheckCountdownAutoClear();
            };
            _clockTimer.Start();
        }

        private void UpdateClock()
        {
            var now = DateTime.Now;
            TimeDisplay.Text = _is24Hour
                ? now.ToString("HH:mm:ss")
                : now.ToString("hh:mm:ss tt");
            DateDisplay.Text = now.ToString(_dateFormat);
        }

        // ════════════════════════════════════════════════════════════════
        // Weather
        // ════════════════════════════════════════════════════════════════
        private void StartWeatherTimer()
        {
            _weatherTimer?.Stop();
            _weatherTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            _weatherTimer.Tick += async (s, e) => await RefreshWeatherAsync();
            _weatherTimer.Start();
        }

        private async System.Threading.Tasks.Task RefreshWeatherAsync()
        {
            await _weatherService.FetchAsync(
                _settings.WeatherApiKey,
                _settings.WeatherLocation,
                _settings.WeatherUseCelsius);
            if (_mode == WidgetMode.Weather) UpdateWeatherDisplay();
        }

        private void UpdateWeatherDisplay()
        {
            var data    = _weatherService.Cached;
            bool celsius = _settings.WeatherUseCelsius;

            if (data == null)
            {
                WeatherCurrentLine.Text  = "Weather unavailable";
                WeatherSubLine.Text      = "Configure in Weather Settings";
                WeatherForecastLine.Text = "";
                WeatherStaleLine.Text    = "";
                return;
            }

            var cur   = data.Current;
            var emoji = WeatherService.ConditionEmoji(cur.Condition);
            var temp  = celsius ? $"{cur.TempC:F0}°C" : $"{cur.TempF:F0}°F";
            var feels = celsius ? $"{cur.FeelsLikeC:F0}°C" : $"{cur.FeelsLikeF:F0}°F";
            var wind  = celsius ? $"{cur.WindKph:F0} km/h" : $"{cur.WindMph:F0} mph";

            WeatherCurrentLine.Text =
                $"{data.CityName}  {emoji}  {temp}  {cur.Condition}";
            WeatherSubLine.Text =
                $"Feels like {feels}  ·  Humidity {cur.Humidity}%  ·  Wind {wind}";

            var parts = data.Forecast.Select(d =>
            {
                var hi   = celsius ? $"{d.MaxC:F0}" : $"{d.MaxF:F0}";
                var lo   = celsius ? $"{d.MinC:F0}" : $"{d.MinF:F0}";
                var rain = d.ChanceOfRain > 0 ? $" {d.ChanceOfRain}%" : "";
                return $"{d.Date} {lo}/{hi}° {WeatherService.ConditionEmoji(d.Condition)}{rain}";
            });
            WeatherForecastLine.Text = string.Join("   ", parts);

            UpdateWeatherStaleLine();
        }

        private void UpdateWeatherStaleLine()
        {
            var data = _weatherService.Cached;
            if (data == null) { WeatherStaleLine.Text = ""; return; }
            var age = DateTime.Now - data.LastUpdated;
            WeatherStaleLine.Text = age.TotalMinutes < 2
                ? "Updated just now"
                : age.TotalHours < 1
                    ? $"Updated {(int)age.TotalMinutes}m ago"
                    : $"Last updated {data.LastUpdated:HH:mm}";
        }

        // ════════════════════════════════════════════════════════════════
        // World Clock
        // ════════════════════════════════════════════════════════════════
        private void LoadWorldClockTimezones()
        {
            _homeTz   = TryGetTimezone(_settings.HomeTimezone);
            _secondTz = TryGetTimezone(_settings.SecondTimezone);
        }

        private static TimeZoneInfo? TryGetTimezone(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch { return null; }
        }

        private static string FormatUtcOffset(TimeZoneInfo tz)
        {
            var offset = tz.GetUtcOffset(DateTime.Now);
            var sign   = offset.TotalMinutes >= 0 ? "+" : "-";
            var abs    = offset.Duration();
            return abs.Minutes == 0
                ? $"UTC{sign}{(int)abs.TotalHours}"
                : $"UTC{sign}{(int)abs.TotalHours}:{abs.Minutes:D2}";
        }

        private void UpdateWorldClockDisplay()
        {
            var utcNow = DateTime.UtcNow;

            if (_homeTz != null)
            {
                var t = TimeZoneInfo.ConvertTimeFromUtc(utcNow, _homeTz);
                WcHomeCityLabel.Text   = _settings.HomeCity;
                WcHomeTimeDisplay.Text = _is24Hour ? t.ToString("HH:mm:ss") : t.ToString("hh:mm:ss tt");
                WcHomeDateDisplay.Text = t.ToString("ddd, d MMM");
                WcHomeOffsetLabel.Text = FormatUtcOffset(_homeTz);
            }
            else
            {
                WcHomeCityLabel.Text   = "Home";
                WcHomeTimeDisplay.Text = "--:--:--";
                WcHomeDateDisplay.Text = ""; WcHomeOffsetLabel.Text = "";
            }

            if (_secondTz != null)
            {
                var t = TimeZoneInfo.ConvertTimeFromUtc(utcNow, _secondTz);
                WcSecondCityLabel.Text   = _settings.SecondCity;
                WcSecondTimeDisplay.Text = _is24Hour ? t.ToString("HH:mm:ss") : t.ToString("hh:mm:ss tt");
                WcSecondDateDisplay.Text = t.ToString("ddd, d MMM");
                WcSecondOffsetLabel.Text = FormatUtcOffset(_secondTz);
            }
            else
            {
                WcSecondCityLabel.Text   = "City 2";
                WcSecondTimeDisplay.Text = "--:--:--";
                WcSecondDateDisplay.Text = ""; WcSecondOffsetLabel.Text = "";
            }
        }

        // ════════════════════════════════════════════════════════════════
        // Countdown display
        // ════════════════════════════════════════════════════════════════
        private void UpdateCountdownDisplay()
        {
            // If a notification is active, show the fired state
            if (_activeCountdownNotification != null)
            {
                CountdownEventLabel.Text   = $"🎉  {_activeCountdownNotification.Label}  —  time's up!";
                CountdownTimerDisplay.Text = "00d 00h 00m 00s";
                CountdownTargetLabel.Text  = "Right-click → Stop Countdown Notification to dismiss";
                return;
            }

            var ev = _countdownService.NextEvent();

            if (ev == null)
            {
                CountdownEventLabel.Text   = "No events set";
                CountdownTimerDisplay.Text = "--  --  --  --";
                CountdownTargetLabel.Text  = "Add events via Countdown Events in the menu";
                return;
            }

            CountdownEventLabel.Text  = ev.Label;
            CountdownTargetLabel.Text = ev.Target.ToString("ddd, d MMM yyyy  HH:mm");

            if (ev.IsExpired)
            {
                CountdownTimerDisplay.Text = "00d 00h 00m 00s";
                return;
            }

            var ts      = ev.Remaining;
            int days    = (int)ts.TotalDays;
            int hours   = ts.Hours;
            int minutes = ts.Minutes;
            int seconds = ts.Seconds;

            CountdownTimerDisplay.Text = days > 0
                ? $"{days}d {hours:D2}h {minutes:D2}m {seconds:D2}s"
                : $"{hours:D2}h {minutes:D2}m {seconds:D2}s";
        }

        // ════════════════════════════════════════════════════════════════
        // Countdown fired
        // ════════════════════════════════════════════════════════════════
        private void OnCountdownFired(object? sender, CountdownFiredEventArgs e)
        {
            _activeCountdownNotification  = e.Event;
            _countdownNotificationFiredAt = DateTime.Now;

            // Auto-switch to Countdown mode
            _mode = WidgetMode.Countdown;
            ApplyModeVisibility();
            UpdateCountdownDisplay();

            // Orange pulse
            StartPulse(PulseType.Countdown);

            // Play sound
            PlayCountdownSound(e.Event.SoundFile);

            // Show Stop menu item
            MenuStopCountdown.Visibility = Visibility.Visible;
        }

        private static void PlayCountdownSound(string? soundFile)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(soundFile) &&
                    System.IO.File.Exists(soundFile))
                {
                    using var player = new SoundPlayer(soundFile);
                    player.Play();
                }
                else
                {
                    SystemSounds.Exclamation.Play();
                }
            }
            catch { SystemSounds.Exclamation.Play(); }
        }

        private void CheckCountdownAutoClear()
        {
            if (_activeCountdownNotification == null) return;
            if (_countdownNotificationFiredAt == null) return;

            var elapsed = (DateTime.Now - _countdownNotificationFiredAt.Value).TotalSeconds;
            if (elapsed >= CountdownAutoClearSeconds)
                DismissCountdownNotification();
        }

        private void DismissCountdownNotification()
        {
            if (_activeCountdownNotification != null)
                _countdownService.AcknowledgeFired(_activeCountdownNotification.Id);

            _activeCountdownNotification  = null;
            _countdownNotificationFiredAt = null;
            MenuStopCountdown.Visibility  = Visibility.Collapsed;

            // Only stop pulse if alarm isn't also pulsing
            if (_activePulse == PulseType.Countdown)
                StopPulse();

            if (_mode == WidgetMode.Countdown)
                UpdateCountdownDisplay();
        }

        // ════════════════════════════════════════════════════════════════
        // Alarm display
        // ════════════════════════════════════════════════════════════════
        private void UpdateAlarmDisplay()
        {
            var now = DateTime.Now;

            if (_alarmService.AllDisabled)
            {
                AlarmDisplay.Text = "⏰ Alarms off";
                return;
            }

            if (_snoozeUntil.HasValue)
            {
                var remaining = _snoozeUntil.Value - now;
                if (remaining.TotalSeconds > 0)
                {
                    AlarmDisplay.Text =
                        $"⏰ Snoozed until {FormatAlarmTime(_snoozeUntil.Value)}  " +
                        $"in {FormatCountdown(remaining)}";
                    return;
                }
                _snoozeUntil = null;
            }

            var next = GetNextAlarmTime(now);
            AlarmDisplay.Text = next == null
                ? "No alarms set"
                : $"⏰ Next alarm at {FormatAlarmTime(next.Value)}  " +
                  $"in {FormatCountdown(next.Value - now)}";
        }

        private DateTime? GetNextAlarmTime(DateTime now)
        {
            var enabled = _alarmService.Alarms.Where(a => a.IsEnabled).ToList();
            if (enabled.Count == 0) return null;
            DateTime? soonest = null;
            foreach (var alarm in enabled)
            {
                DateTime candidate;
                if (alarm.IsOneShot)
                {
                    candidate = now.Date.Add(alarm.TimeOfDay);
                    if (candidate <= now) candidate = candidate.AddDays(1);
                }
                else
                {
                    candidate = DateTime.MaxValue;
                    for (int offset = 0; offset < 8; offset++)
                    {
                        var day = now.Date.AddDays(offset);
                        if (!alarm.DaysOfWeek[(int)day.DayOfWeek]) continue;
                        var t = day.Add(alarm.TimeOfDay);
                        if (t <= now) continue;
                        candidate = t; break;
                    }
                    if (candidate == DateTime.MaxValue) continue;
                }
                if (soonest == null || candidate < soonest) soonest = candidate;
            }
            return soonest;
        }

        private static string FormatAlarmTime(DateTime dt)  => dt.ToString("ddd, d MMM  HH:mm");

        private static string FormatCountdown(TimeSpan ts)
        {
            int s = (int)Math.Ceiling(ts.TotalSeconds);
            if (s <= 0) return "now";
            if (s < 60) return $"{s}s";
            int m = (int)Math.Ceiling(ts.TotalMinutes);
            if (m < 60) return $"{m}m";
            int h = m / 60; int rm = m % 60;
            return rm == 0 ? $"{h}h" : $"{h}h {rm}m";
        }

        // ════════════════════════════════════════════════════════════════
        // Theme
        // ════════════════════════════════════════════════════════════════
        private void ApplyTheme(string theme)
        {
            switch (theme)
            {
                case "dark":
                    _currentTheme = "dark";
                    _bgColor   = Color.FromRgb(0x1e, 0x1e, 0x1e);
                    _textColor = Colors.White;
                    _subColor  = Color.FromArgb(0xAA, 0xFF, 0xFF, 0xFF);
                    _dimColor  = Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF);
                    ApplyColours(); break;
                case "light":
                    _currentTheme = "light";
                    _bgColor   = Color.FromRgb(0xF3, 0xF3, 0xF3);
                    _textColor = Color.FromRgb(0x11, 0x11, 0x11);
                    _subColor  = Color.FromArgb(0xCC, 0x11, 0x11, 0x11);
                    _dimColor  = Color.FromArgb(0x88, 0x11, 0x11, 0x11);
                    ApplyColours(); break;
                case "system":
                    _currentTheme = "system";
                    ApplyTheme(IsWindowsDarkMode() ? "dark" : "light");
                    _currentTheme = "system"; break;
                case "custom":
                    PickCustomColours(); break;
            }
        }

        private void ApplyColours()
        {
            if (WidgetBorder == null) return;
            byte bgA = (byte)(_bgOpacity * 255);
            WidgetBorder.Background = new SolidColorBrush(
                Color.FromArgb(bgA, _bgColor.R, _bgColor.G, _bgColor.B));

            byte tA = (byte)(_textOpacity * 255);
            byte sA = (byte)(_textOpacity * _subColor.A);
            byte dA = (byte)(_textOpacity * _dimColor.A);

            TimeDisplay.Foreground  = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            DateDisplay.Foreground  = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            AlarmDisplay.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));
            ResizeHandle.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));

            WeatherCurrentLine.Foreground  = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WeatherSubLine.Foreground      = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            WeatherForecastLine.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WeatherStaleLine.Foreground    = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));

            WcHomeCityLabel.Foreground     = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcHomeTimeDisplay.Foreground   = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcHomeDateDisplay.Foreground   = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            WcHomeOffsetLabel.Foreground   = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));
            WcSecondCityLabel.Foreground   = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcSecondTimeDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            WcSecondDateDisplay.Foreground = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            WcSecondOffsetLabel.Foreground = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));

            CountdownEventLabel.Foreground   = new SolidColorBrush(Color.FromArgb(sA, _subColor.R,  _subColor.G,  _subColor.B));
            CountdownTimerDisplay.Foreground = new SolidColorBrush(Color.FromArgb(tA, _textColor.R, _textColor.G, _textColor.B));
            CountdownTargetLabel.Foreground  = new SolidColorBrush(Color.FromArgb(dA, _dimColor.R,  _dimColor.G,  _dimColor.B));
        }

        private static bool IsWindowsDarkMode()
        {
            try
            {
                var key = Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                return val is int i && i == 0;
            }
            catch { return true; }
        }

        private void PickCustomColours()
        {
            var origBg = _bgColor; var origText = _textColor;
            var dialog = new CustomColourDialog(_bgColor, _textColor) { Owner = this };
            dialog.LivePreview = (bg, text) =>
            {
                _bgColor  = bg; _textColor = text;
                _subColor = Color.FromArgb(0xAA, text.R, text.G, text.B);
                _dimColor = Color.FromArgb(0x66, text.R, text.G, text.B);
                ApplyColours();
            };
            if (dialog.ShowDialog() == true)
            {
                _bgColor   = dialog.SelectedBgColor;
                _textColor = dialog.SelectedTextColor;
                _subColor  = Color.FromArgb(0xAA, _textColor.R, _textColor.G, _textColor.B);
                _dimColor  = Color.FromArgb(0x66, _textColor.R, _textColor.G, _textColor.B);
                _currentTheme = "custom"; SetThemeChecked("custom");
                ApplyColours(); SaveSettings();
            }
            else
            {
                _bgColor  = origBg; _textColor = origText;
                _subColor = Color.FromArgb(0xAA, origText.R, origText.G, origText.B);
                _dimColor = Color.FromArgb(0x66, origText.R, origText.G, origText.B);
                ApplyColours();
            }
        }

        // ════════════════════════════════════════════════════════════════
        // Opacity sliders
        // ════════════════════════════════════════════════════════════════
        private void BgOpacitySlider_ValueChanged(object sender,
            RoutedPropertyChangedEventArgs<double> e)
        { _bgOpacity = BgOpacitySlider.Value / 100.0; ApplyColours(); SaveSettings(); }

        private void TextOpacitySlider_ValueChanged(object sender,
            RoutedPropertyChangedEventArgs<double> e)
        { _textOpacity = TextOpacitySlider.Value / 100.0; ApplyColours(); SaveSettings(); }

        // ════════════════════════════════════════════════════════════════
        // Context menu — Clock Format
        // ════════════════════════════════════════════════════════════════
        private void Menu24Hour_Click(object sender, RoutedEventArgs e)
        { _is24Hour = true;  Menu24Hour.IsChecked = true;  Menu12Hour.IsChecked = false; UpdateClock(); SaveSettings(); }

        private void Menu12Hour_Click(object sender, RoutedEventArgs e)
        { _is24Hour = false; Menu12Hour.IsChecked = true;  Menu24Hour.IsChecked = false; UpdateClock(); SaveSettings(); }

        private void SetDateFormat(string fmt)
        {
            _dateFormat = fmt;
            MenuDateLong.IsChecked    = fmt == "dddd, d MMMM yyyy";
            MenuDateShort.IsChecked   = fmt == "ddd, d MMM yyyy";
            MenuDateLongUS.IsChecked  = fmt == "dddd, MMMM d, yyyy";
            MenuDateShortUS.IsChecked = fmt == "ddd, MMM d, yyyy";
            UpdateClock(); SaveSettings();
        }

        private void MenuDateLong_Click(object sender, RoutedEventArgs e)    => SetDateFormat("dddd, d MMMM yyyy");
        private void MenuDateShort_Click(object sender, RoutedEventArgs e)   => SetDateFormat("ddd, d MMM yyyy");
        private void MenuDateLongUS_Click(object sender, RoutedEventArgs e)  => SetDateFormat("dddd, MMMM d, yyyy");
        private void MenuDateShortUS_Click(object sender, RoutedEventArgs e) => SetDateFormat("ddd, MMM d, yyyy");

        // ════════════════════════════════════════════════════════════════
        // Context menu — Theme
        // ════════════════════════════════════════════════════════════════
        private void MenuThemeDark_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("dark");   ApplyTheme("dark");   SaveSettings(); }
        private void MenuThemeLight_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("light");  ApplyTheme("light");  SaveSettings(); }
        private void MenuThemeSystem_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("system"); ApplyTheme("system"); SaveSettings(); }
        private void MenuThemeCustom_Click(object sender, RoutedEventArgs e)
        { SetThemeChecked("custom"); ApplyTheme("custom"); }

        private void SetThemeChecked(string theme)
        {
            MenuThemeDark.IsChecked   = theme == "dark";
            MenuThemeLight.IsChecked  = theme == "light";
            MenuThemeSystem.IsChecked = theme == "system";
            MenuThemeCustom.IsChecked = theme == "custom";
        }

        // ════════════════════════════════════════════════════════════════
        // Context menu — Window behaviour
        // ════════════════════════════════════════════════════════════════
        private void MenuAlwaysOnTop_Click(object sender, RoutedEventArgs e)
        { Topmost = MenuAlwaysOnTop.IsChecked; SaveSettings(); }

        private void MenuStartWithWindows_Click(object sender, RoutedEventArgs e)
        { SetStartWithWindows(MenuStartWithWindows.IsChecked); SaveSettings(); }

        // ════════════════════════════════════════════════════════════════
        // Context menu — Turn Off All Alarms
        // ════════════════════════════════════════════════════════════════
        private void MenuTurnOffAllAlarms_Click(object sender, RoutedEventArgs e)
        {
            _settings.AllAlarmsDisabled = MenuTurnOffAllAlarms.IsChecked;
            _alarmService.AllDisabled   = MenuTurnOffAllAlarms.IsChecked;
            UpdateAlarmDisplay();
            SaveSettings();
        }

        // ════════════════════════════════════════════════════════════════
        // Context menu — Weather
        // ════════════════════════════════════════════════════════════════
        private void MenuWeatherSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new WeatherSettingsDialog(
                _weatherService,
                _settings.WeatherApiKey,
                _settings.WeatherLocation,
                _settings.WeatherUseCelsius)
            { Owner = this };

            if (dlg.ShowDialog() == true)
            {
                _settings.WeatherApiKey     = dlg.ResultApiKey;
                _settings.WeatherLocation   = dlg.ResultLocation;
                _settings.WeatherUseCelsius = dlg.ResultUseCelsius;
                _settings.WeatherEnabled    =
                    !string.IsNullOrWhiteSpace(dlg.ResultApiKey) &&
                    !string.IsNullOrWhiteSpace(dlg.ResultLocation);

                SaveSettings();

                if (_settings.WeatherEnabled)
                {
                    StartWeatherTimer();
                    _ = RefreshWeatherAsync();
                }
                else
                {
                    _weatherTimer?.Stop();
                    if (_mode == WidgetMode.Weather)
                    {
                        _mode = WidgetMode.Clock;
                        ApplyModeVisibility();
                    }
                }
            }
        }

        // ════════════════════════════════════════════════════════════════
        // Context menu — World Clock
        // ════════════════════════════════════════════════════════════════
        private void MenuWorldClockSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new WorldClockSettingsDialog(
                _settings.HomeCity,
                _settings.HomeTimezone,
                _settings.SecondCity,
                _settings.SecondTimezone)
            { Owner = this };

            if (dlg.ShowDialog() == true)
            {
                _settings.HomeCity          = dlg.ResultHomeCity;
                _settings.HomeTimezone      = dlg.ResultHomeTimezone;
                _settings.SecondCity        = dlg.ResultSecondCity;
                _settings.SecondTimezone    = dlg.ResultSecondTimezone;
                _settings.WorldClockEnabled =
                    !string.IsNullOrWhiteSpace(dlg.ResultHomeTimezone) &&
                    !string.IsNullOrWhiteSpace(dlg.ResultSecondTimezone);

                SaveSettings();
                LoadWorldClockTimezones();
                if (_mode == WidgetMode.WorldClock) UpdateWorldClockDisplay();
            }
        }

        // ════════════════════════════════════════════════════════════════
        // Context menu — Countdown Events
        // ════════════════════════════════════════════════════════════════
        private void MenuCountdownEvents_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new CountdownManagerDialog(_countdownService) { Owner = this };
            dlg.ShowDialog();
            if (_mode == WidgetMode.Countdown) UpdateCountdownDisplay();
        }

        // ════════════════════════════════════════════════════════════════
        // Context menu — Stop Countdown Notification
        // ════════════════════════════════════════════════════════════════
        private void MenuStopCountdown_Click(object sender, RoutedEventArgs e)
            => DismissCountdownNotification();

        // ════════════════════════════════════════════════════════════════
        // Context menu — Help & Tips
        // ════════════════════════════════════════════════════════════════
        private void MenuInstructions_Click(object sender, RoutedEventArgs e)
            => new InstructionsDialog { Owner = this }.ShowDialog();

        // ════════════════════════════════════════════════════════════════
        // Alarms
        // ════════════════════════════════════════════════════════════════
        private void MenuManageAlarms_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AlarmManagerDialog(_alarmService) { Owner = this };
            dlg.ShowDialog();
            UpdateAlarmDisplay();
        }

        private void MenuStopAlarm_Click(object sender, RoutedEventArgs e)
        {
            _activePopup?.Close();
            _activePopup = null;
            _snoozeUntil = null;
            if (_activePulse == PulseType.Alarm) StopPulse();
            UpdateAlarmDisplay();
        }

        private void OnAlarmFired(object? sender, AlarmFiredEventArgs e)
        {
            if (_snoozeUntil.HasValue && DateTime.Now >= _snoozeUntil.Value)
                _snoozeUntil = null;

            _activePopup?.Close();
            _activePopup = new AlarmPopup(e.Alarm, SnoozeAlarm);
            _activePopup.Closed += (s, _) =>
            {
                if (_activePopup == s)
                {
                    _activePopup = null;
                    if (_activePulse == PulseType.Alarm) StopPulse();
                }
            };
            _activePopup.Show();
            StartPulse(PulseType.Alarm);
            UpdateAlarmDisplay();
        }

        private void SnoozeAlarm(AlarmModel alarm, int minutes)
        {
            var snoozeTime = DateTime.Now.AddMinutes(minutes);
            _snoozeUntil   = snoozeTime;
            if (_activePulse == PulseType.Alarm) StopPulse();
            _alarmService.Add(new AlarmModel
            {
                Label     = StripSnoozeSuffix(alarm.Label),
                Hour      = snoozeTime.Hour,
                Minute    = snoozeTime.Minute,
                Volume    = alarm.Volume,
                SoundFile = alarm.SoundFile,
                IsEnabled = true
            });
            UpdateAlarmDisplay();
        }

        private static string StripSnoozeSuffix(string label)
        {
            const string suffix = " (snooze)";
            while (label.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                label = label[..^suffix.Length];
            return label;
        }

        // ════════════════════════════════════════════════════════════════
        // Exit
        // ════════════════════════════════════════════════════════════════
        private void MenuExit_Click(object sender, RoutedEventArgs e)
            => Application.Current.Shutdown();
    }
}
