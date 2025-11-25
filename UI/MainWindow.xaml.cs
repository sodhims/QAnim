using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using QueueAnimation.Animation;
using QueueAnimation.Configuration;
using QueueAnimation.Core;
using QueueAnimation.Dashboard;

namespace QueueAnimation.UI
{
    public partial class MainWindow : Window
    {
        private QueueSystem _queueSystem = null!;
        private SimulationConfig _simConfig = null!;
        private ViewConfig _viewConfig = null!;
        private string _inputsFolder = "Inputs";
        private DashboardServer? _dashboardServer;
        
        private bool _isPaused;
        private FileSystemWatcher? _configWatcher;
        private bool _configChanged;
        private DateTime _lastConfigChange = DateTime.MinValue;

        public MainWindow()
        {
            InitializeComponent();
            
            Logger.Initialize("Logs");
            Logger.Info("Application started");
            
            LoadConfigs();
            InitializeSystem();
            SetupConfigWatcher();
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // F5 or Ctrl+R to reload config
            if (e.Key == System.Windows.Input.Key.F5 || 
                (e.Key == System.Windows.Input.Key.R && e.KeyboardDevice.Modifiers == System.Windows.Input.ModifierKeys.Control))
            {
                string keyPressed = e.Key == System.Windows.Input.Key.F5 ? "F5" : "Ctrl+R";
                Logger.Info($"=== KEYBOARD SHORTCUT PRESSED: {keyPressed} ===");
                Logger.Info($"Calling ReloadConfigButton_Click...");
                ReloadConfigButton_Click(this, new RoutedEventArgs());
                e.Handled = true;
                Logger.Info($"After ReloadConfigButton_Click");
            }
            // F1 for help
            else if (e.Key == System.Windows.Input.Key.F1)
            {
                Logger.Info("Keyboard shortcut pressed: F1");
                Documentation_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private void SetupConfigWatcher()
        {
            try
            {
                string fullPath = System.IO.Path.GetFullPath(_inputsFolder);
                if (Directory.Exists(fullPath))
                {
                    _configWatcher = new FileSystemWatcher(fullPath)
                    {
                        Filter = "*.json",
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                        EnableRaisingEvents = true
                    };
                    _configWatcher.Changed += OnConfigFileChanged;
                    Logger.UIInfo($"Config watcher started on {fullPath}");
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Failed to setup config watcher", ex);
            }
        }

        private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
        {
            // Debounce - ignore rapid consecutive events
            if ((DateTime.Now - _lastConfigChange).TotalMilliseconds < 500)
                return;
            _lastConfigChange = DateTime.Now;
            
            _configChanged = true;
            Logger.UIInfo($"Config file changed: {e.Name}");
            
            Dispatcher.Invoke(() =>
            {
                if (_isPaused)
                {
                    StatusText.Text = "Config changed - Resume to apply";
                }
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            Logger.Info("Application closing");
            _queueSystem?.Stop();
            _dashboardServer?.Dispose();
            _configWatcher?.Dispose();
            
            // Save view config on exit
            ConfigManager.SaveViewConfig(_viewConfig);
            
            Logger.Close();
            base.OnClosed(e);
        }

        private void LoadConfigs()
        {
            _simConfig = ConfigManager.LoadSimulationConfig();
            _viewConfig = ConfigManager.LoadViewConfig();
            
            // Log queue names for debugging
            Logger.Info("Loaded config with queues:");
            foreach (var q in _simConfig.Queues)
            {
                Logger.Info($"  Queue {q.Id}: '{q.Name}' ({q.NumberOfServers} servers, {q.Discipline})");
            }
            
            // Update UI to match view config (speed = 1/multiplier)
            double speed = 1.0 / Math.Max(0.01, _viewConfig.AnimationSpeed);
            AnimationSpeedSlider.Value = Math.Min(100, Math.Max(1, speed));
            
            ConfigFileText.Text = "Config: Inputs/simulation_config.json";
            _configChanged = false;
        }

        private void InitializeSystem()
        {
            _queueSystem = new QueueSystem(AnimationCanvas);
            _queueSystem.LoadConfig(_simConfig, _viewConfig);
            
            _queueSystem.StatusChanged += UpdateStatus;
            
            _queueSystem.Initialize();
            
            StatsGrid.ItemsSource = _queueSystem.QueueStats;
            
            BuildCategoryColorControls();
            UpdateStatus();
            
            // Initialize dashboard if enabled
            InitializeDashboard();
        }

        private void InitializeDashboard()
        {
            try
            {
                if (_simConfig.Dashboard.Enabled)
                {
                    _dashboardServer = new DashboardServer(_simConfig.Dashboard, GetMetricsJson);
                    _dashboardServer.Start();
                    Logger.Info($"Dashboard enabled at {_simConfig.Dashboard.ServerUrl}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to initialize dashboard: {ex.Message}");
            }
        }

        private string GetMetricsJson()
        {
            try
            {
                var metrics = new
                {
                    system = new
                    {
                        totalJobsCreated = _queueSystem.SystemStats.TotalJobsCreated,
                        totalJobsCompleted = _queueSystem.SystemStats.TotalJobsCompleted,
                        jobsInSystem = _queueSystem.SystemStats.JobsInSystem,
                        simulationTime = _queueSystem.GetSimulationTime()
                    },
                    queues = _queueSystem.QueueStats.Select(q => new
                    {
                        name = q.QueueName,
                        currentLength = q.CurrentLength,
                        capacity = q.Capacity,
                        jobsProcessed = q.JobsProcessed,
                        avgServiceTime = q.AvgServiceTime,
                        avgWaitTime = q.AvgWaitTime,
                        avgTimeInSystem = q.AvgTimeInSystem,
                        maxLength = q.MaxLength
                    }).ToList(),
                    performance = new
                    {
                        throughput = _queueSystem.GetSimulationTime() > 0 
                            ? _queueSystem.SystemStats.TotalJobsCompleted / (_queueSystem.GetSimulationTime() / 1000.0) 
                            : 0.0,
                        utilization = _queueSystem.QueueStats.Any() 
                            ? _queueSystem.QueueStats.Average(q => q.CurrentLength > 0 ? 100.0 : 0.0) 
                            : 0.0,
                        avgWaitTime = _queueSystem.QueueStats.Any(q => q.JobsProcessed > 0)
                            ? _queueSystem.QueueStats.Where(q => q.JobsProcessed > 0).Average(q => q.AvgWaitTime)
                            : 0.0,
                        avgTimeInSystem = _queueSystem.QueueStats.Any(q => q.JobsProcessed > 0)
                            ? _queueSystem.QueueStats.Where(q => q.JobsProcessed > 0).Average(q => q.AvgTimeInSystem)
                            : 0.0
                    }
                };

                return JsonSerializer.Serialize(metrics, new JsonSerializerOptions { WriteIndented = true });
            }
            catch (Exception ex)
            {
                Logger.Error($"Error generating metrics JSON: {ex.Message}");
                return "{}";
            }
        }

        private void BuildCategoryColorControls()
        {
            CategoryColorsPanel.Items.Clear();
            
            foreach (var category in _queueSystem.GetCategories())
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 0, 10, 0) };
                
                var label = new TextBlock 
                { 
                    Text = category, 
                    VerticalAlignment = VerticalAlignment.Center,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 5, 0)
                };
                
                var colorRect = new Rectangle
                {
                    Width = 20,
                    Height = 20,
                    Fill = new SolidColorBrush(_queueSystem.GetCategoryColor(category)),
                    Stroke = Brushes.Gray,
                    StrokeThickness = 1,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = category
                };
                
                colorRect.MouseLeftButtonUp += ColorRect_Click;
                
                panel.Children.Add(label);
                panel.Children.Add(colorRect);
                
                CategoryColorsPanel.Items.Add(panel);
            }
        }

        private void ColorRect_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is Rectangle rect && rect.Tag is string category)
            {
                // Simple color picker - cycle through some colors
                var currentColor = _queueSystem.GetCategoryColor(category);
                var colors = new[] { Colors.Red, Colors.Green, Colors.Blue, Colors.Orange, 
                    Colors.Purple, Colors.Teal, Colors.Gold, Colors.DeepPink, Colors.Crimson };
                
                int currentIndex = Array.FindIndex(colors, c => 
                    c.R == currentColor.R && c.G == currentColor.G && c.B == currentColor.B);
                var newColor = colors[(currentIndex + 1) % colors.Length];
                
                _queueSystem.UpdateCategoryColor(category, newColor);
                rect.Fill = new SolidColorBrush(newColor);
                
                Logger.Info($"Category '{category}' color changed to {newColor}");
            }
        }

        private void UpdateStatus()
        {
            Dispatcher.Invoke(() =>
            {
                if (!_isPaused)
                {
                    StatusText.Text = _queueSystem.GetStatus();
                }
                TotalCreatedText.Text = $"Created: {_queueSystem.SystemStats.TotalJobsCreated}";
                TotalCompletedText.Text = $"Completed: {_queueSystem.SystemStats.TotalJobsCompleted}";
                TotalReroutesText.Text = $"Reroutes: {_queueSystem.SystemStats.TotalReroutes}";
                JobsInSystemText.Text = $"In System: {_queueSystem.SystemStats.JobsInSystem}";
                JobsRejectedText.Text = $"Rejected (No Path): {_queueSystem.SystemStats.JobsRejectedNoPath}";
                
                // Highlight if there are rejected jobs
                JobsRejectedText.Foreground = _queueSystem.SystemStats.JobsRejectedNoPath > 0 
                    ? System.Windows.Media.Brushes.Red 
                    : System.Windows.Media.Brushes.Gray;
            });
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            Logger.Info("Start button clicked");
            if (!_queueSystem.IsRunning)
            {
                StartButton.IsEnabled = false;
                PauseButton.IsEnabled = true;
                StopButton.IsEnabled = true;
                ResetButton.IsEnabled = false;
                ReloadConfigButton.IsEnabled = false;
                _isPaused = false;
                PauseButton.Content = "Pause";
                _queueSystem.Start();
            }
        }

        private void PauseButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isPaused)
            {
                // Resume
                Logger.Info("Resume button clicked");
                
                // Check if config changed while paused
                if (_configChanged)
                {
                    var result = MessageBox.Show(
                        "Configuration files have changed. Apply new configuration?\n\n" +
                        "Yes = Reset and apply new config\n" +
                        "No = Continue with current config",
                        "Configuration Changed",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        Logger.Info("Applying changed configuration");
                        _queueSystem.Stop();
                        LoadConfigs();
                        _queueSystem.LoadConfig(_simConfig, _viewConfig);
                        _queueSystem.Reset();
                        BuildCategoryColorControls();
                        _queueSystem.Start();
                    }
                    _configChanged = false;
                }
                
                _queueSystem.Resume();
                _isPaused = false;
                PauseButton.Content = "Pause";
                StatusText.Text = _queueSystem.GetStatus();
            }
            else
            {
                // Pause
                Logger.Info("Pause button clicked");
                _queueSystem.Pause();
                _isPaused = true;
                PauseButton.Content = "Resume";
                StatusText.Text = _configChanged ? "PAUSED - Config changed" : "PAUSED";
            }
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            Logger.Info("Stop button clicked");
            _queueSystem.Stop();
            _isPaused = false;
            PauseButton.Content = "Pause";
            StartButton.IsEnabled = true;
            PauseButton.IsEnabled = false;
            StopButton.IsEnabled = false;
            ResetButton.IsEnabled = true;
            ReloadConfigButton.IsEnabled = true;
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            Logger.Info("Reset button clicked");
            _isPaused = false;
            PauseButton.Content = "Pause";
            _queueSystem.Reset();
            StartButton.IsEnabled = true;
            PauseButton.IsEnabled = false;
            StopButton.IsEnabled = false;
            ResetButton.IsEnabled = true;
            ReloadConfigButton.IsEnabled = true;
            UpdateStatus();
        }

        private void ReloadConfigButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.Info("=== RELOAD CONFIG BUTTON CLICKED ===");
                
                if (_queueSystem.IsRunning)
                {
                    Logger.Warn("Cannot reload - simulation is running");
                    MessageBox.Show("Stop the simulation before reloading config.", "Info", 
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                Logger.Info("Step 1: Loading configs from file...");
                LoadConfigs();
                
                Logger.Info("Step 2: Applying config to QueueSystem...");
                _queueSystem.LoadConfig(_simConfig, _viewConfig);
                
                Logger.Info("Step 3: Resetting QueueSystem...");
                _queueSystem.Reset();
                
                Logger.Info("Step 4: Updating UI...");
                StatsGrid.ItemsSource = _queueSystem.QueueStats;
                BuildCategoryColorControls();
                UpdateStatus();
                
                Logger.Info("=== RELOAD COMPLETE ===");
                MessageBox.Show("Configuration reloaded.", "Info", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Logger.Error($"Error reloading config: {ex.Message}");
                Logger.Error($"Stack trace: {ex.StackTrace}");
                MessageBox.Show($"Error reloading config: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadLayoutButton_Click(object sender, RoutedEventArgs e)
        {
            Logger.Info("Load layout button clicked");
            
            if (_queueSystem.IsRunning)
            {
                MessageBox.Show("Stop the simulation before loading a layout.", "Info", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select Layout Configuration",
                Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                DefaultExt = ".json"
            };
            
            if (dialog.ShowDialog() == true)
            {
                var layoutConfig = ConfigManager.LoadLayoutConfig(dialog.FileName);
                
                if (layoutConfig != null)
                {
                    // Apply layout to view config
                    _viewConfig.Layout = layoutConfig;
                    _viewConfig.Layout.Enabled = true;
                    
                    // Reload the system with new layout
                    _queueSystem.LoadConfig(_simConfig, _viewConfig);
                    _queueSystem.Reset();
                    
                    StatsGrid.ItemsSource = _queueSystem.QueueStats;
                    BuildCategoryColorControls();
                    UpdateStatus();
                    
                    string fileName = System.IO.Path.GetFileName(dialog.FileName);
                    StatusText.Text = $"Layout loaded: {fileName}";
                    Logger.Info($"Layout loaded from {dialog.FileName}");
                    
                    MessageBox.Show($"Layout '{fileName}' loaded successfully.\n\nQueues and paths will use the layout positions.", 
                        "Layout Loaded", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("Failed to load layout configuration. Check the log for details.", 
                        "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void AnimationSpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_queueSystem != null && AnimationSpeedLabel != null)
            {
                // Speed: slider value directly represents speed multiplier
                // 1 = normal speed, 100 = 100x faster (shorter delays)
                double displaySpeed = Math.Max(1, e.NewValue);
                double speedMultiplier = 1.0 / displaySpeed; // Lower multiplier = faster
                
                _queueSystem.AnimationSpeedMultiplier = speedMultiplier;
                AnimationSpeedLabel.Text = $"{displaySpeed:F0}x";
                
                _viewConfig.AnimationSpeed = speedMultiplier;
            }
        }

        private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (CanvasScaleTransform != null && ZoomLabel != null)
            {
                double zoomPercent = e.NewValue;
                double scale = zoomPercent / 100.0;
                
                CanvasScaleTransform.ScaleX = scale;
                CanvasScaleTransform.ScaleY = scale;
                ZoomLabel.Text = $"{zoomPercent:F0}%";
            }
        }

        // Menu Handlers
        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void PartsEditor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_queueSystem.IsRunning)
                {
                    MessageBox.Show("Stop the simulation before editing parts.", "Info",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                Logger.UIInfo("Opening Parts Editor");
                var editor = new PartsEditorWindow(_simConfig, (updatedConfig) =>
                {
                    // Save the updated config
                    _simConfig = updatedConfig;
                    ConfigManager.SaveSimulationConfig(updatedConfig);
                    
                    // Reload the simulation
                    _queueSystem.LoadConfig(_simConfig, _viewConfig);
                    _queueSystem.Reset();
                    
                    StatsGrid.ItemsSource = _queueSystem.QueueStats;
                    BuildCategoryColorControls();
                    UpdateStatus();
                    
                    Logger.Info("Parts configuration updated and simulation reloaded");
                });
                editor.Owner = this;
                editor.ShowDialog();
                Logger.UIInfo("Parts Editor closed");
            }
            catch (Exception ex)
            {
                Logger.UIError("Parts Editor crashed", ex);
                MessageBox.Show($"Error opening Parts Editor:\n{ex.Message}\n\nCheck UI log for details.",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void JsonEditor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Logger.UIInfo("Opening JSON Editor");
                var editor = new JsonEditorWindow(_inputsFolder);
                editor.Owner = this;
                editor.ShowDialog();
                Logger.UIInfo("JSON Editor closed");
            }
            catch (Exception ex)
            {
                Logger.UIError("JSON Editor crashed", ex);
                MessageBox.Show($"Error opening JSON Editor:\n{ex.Message}\n\nCheck UI log for details.", 
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LayoutEditor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string? editorPath = null;
                
                // First check saved path from previous browse
                if (!string.IsNullOrEmpty(_viewConfig.LayoutEditorPath) && File.Exists(_viewConfig.LayoutEditorPath))
                {
                    editorPath = _viewConfig.LayoutEditorPath;
                    Logger.UIInfo($"Using saved Layout Editor path: {editorPath}");
                }
                else
                {
                    // Look for LayoutEditor.exe in common locations
                    string[] searchPaths = new[]
                    {
                        "LayoutEditor.exe",
                        System.IO.Path.Combine("..", "LayoutEditor", "LayoutEditor.exe"),
                        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LayoutEditor.exe"),
                        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "LayoutEditor", "bin", "Debug", "net6.0-windows", "LayoutEditor.exe"),
                        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "LayoutEditor", "bin", "Debug", "net6.0-windows", "LayoutEditor.exe")
                    };
                    
                    editorPath = searchPaths.FirstOrDefault(File.Exists);
                }
                
                if (editorPath != null)
                {
                    Logger.UIInfo($"Launching Layout Editor: {editorPath}");
                    Process.Start(new ProcessStartInfo(editorPath) { UseShellExecute = true });
                }
                else
                {
                    // Layout Editor not found - ask user to locate it
                    var result = MessageBox.Show(
                        "Layout Editor not found in default locations.\n\n" +
                        "Would you like to browse for LayoutEditor.exe?",
                        "Layout Editor", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        var dialog = new Microsoft.Win32.OpenFileDialog
                        {
                            Title = "Locate Layout Editor",
                            Filter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*",
                            FileName = "LayoutEditor.exe"
                        };
                        
                        if (dialog.ShowDialog() == true)
                        {
                            Logger.UIInfo($"Launching Layout Editor: {dialog.FileName}");
                            Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                            
                            // Save the path for next time
                            _viewConfig.LayoutEditorPath = dialog.FileName;
                            ConfigManager.SaveViewConfig(_viewConfig);
                            Logger.UIInfo($"Saved Layout Editor path for future use");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Failed to launch Layout Editor", ex);
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DashboardSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new DashboardSettingsWindow(_simConfig.Dashboard, (updatedConfig) =>
                {
                    _simConfig.Dashboard = updatedConfig;
                    ConfigManager.SaveSimulationConfig(_simConfig);
                    Logger.Info("Dashboard settings saved");
                });
                dialog.Owner = this;
                dialog.ShowDialog();
            }
            catch (Exception ex)
            {
                Logger.UIError("Dashboard Settings error", ex);
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void QueueSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new QueueSettingsWindow(_simConfig);
                dialog.Owner = this;
                var result = dialog.ShowDialog();
                
                if (result == true)
                {
                    ConfigManager.SaveSimulationConfig(_simConfig);
                    Logger.Info("Queue settings saved");
                    MessageBox.Show("Queue settings saved. Press Ctrl+R to reload and apply changes.", 
                        "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Queue Settings error", ex);
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TransporterSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new TransporterSettingsWindow(_simConfig.Transporters);
                dialog.Owner = this;
                var result = dialog.ShowDialog();
                
                if (result == true)
                {
                    ConfigManager.SaveSimulationConfig(_simConfig);
                    Logger.Info("Transporter settings saved");
                    MessageBox.Show("Transporter settings saved. Press Ctrl+R to reload and apply changes.", 
                        "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                Logger.UIError("Transporter Settings error", ex);
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenInputsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string fullPath = System.IO.Path.GetFullPath(_inputsFolder);
                if (Directory.Exists(fullPath))
                {
                    Process.Start("explorer.exe", fullPath);
                }
                else
                {
                    MessageBox.Show($"Folder not found: {fullPath}", "Error", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error opening folder: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenLogsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string fullPath = System.IO.Path.GetFullPath("Logs");
                if (Directory.Exists(fullPath))
                {
                    Process.Start("explorer.exe", fullPath);
                }
                else
                {
                    MessageBox.Show($"Folder not found: {fullPath}", "Error", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error opening folder: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void About_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(
                "Job Queue Simulation\n\n" +
                "A visual simulation of jobs flowing through\n" +
                "multiple service queues with configurable\n" +
                "routing probabilities.\n\n" +
                "Configuration files are in the Inputs folder.\n" +
                "Use Tools > Parts Editor or JSON Editor to modify them.\n\n" +
                "Press F1 or Help > Documentation for detailed help.",
                "About",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void Documentation_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var helpWindow = new HelpWindow();
                helpWindow.Owner = this;
                helpWindow.Show();
            }
            catch (Exception ex)
            {
                Logger.UIError("Failed to open help", ex);
                MessageBox.Show($"Error opening help: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
