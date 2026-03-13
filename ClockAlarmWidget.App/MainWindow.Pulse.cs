using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Color = System.Windows.Media.Color;

namespace ClockAlarmWidget.App
{
    public partial class MainWindow
    {
        // ═════════════════════════════════════════════════════════════
        // Pulse — initialise (placeholder; animations built on demand)
        // ═════════════════════════════════════════════════════════════
        private void BuildPulseAnimations()
        {
            // Storyboard is created lazily in StartPulse.
            // This method exists as the single call site in the constructor
            // so the initialisation point is explicit and easy to extend.
            _pulseStoryboard = null;
        }

        // ═════════════════════════════════════════════════════════════
        // Pulse — start (alarm = dark red, countdown = amber)
        // ═════════════════════════════════════════════════════════════
        internal void StartPulse(PulseType type)
        {
            if (_activePulse == type) return;
            StopPulseInternal();

            var targetColor = type == PulseType.Alarm
                ? Color.FromRgb(0x8B, 0x00, 0x00)   // dark red
                : Color.FromRgb(0xCC, 0x66, 0x00);   // amber

            // Snapshot current background so the animation starts from it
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

        // ═════════════════════════════════════════════════════════════
        // Pulse — internal stop (does not restore colours)
        // ═════════════════════════════════════════════════════════════
        private void StopPulseInternal()
        {
            _pulseStoryboard?.Stop(this);
            _pulseStoryboard = null;
            _activePulse     = PulseType.None;
        }

        // ═════════════════════════════════════════════════════════════
        // Pulse — public stop (stops and restores theme colours)
        // ═════════════════════════════════════════════════════════════
        internal void StopPulse()
        {
            StopPulseInternal();
            ApplyColours();
        }
    }
}
