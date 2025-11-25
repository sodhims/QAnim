using System.Windows;
using QueueAnimation.Configuration;

namespace QueueAnimation.UI
{
    public partial class DashboardSettingsWindow : Window
    {
        private readonly DashboardConfig _config;
        private readonly System.Action<DashboardConfig> _onSave;

        public DashboardSettingsWindow(DashboardConfig config, System.Action<DashboardConfig> onSave)
        {
            InitializeComponent();
            _config = config;
            _onSave = onSave;
            
            LoadSettings();
        }

        private void LoadSettings()
        {
            EnabledCheckBox.IsChecked = _config.Enabled;
            ServerUrlTextBox.Text = _config.ServerUrl;
            RefreshIntervalTextBox.Text = _config.RefreshIntervalMs.ToString();
            ShowWaitTimeCheckBox.IsChecked = _config.ShowWaitTime;
            ShowUtilizationCheckBox.IsChecked = _config.ShowUtilization;
            ShowThroughputCheckBox.IsChecked = _config.ShowThroughput;
            ShowQueueLengthCheckBox.IsChecked = _config.ShowQueueLength;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            _config.Enabled = EnabledCheckBox.IsChecked == true;
            _config.ServerUrl = ServerUrlTextBox.Text;
            
            if (int.TryParse(RefreshIntervalTextBox.Text, out var interval))
            {
                _config.RefreshIntervalMs = System.Math.Max(100, interval);
            }
            
            _config.ShowWaitTime = ShowWaitTimeCheckBox.IsChecked == true;
            _config.ShowUtilization = ShowUtilizationCheckBox.IsChecked == true;
            _config.ShowThroughput = ShowThroughputCheckBox.IsChecked == true;
            _config.ShowQueueLength = ShowQueueLengthCheckBox.IsChecked == true;
            
            _onSave(_config);
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
