using System;
using System.Windows;

namespace ClockAlarmWidget.App
{
    public static class WindowHelper
    {
        public static void ApplyOverlapPosition(Window floatingWindow)
        {
            var main = Application.Current.MainWindow;
            if (main == null || main == floatingWindow) return;

            // 1. Force manual positioning to prevent default Windows OS flashing
            floatingWindow.WindowStartupLocation = WindowStartupLocation.Manual;

            // Grab the expected dimensions of the new window
            double fW = double.IsNaN(floatingWindow.Width) ? floatingWindow.MinWidth : floatingWindow.Width;
            double fH = double.IsNaN(floatingWindow.Height) ? floatingWindow.MinHeight : floatingWindow.Height;

            // Calculate the 10% overlap relative to the main widget
            double overlapX = main.Width * 0.10;
            double overlapY = main.Height * 0.10;

            var workArea = SystemParameters.WorkArea;

            // Priority 1: Bottom-Right
            double brX = (main.Left + main.Width) - overlapX;
            double brY = (main.Top + main.Height) - overlapY;
            if (brX + fW <= workArea.Right && brY + fH <= workArea.Bottom)
            {
                floatingWindow.Left = brX; floatingWindow.Top = brY; return;
            }

            // Priority 2: Bottom-Left
            double blX = main.Left - fW + overlapX;
            double blY = (main.Top + main.Height) - overlapY;
            if (blX >= workArea.Left && blY + fH <= workArea.Bottom)
            {
                floatingWindow.Left = blX; floatingWindow.Top = blY; return;
            }

            // Priority 3: Top-Left
            double tlX = main.Left - fW + overlapX;
            double tlY = main.Top - fH + overlapY;
            if (tlX >= workArea.Left && tlY >= workArea.Top)
            {
                floatingWindow.Left = tlX; floatingWindow.Top = tlY; return;
            }

            // Priority 4: Top-Right
            double trX = (main.Left + main.Width) - overlapX;
            double trY = main.Top - fH + overlapY;
            if (trX + fW <= workArea.Right && trY >= workArea.Top)
            {
                floatingWindow.Left = trX; floatingWindow.Top = trY; return;
            }

            // Fallback: If no corner has perfect space, start at bottom-right 
            // but clamp it strictly inside the screen boundaries so it doesn't get lost.
            floatingWindow.Left = Math.Max(workArea.Left, Math.Min(brX, workArea.Right - fW));
            floatingWindow.Top = Math.Max(workArea.Top, Math.Min(brY, workArea.Bottom - fH));
        }
    }
}
