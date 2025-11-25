using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QueueAnimation.Configuration;

namespace QueueAnimation.UI
{
    public partial class TransporterSettingsWindow : Window
    {
        private TransporterSystemConfig _config;
        private ObservableCollection<TransporterViewModel> _transporters = new();
        private TransporterViewModel? _selectedTransporter;
        private bool _isLoading;
        private bool _isDirty;

        public TransporterSettingsWindow(TransporterSystemConfig config)
        {
            InitializeComponent();
            _config = config;
            LoadFromConfig();
        }

        private void LoadFromConfig()
        {
            _isLoading = true;
            
            EnableTransportersCheckBox.IsChecked = _config.Enabled;
            DefaultSpeedTextBox.Text = _config.DefaultSpeed.ToString("F0");
            LoadUnloadTimeTextBox.Text = _config.LoadUnloadTimeMs.ToString();
            
            _transporters.Clear();
            foreach (var tc in _config.Transporters)
            {
                _transporters.Add(new TransporterViewModel
                {
                    Id = tc.Id,
                    Name = tc.Name,
                    HomeX = tc.HomeX,
                    HomeY = tc.HomeY,
                    Speed = tc.Speed,
                    Capacity = tc.Capacity,
                    Mode = tc.Mode,
                    Color = tc.Color,
                    Width = tc.Width,
                    Height = tc.Height,
                    Enabled = tc.Enabled,
                    ServiceableNodes = string.Join(", ", tc.ServiceableNodes),
                    Waypoints = new ObservableCollection<WaypointViewModel>(
                        tc.RovingPath.Select(w => new WaypointViewModel 
                        { 
                            X = w.X, 
                            Y = w.Y, 
                            DwellTimeMs = w.DwellTimeMs, 
                            NodeId = w.NodeId ?? "" 
                        }))
                });
            }
            
            TransporterListBox.ItemsSource = _transporters;
            
            if (_transporters.Count > 0)
            {
                TransporterListBox.SelectedIndex = 0;
            }
            
            _isLoading = false;
            _isDirty = false;
        }

        private void SaveToConfig()
        {
            if (double.TryParse(DefaultSpeedTextBox.Text, out var defaultSpeed))
                _config.DefaultSpeed = defaultSpeed;
            
            if (int.TryParse(LoadUnloadTimeTextBox.Text, out var loadTime))
                _config.LoadUnloadTimeMs = loadTime;
            
            _config.Enabled = EnableTransportersCheckBox.IsChecked ?? false;
            
            _config.Transporters.Clear();
            foreach (var vm in _transporters)
            {
                _config.Transporters.Add(new TransporterConfig
                {
                    Id = vm.Id,
                    Name = vm.Name,
                    HomeX = vm.HomeX,
                    HomeY = vm.HomeY,
                    Speed = vm.Speed,
                    Capacity = vm.Capacity,
                    Mode = vm.Mode,
                    Color = vm.Color,
                    Width = vm.Width,
                    Height = vm.Height,
                    Enabled = vm.Enabled,
                    ServiceableNodes = ParseServiceableNodes(vm.ServiceableNodes),
                    RovingPath = vm.Waypoints.Select(w => new TransporterWaypoint
                    {
                        X = w.X,
                        Y = w.Y,
                        DwellTimeMs = w.DwellTimeMs,
                        NodeId = string.IsNullOrEmpty(w.NodeId) ? null : w.NodeId
                    }).ToList()
                });
            }
            
            _isDirty = false;
        }

        private List<string> ParseServiceableNodes(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return new List<string>();
            
            return input.Split(',')
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();
        }

        private void TransporterListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            SaveCurrentTransporter();
            
            _selectedTransporter = TransporterListBox.SelectedItem as TransporterViewModel;
            
            if (_selectedTransporter == null)
            {
                DetailsPanel.IsEnabled = false;
                return;
            }
            
            _isLoading = true;
            DetailsPanel.IsEnabled = true;
            
            NameTextBox.Text = _selectedTransporter.Name;
            EnabledCheckBox.IsChecked = _selectedTransporter.Enabled;
            ColorTextBox.Text = _selectedTransporter.Color;
            UpdateColorPreview(_selectedTransporter.Color);
            
            // Set mode
            ModeComboBox.SelectedIndex = _selectedTransporter.Mode switch
            {
                "Homing" => 1,
                "Roving" => 2,
                _ => 0
            };
            
            HomeXTextBox.Text = _selectedTransporter.HomeX.ToString("F0");
            HomeYTextBox.Text = _selectedTransporter.HomeY.ToString("F0");
            SpeedTextBox.Text = _selectedTransporter.Speed.ToString("F0");
            CapacityTextBox.Text = _selectedTransporter.Capacity.ToString();
            WidthTextBox.Text = _selectedTransporter.Width.ToString("F0");
            HeightTextBox.Text = _selectedTransporter.Height.ToString("F0");
            ServiceNodesTextBox.Text = _selectedTransporter.ServiceableNodes;
            
            WaypointsDataGrid.ItemsSource = _selectedTransporter.Waypoints;
            
            UpdateRovingPathVisibility();
            
            _isLoading = false;
        }

        private void SaveCurrentTransporter()
        {
            if (_selectedTransporter == null || _isLoading) return;
            
            _selectedTransporter.Name = NameTextBox.Text;
            _selectedTransporter.Enabled = EnabledCheckBox.IsChecked ?? true;
            _selectedTransporter.Color = ColorTextBox.Text;
            
            _selectedTransporter.Mode = ModeComboBox.SelectedIndex switch
            {
                1 => "Homing",
                2 => "Roving",
                _ => "OnDemand"
            };
            
            if (double.TryParse(HomeXTextBox.Text, out var hx)) _selectedTransporter.HomeX = hx;
            if (double.TryParse(HomeYTextBox.Text, out var hy)) _selectedTransporter.HomeY = hy;
            if (double.TryParse(SpeedTextBox.Text, out var sp)) _selectedTransporter.Speed = sp;
            if (int.TryParse(CapacityTextBox.Text, out var cap)) _selectedTransporter.Capacity = cap;
            if (double.TryParse(WidthTextBox.Text, out var w)) _selectedTransporter.Width = w;
            if (double.TryParse(HeightTextBox.Text, out var h)) _selectedTransporter.Height = h;
            
            _selectedTransporter.ServiceableNodes = ServiceNodesTextBox.Text;
            
            // Refresh list display
            var idx = TransporterListBox.SelectedIndex;
            TransporterListBox.ItemsSource = null;
            TransporterListBox.ItemsSource = _transporters;
            TransporterListBox.SelectedIndex = idx;
        }

        private void AddTransporter_Click(object sender, RoutedEventArgs e)
        {
            var newId = _transporters.Count > 0 ? _transporters.Max(t => t.Id) + 1 : 0;
            
            var newTransporter = new TransporterViewModel
            {
                Id = newId,
                Name = $"AGV-{newId + 1}",
                HomeX = 100,
                HomeY = 100,
                Speed = 100,
                Capacity = 1,
                Mode = "OnDemand",
                Color = "#808080",
                Width = 32,
                Height = 32,
                Enabled = true,
                ServiceableNodes = "",
                Waypoints = new ObservableCollection<WaypointViewModel>()
            };
            
            _transporters.Add(newTransporter);
            TransporterListBox.SelectedItem = newTransporter;
            MarkDirty();
        }

        private void RemoveTransporter_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTransporter == null) return;
            
            var result = MessageBox.Show(
                $"Remove transporter '{_selectedTransporter.Name}'?",
                "Confirm Remove",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                _transporters.Remove(_selectedTransporter);
                _selectedTransporter = null;
                
                if (_transporters.Count > 0)
                    TransporterListBox.SelectedIndex = 0;
                else
                    DetailsPanel.IsEnabled = false;
                
                MarkDirty();
            }
        }

        private void Property_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            MarkDirty();
        }

        private void Property_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isLoading) return;
            MarkDirty();
        }

        private void EnableTransporters_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            MarkDirty();
        }

        private void ModeComboBox_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading) return;
            UpdateRovingPathVisibility();
            MarkDirty();
        }

        private void UpdateRovingPathVisibility()
        {
            var isRoving = ModeComboBox.SelectedIndex == 2;
            RovingPathLabel.Visibility = isRoving ? Visibility.Visible : Visibility.Collapsed;
            RovingPathPanel.Visibility = isRoving ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ColorTextBox_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isLoading) return;
            UpdateColorPreview(ColorTextBox.Text);
            MarkDirty();
        }

        private void ColorPreview_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // Simple color picker - cycle through preset colors
            var colors = new[] { "#808080", "#4169E1", "#32CD32", "#FFD700", "#FF6347", "#9370DB", "#20B2AA" };
            var currentIdx = Array.IndexOf(colors, ColorTextBox.Text.ToUpper());
            var nextIdx = (currentIdx + 1) % colors.Length;
            ColorTextBox.Text = colors[nextIdx];
        }

        private void UpdateColorPreview(string colorString)
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(colorString);
                ColorPreview.Fill = new SolidColorBrush(color);
            }
            catch
            {
                ColorPreview.Fill = Brushes.Gray;
            }
        }

        private void MarkDirty()
        {
            _isDirty = true;
            Title = "Transporter Settings *";
        }

        private void SaveAndClose_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentTransporter();
            SaveToConfig();
            DialogResult = true;
            Close();
        }

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentTransporter();
            SaveToConfig();
            Title = "Transporter Settings";
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (_isDirty)
            {
                var result = MessageBox.Show(
                    "You have unsaved changes. Discard them?",
                    "Unsaved Changes",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                
                if (result != MessageBoxResult.Yes) return;
            }
            
            DialogResult = false;
            Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_isDirty && DialogResult != true)
            {
                var result = MessageBox.Show(
                    "You have unsaved changes. Save before closing?",
                    "Unsaved Changes",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Warning);
                
                if (result == MessageBoxResult.Yes)
                {
                    SaveCurrentTransporter();
                    SaveToConfig();
                    DialogResult = true;
                }
                else if (result == MessageBoxResult.Cancel)
                {
                    e.Cancel = true;
                    return;
                }
            }
            
            base.OnClosing(e);
        }
    }

    /// <summary>
    /// ViewModel for transporter in settings UI
    /// </summary>
    public class TransporterViewModel : INotifyPropertyChanged
    {
        public int Id { get; set; }
        
        private string _name = "";
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }
        
        public double HomeX { get; set; }
        public double HomeY { get; set; }
        public double Speed { get; set; }
        public int Capacity { get; set; }
        public string Mode { get; set; } = "OnDemand";
        
        private string _color = "#808080";
        public string Color
        {
            get => _color;
            set 
            { 
                _color = value; 
                OnPropertyChanged(nameof(Color));
                OnPropertyChanged(nameof(ColorBrush));
            }
        }
        
        public Brush ColorBrush
        {
            get
            {
                try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(_color)); }
                catch { return Brushes.Gray; }
            }
        }
        
        public double Width { get; set; }
        public double Height { get; set; }
        
        private bool _enabled = true;
        public bool Enabled
        {
            get => _enabled;
            set 
            { 
                _enabled = value; 
                OnPropertyChanged(nameof(Enabled));
                OnPropertyChanged(nameof(DisabledVisibility));
            }
        }
        
        public Visibility DisabledVisibility => Enabled ? Visibility.Collapsed : Visibility.Visible;
        
        public string ServiceableNodes { get; set; } = "";
        public ObservableCollection<WaypointViewModel> Waypoints { get; set; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string name) => 
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>
    /// ViewModel for waypoint in settings UI
    /// </summary>
    public class WaypointViewModel
    {
        public double X { get; set; }
        public double Y { get; set; }
        public int DwellTimeMs { get; set; }
        public string NodeId { get; set; } = "";
    }
}
