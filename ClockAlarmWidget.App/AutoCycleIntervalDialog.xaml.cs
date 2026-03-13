using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace ClockAlarmWidget.App
{
    public partial class AutoCycleIntervalDialog : Window
    {
        public int ResultSeconds { get; private set; }

        public AutoCycleIntervalDialog(int currentSeconds)
        {
            InitializeComponent();
            IntervalBox.Text = currentSeconds.ToString();
            IntervalBox.SelectAll();
            IntervalBox.Focus();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(IntervalBox.Text, out int val) || val < 30)
            {
                MessageBox.Show(
                    "Please enter a whole number of 30 or more seconds.",
                    "Invalid Interval",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                IntervalBox.Focus();
                IntervalBox.SelectAll();
                return;
            }
            ResultSeconds = val;
            DialogResult  = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
            => DialogResult = false;

        private void NumericOnly_PreviewTextInput(object sender, TextCompositionEventArgs e)
            => e.Handled = !e.Text.All(char.IsDigit);
    }
}
