using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClockAlarmWidget.App
{
    public partial class CustomDateFormatDialog : Window
    {
        // ── Default format used by Reset button ───────────────────────
        private const string DefaultFormat = "dddd, d MMMM yyyy";

        // ── Result exposed to caller ──────────────────────────────────
        public string ResultFormat { get; private set; } = DefaultFormat;

        public CustomDateFormatDialog(string currentFormat)
        {
            InitializeComponent();
            FormatBox.Text = string.IsNullOrWhiteSpace(currentFormat)
                ? DefaultFormat
                : currentFormat;

            // Caret to end so the user can immediately append tokens
            FormatBox.CaretIndex = FormatBox.Text.Length;
            UpdatePreview(FormatBox.Text);
        }

        // ════════════════════════════════════════════════════════════════
        // Token insertion
        // ════════════════════════════════════════════════════════════════
        private void Token_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            var token = btn.Tag?.ToString() ?? "";
            InsertAtCursor(token);
            FormatBox.Focus();
        }

        private void InsertAtCursor(string text)
        {
            int caret = FormatBox.CaretIndex;
            int selLen = FormatBox.SelectionLength;

            // Replace any selection, otherwise insert at caret
            FormatBox.Text = FormatBox.Text.Remove(caret, selLen).Insert(caret, text);
            FormatBox.CaretIndex = caret + text.Length;
        }

        // ════════════════════════════════════════════════════════════════
        // Live preview
        // ════════════════════════════════════════════════════════════════
        private void FormatBox_TextChanged(object sender, TextChangedEventArgs e)
            => UpdatePreview(FormatBox.Text);

        private void UpdatePreview(string fmt)
        {
            if (PreviewLabel == null) return;

            if (string.IsNullOrWhiteSpace(fmt))
            {
                PreviewLabel.Text       = "(empty)";
                PreviewLabel.Foreground = Brushes.Gray;
                HideError();
                return;
            }

            try
            {
                var result = DateTime.Now.ToString(fmt);
                PreviewLabel.Text       = result;
                PreviewLabel.Foreground = SystemColors.ControlTextBrush;
                HideError();
            }
            catch (FormatException ex)
            {
                PreviewLabel.Text       = "(invalid format)";
                PreviewLabel.Foreground = Brushes.Gray;
                ShowError($"Format error: {ex.Message}");
            }
        }

        private void ShowError(string message)
        {
            ErrorLabel.Text       = message;
            ErrorLabel.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            ErrorLabel.Text       = "";
            ErrorLabel.Visibility = Visibility.Collapsed;
        }

        // ════════════════════════════════════════════════════════════════
        // Clear / Reset
        // ════════════════════════════════════════════════════════════════
        private void ClearFormat_Click(object sender, RoutedEventArgs e)
        {
            FormatBox.Text       = "";
            FormatBox.CaretIndex = 0;
            FormatBox.Focus();
        }

        private void ResetFormat_Click(object sender, RoutedEventArgs e)
        {
            FormatBox.Text       = DefaultFormat;
            FormatBox.CaretIndex = FormatBox.Text.Length;
            FormatBox.Focus();
        }

        // ════════════════════════════════════════════════════════════════
        // Apply / Cancel
        // ════════════════════════════════════════════════════════════════
        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            var fmt = FormatBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(fmt))
            {
                MessageBox.Show(
                    "Format string cannot be empty.\n\nUse the token buttons or type a format directly.",
                    "Empty Format",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                FormatBox.Focus();
                return;
            }

            // Validate by attempting to format the current date
            try
            {
                _ = DateTime.Now.ToString(fmt);
            }
            catch
            {
                MessageBox.Show(
                    "The format string contains an error.\n\nFix it or use Reset to return to the default.",
                    "Invalid Format",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                FormatBox.Focus();
                return;
            }

            ResultFormat = fmt;
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;
    }
}
