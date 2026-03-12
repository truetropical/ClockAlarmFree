using System;
using System.Windows;
using System.Windows.Media;
using MessageBox = System.Windows.MessageBox;

namespace ClockAlarmWidget.App
{
    public partial class CustomColourDialog : Window
    {
        public Color SelectedBgColor { get; private set; }
        public Color SelectedTextColor { get; private set; }
        public Action<Color, Color>? LivePreview { get; set; }

        public CustomColourDialog(Color currentBg, Color currentText)
        {
            InitializeComponent();
            BgColorPicker.SelectedColor = currentBg;
            TextColorPicker.SelectedColor = currentText;
            UpdatePreview(currentBg, currentText);
        }

        private void ColorPicker_Changed(object sender,
            RoutedPropertyChangedEventArgs<Color?> e)
        {
            if (BgColorPicker?.SelectedColor == null ||
                TextColorPicker?.SelectedColor == null) return;

            var bg = BgColorPicker.SelectedColor.Value;
            var text = TextColorPicker.SelectedColor.Value;

            UpdatePreview(bg, text);
            LivePreview?.Invoke(bg, text);
        }

        private void UpdatePreview(Color bg, Color text)
        {
            if (PreviewBorder == null || PreviewText == null) return;
            PreviewBorder.Background = new SolidColorBrush(bg);
            PreviewText.Foreground = new SolidColorBrush(text);
        }

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            if (BgColorPicker.SelectedColor == null ||
                TextColorPicker.SelectedColor == null)
            {
                MessageBox.Show("Please select both colours.", "Missing Colour");
                return;
            }
            SelectedBgColor = BgColorPicker.SelectedColor.Value;
            SelectedTextColor = TextColorPicker.SelectedColor.Value;
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;
    }
}