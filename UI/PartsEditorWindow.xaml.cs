using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QueueAnimation.Configuration;
using QueueAnimation.Core;
using QueueAnimation.Distributions;

namespace QueueAnimation.UI
{
    public partial class PartsEditorWindow : Window
    {
        private SimulationConfig _config;
        private readonly Action<SimulationConfig> _onSave;
        private ObservableCollection<PartViewModel> _parts = new();
        private PartViewModel? _selectedPart;
        private bool _isDirty;
        private bool _isLoading;

        // Distribution types for ComboBox binding - from registry
        public List<string> DistributionOptions { get; } = new(DistributionRegistry.AvailableTypes);

        public PartsEditorWindow(SimulationConfig config, Action<SimulationConfig> onSave)
        {
            InitializeComponent();
            _config = config;
            _onSave = onSave;
            
            LoadPartsFromConfig();
            PartsListBox.ItemsSource = _parts;
            
            if (_parts.Count > 0)
            {
                PartsListBox.SelectedIndex = 0;
            }
        }

        private void LoadPartsFromConfig()
        {
            _parts.Clear();
            
            foreach (var category in _config.JobCategories)
            {
                var partVm = new PartViewModel
                {
                    Name = category.Name,
                    Color = category.Color,
                    SpawnProbability = category.SpawnProbability,
                    Priority = category.Priority,
                    DueDate = category.DueDate,
                    ExpectedProcessingTime = category.ExpectedProcessingTime,
                    RequiresTransporter = category.RequiresTransporter
                };
                
                // Load service times for each queue
                foreach (var queue in _config.Queues)
                {
                    var stVm = new ServiceTimeViewModel
                    {
                        QueueId = queue.Id,
                        QueueName = queue.Name
                    };
                    
                    if (category.QueueServiceTimes.TryGetValue(queue.Id, out var dist))
                    {
                        stVm.DistributionType = dist.Type;
                        stVm.Param1 = dist.Param1;
                        stVm.Param2 = dist.Param2;
                        stVm.Param3 = dist.Param3;
                    }
                    else
                    {
                        // Use queue defaults
                        stVm.DistributionType = "Uniform";
                        stVm.Param1 = queue.MinServiceTime;
                        stVm.Param2 = queue.MaxServiceTime;
                    }
                    stVm.UpdateDescription();
                    partVm.ServiceTimes.Add(stVm);
                }
                
                // Load setup times for each queue
                foreach (var queue in _config.Queues)
                {
                    var setupVm = new ServiceTimeViewModel
                    {
                        QueueId = queue.Id,
                        QueueName = queue.Name
                    };
                    
                    if (category.QueueSetupTimes.TryGetValue(queue.Id, out var dist))
                    {
                        setupVm.DistributionType = dist.Type;
                        setupVm.Param1 = dist.Param1;
                        setupVm.Param2 = dist.Param2;
                        setupVm.Param3 = dist.Param3;
                    }
                    else
                    {
                        // Default: no setup time
                        setupVm.DistributionType = "Constant";
                        setupVm.Param1 = 0;
                        setupVm.Param2 = 0;
                    }
                    setupVm.UpdateDescription();
                    partVm.SetupTimes.Add(setupVm);
                }
                
                // Load initial queue probabilities
                foreach (var queue in _config.Queues)
                {
                    var prob = category.InitialQueueProbabilities.TryGetValue(queue.Id, out var p) ? p : 0;
                    partVm.InitialQueueProbs.Add(new QueueProbViewModel
                    {
                        QueueId = queue.Id,
                        QueueName = queue.Name,
                        Probability = prob
                    });
                }
                
                // Load routing probabilities
                foreach (var queue in _config.Queues)
                {
                    var fromKey = queue.Id.ToString();
                    var routing = category.RoutingProbabilities.TryGetValue(fromKey, out var r) ? r : new();
                    
                    // Add routing to each other queue
                    foreach (var toQueue in _config.Queues)
                    {
                        if (toQueue.Id != queue.Id)
                        {
                            var prob = routing.TryGetValue(toQueue.Id, out var p) ? p : 0;
                            partVm.RoutingProbs.Add(new RoutingProbViewModel
                            {
                                FromQueueId = queue.Id,
                                FromQueueName = queue.Name,
                                ToQueueId = toQueue.Id,
                                ToQueueName = toQueue.Name,
                                Probability = prob
                            });
                        }
                    }
                    
                    // Add routing to Exit (-1)
                    var exitProb = routing.TryGetValue(-1, out var ep) ? ep : 0;
                    partVm.RoutingProbs.Add(new RoutingProbViewModel
                    {
                        FromQueueId = queue.Id,
                        FromQueueName = queue.Name,
                        ToQueueId = -1,
                        ToQueueName = "Exit",
                        Probability = exitProb
                    });
                }
                
                _parts.Add(partVm);
            }
        }

        private void SavePartsToConfig()
        {
            _config.JobCategories.Clear();
            
            foreach (var part in _parts)
            {
                var category = new JobCategoryConfig
                {
                    Name = part.Name,
                    Color = part.Color,
                    SpawnProbability = part.SpawnProbability,
                    Priority = part.Priority,
                    DueDate = part.DueDate,
                    ExpectedProcessingTime = part.ExpectedProcessingTime,
                    RequiresTransporter = part.RequiresTransporter
                };
                
                // Save service times
                foreach (var st in part.ServiceTimes)
                {
                    category.QueueServiceTimes[st.QueueId] = new DistributionConfig
                    {
                        Type = st.DistributionType,
                        Param1 = st.Param1,
                        Param2 = st.Param2,
                        Param3 = st.Param3
                    };
                }
                
                // Save setup times (only if non-zero)
                foreach (var setup in part.SetupTimes)
                {
                    if (setup.Param1 > 0 || setup.DistributionType != "Constant")
                    {
                        category.QueueSetupTimes[setup.QueueId] = new DistributionConfig
                        {
                            Type = setup.DistributionType,
                            Param1 = setup.Param1,
                            Param2 = setup.Param2,
                            Param3 = setup.Param3
                        };
                    }
                }
                
                // Save initial queue probabilities
                foreach (var iq in part.InitialQueueProbs)
                {
                    if (iq.Probability > 0)
                    {
                        category.InitialQueueProbabilities[iq.QueueId] = iq.Probability;
                    }
                }
                
                // Save routing probabilities
                var routingByFrom = part.RoutingProbs.GroupBy(r => r.FromQueueId);
                foreach (var group in routingByFrom)
                {
                    var dict = new Dictionary<int, double>();
                    foreach (var route in group)
                    {
                        if (route.Probability > 0)
                        {
                            dict[route.ToQueueId] = route.Probability;
                        }
                    }
                    if (dict.Count > 0)
                    {
                        category.RoutingProbabilities[group.Key.ToString()] = dict;
                    }
                }
                
                _config.JobCategories.Add(category);
            }
        }

        private void PartsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedPart = PartsListBox.SelectedItem as PartViewModel;
            
            if (_selectedPart != null)
            {
                _isLoading = true;
                DetailsPanel.Visibility = Visibility.Visible;
                
                PartNameTextBox.Text = _selectedPart.Name;
                PartColorTextBox.Text = _selectedPart.Color;
                SpawnProbTextBox.Text = _selectedPart.SpawnProbability.ToString("F3");
                UpdateColorPreview();
                
                PriorityTextBox.Text = _selectedPart.Priority.ToString();
                DueDateTextBox.Text = _selectedPart.DueDate.ToString();
                ExpectedProcTimeTextBox.Text = _selectedPart.ExpectedProcessingTime.ToString();
                RequiresTransporterCheckBox.IsChecked = _selectedPart.RequiresTransporter;
                
                ServiceTimesGrid.ItemsSource = _selectedPart.ServiceTimes;
                SetupTimesGrid.ItemsSource = _selectedPart.SetupTimes;
                InitialQueueGrid.ItemsSource = _selectedPart.InitialQueueProbs;
                
                BuildRoutingMatrix();
                
                UpdateInitialProbSum();
                UpdateRoutingSums();
                
                _isLoading = false;
            }
            else
            {
                DetailsPanel.Visibility = Visibility.Collapsed;
            }
        }

        private Dictionary<(int, int), TextBox> _routingTextBoxes = new();

        private void BuildRoutingMatrix()
        {
            RoutingMatrixGrid.Children.Clear();
            RoutingMatrixGrid.RowDefinitions.Clear();
            RoutingMatrixGrid.ColumnDefinitions.Clear();
            _routingTextBoxes.Clear();

            if (_selectedPart == null) return;

            var queues = _config.Queues.ToList();
            int numQueues = queues.Count;

            // Create columns: header + queues + Exit + Sum
            RoutingMatrixGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) }); // Row header
            for (int i = 0; i < numQueues; i++)
                RoutingMatrixGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            RoutingMatrixGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) }); // Exit
            RoutingMatrixGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) }); // Sum

            // Create rows: header + queues
            RoutingMatrixGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Column header
            for (int i = 0; i < numQueues; i++)
                RoutingMatrixGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header row - "From \\ To" label
            var cornerLabel = new TextBlock
            {
                Text = "From \\ To",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(5),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = Brushes.LightGray
            };
            Grid.SetRow(cornerLabel, 0);
            Grid.SetColumn(cornerLabel, 0);
            RoutingMatrixGrid.Children.Add(cornerLabel);

            // Column headers (To queues)
            for (int col = 0; col < numQueues; col++)
            {
                var header = new TextBlock
                {
                    Text = queues[col].Name,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(5),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Background = Brushes.LightGray
                };
                Grid.SetRow(header, 0);
                Grid.SetColumn(header, col + 1);
                RoutingMatrixGrid.Children.Add(header);
            }

            // Exit column header
            var exitHeader = new TextBlock
            {
                Text = "Exit",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(5),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = Brushes.LightGreen
            };
            Grid.SetRow(exitHeader, 0);
            Grid.SetColumn(exitHeader, numQueues + 1);
            RoutingMatrixGrid.Children.Add(exitHeader);

            // Sum column header
            var sumHeader = new TextBlock
            {
                Text = "Sum",
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(5),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = Brushes.LightBlue
            };
            Grid.SetRow(sumHeader, 0);
            Grid.SetColumn(sumHeader, numQueues + 2);
            RoutingMatrixGrid.Children.Add(sumHeader);

            // Data rows
            for (int row = 0; row < numQueues; row++)
            {
                int fromQueueId = queues[row].Id;

                // Row header (From queue)
                var rowHeader = new TextBlock
                {
                    Text = queues[row].Name,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(5),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = Brushes.LightGray
                };
                Grid.SetRow(rowHeader, row + 1);
                Grid.SetColumn(rowHeader, 0);
                RoutingMatrixGrid.Children.Add(rowHeader);

                // Cells for each destination queue
                for (int col = 0; col < numQueues; col++)
                {
                    int toQueueId = queues[col].Id;

                    if (fromQueueId == toQueueId)
                    {
                        // Diagonal - can't route to self
                        var diagCell = new TextBlock
                        {
                            Text = "-",
                            Margin = new Thickness(5),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Foreground = Brushes.Gray,
                            Background = Brushes.WhiteSmoke
                        };
                        Grid.SetRow(diagCell, row + 1);
                        Grid.SetColumn(diagCell, col + 1);
                        RoutingMatrixGrid.Children.Add(diagCell);
                    }
                    else
                    {
                        var routing = _selectedPart.RoutingProbs.FirstOrDefault(
                            r => r.FromQueueId == fromQueueId && r.ToQueueId == toQueueId);
                        
                        var textBox = new TextBox
                        {
                            Text = routing?.Probability.ToString("F2") ?? "0.00",
                            Width = 60,
                            Margin = new Thickness(2),
                            HorizontalContentAlignment = HorizontalAlignment.Center,
                            Tag = (fromQueueId, toQueueId)
                        };
                        textBox.TextChanged += RoutingCell_TextChanged;
                        
                        Grid.SetRow(textBox, row + 1);
                        Grid.SetColumn(textBox, col + 1);
                        RoutingMatrixGrid.Children.Add(textBox);
                        _routingTextBoxes[(fromQueueId, toQueueId)] = textBox;
                    }
                }

                // Exit cell
                var exitRouting = _selectedPart.RoutingProbs.FirstOrDefault(
                    r => r.FromQueueId == fromQueueId && r.ToQueueId == -1);
                
                var exitTextBox = new TextBox
                {
                    Text = exitRouting?.Probability.ToString("F2") ?? "0.00",
                    Width = 60,
                    Margin = new Thickness(2),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    Background = new SolidColorBrush(Color.FromRgb(240, 255, 240)),
                    Tag = (fromQueueId, -1)
                };
                exitTextBox.TextChanged += RoutingCell_TextChanged;
                
                Grid.SetRow(exitTextBox, row + 1);
                Grid.SetColumn(exitTextBox, numQueues + 1);
                RoutingMatrixGrid.Children.Add(exitTextBox);
                _routingTextBoxes[(fromQueueId, -1)] = exitTextBox;

                // Sum cell
                var sumText = new TextBlock
                {
                    Name = $"RowSum_{fromQueueId}",
                    Text = "0.00",
                    Margin = new Thickness(5),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeights.SemiBold
                };
                Grid.SetRow(sumText, row + 1);
                Grid.SetColumn(sumText, numQueues + 2);
                RoutingMatrixGrid.Children.Add(sumText);
            }

            UpdateRoutingSums();
        }

        private void RoutingCell_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isLoading || _selectedPart == null) return;

            var textBox = sender as TextBox;
            if (textBox?.Tag is (int fromId, int toId))
            {
                if (double.TryParse(textBox.Text, out var prob))
                {
                    prob = Math.Max(0, Math.Min(1, prob));
                    var routing = _selectedPart.RoutingProbs.FirstOrDefault(
                        r => r.FromQueueId == fromId && r.ToQueueId == toId);
                    if (routing != null)
                    {
                        routing.Probability = prob;
                    }
                }
                
                UpdateRoutingSums();
                MarkDirty();
            }
        }

        private void PartProperty_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isLoading || _selectedPart == null) return;
            
            _selectedPart.Name = PartNameTextBox.Text;
            if (double.TryParse(SpawnProbTextBox.Text, out var prob))
            {
                _selectedPart.SpawnProbability = Math.Max(0, Math.Min(1, prob));
            }
            if (int.TryParse(PriorityTextBox.Text, out var priority))
            {
                _selectedPart.Priority = priority;
            }
            if (double.TryParse(DueDateTextBox.Text, out var dueDate))
            {
                _selectedPart.DueDate = Math.Max(0, dueDate);
            }
            if (double.TryParse(ExpectedProcTimeTextBox.Text, out var procTime))
            {
                _selectedPart.ExpectedProcessingTime = Math.Max(0, procTime);
            }
            
            PartsListBox.Items.Refresh();
            MarkDirty();
        }

        private void PartColor_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isLoading || _selectedPart == null) return;
            
            _selectedPart.Color = PartColorTextBox.Text;
            UpdateColorPreview();
            PartsListBox.Items.Refresh();
            MarkDirty();
        }

        private void RequiresTransporter_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoading || _selectedPart == null) return;
            _selectedPart.RequiresTransporter = RequiresTransporterCheckBox.IsChecked ?? false;
            MarkDirty();
        }

        private void UpdateColorPreview()
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(_selectedPart?.Color ?? "#FFFFFF");
                PartColorPreview.Fill = new SolidColorBrush(color);
            }
            catch
            {
                PartColorPreview.Fill = Brushes.White;
            }
        }

        private void PickColor_Click(object sender, RoutedEventArgs e)
        {
            // Simple color picker using predefined colors
            var colors = new[] { "#FF4444", "#44FF44", "#4444FF", "#FFFF44", "#FF44FF", "#44FFFF", 
                                 "#FF8800", "#8800FF", "#00FF88", "#FF0088", "#88FF00", "#0088FF" };
            
            var dialog = new Window
            {
                Title = "Pick Color",
                Width = 300,
                Height = 150,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this
            };
            
            var panel = new WrapPanel { Margin = new Thickness(10) };
            foreach (var hex in colors)
            {
                var btn = new Button
                {
                    Width = 40,
                    Height = 40,
                    Margin = new Thickness(5),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    Tag = hex
                };
                btn.Click += (s, args) =>
                {
                    PartColorTextBox.Text = (string)((Button)s).Tag;
                    dialog.Close();
                };
                panel.Children.Add(btn);
            }
            dialog.Content = panel;
            dialog.ShowDialog();
        }

        private void ServiceTimesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.Row.Item is ServiceTimeViewModel st)
            {
                // Use ApplicationIdle priority to ensure edit is complete before updating
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    st.UpdateDescription();
                    MarkDirty();
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }

        private void SetupTimesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.Row.Item is ServiceTimeViewModel st)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    st.UpdateDescription();
                    MarkDirty();
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }

        private void TimesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Refresh the grid to update parameter displays when distribution type changes
            if (sender is DataGrid grid && grid.SelectedItem is ServiceTimeViewModel st)
            {
                st.UpdateDescription();
            }
        }

        private void InitialQueueGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateInitialProbSum();
                MarkDirty();
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void UpdateInitialProbSum()
        {
            if (_selectedPart == null) return;
            var sum = _selectedPart.InitialQueueProbs.Sum(p => p.Probability);
            InitialProbSumText.Text = $"Sum: {sum:F3}";
            InitialProbSumText.Foreground = Math.Abs(sum - 1.0) < 0.001 ? Brushes.Green : Brushes.Red;
        }

        private void UpdateRoutingSums()
        {
            if (_selectedPart == null) return;
            
            var queues = _config.Queues.ToList();
            var allValid = true;
            var lines = new List<string>();
            
            foreach (var queue in queues)
            {
                int fromId = queue.Id;
                var routingsFromQueue = _selectedPart.RoutingProbs.Where(r => r.FromQueueId == fromId);
                var sum = routingsFromQueue.Sum(r => r.Probability);
                var isValid = Math.Abs(sum - 1.0) < 0.01;
                
                if (!isValid) allValid = false;
                
                // Update the sum cell in the matrix
                foreach (var child in RoutingMatrixGrid.Children)
                {
                    if (child is TextBlock tb && tb.Name == $"RowSum_{fromId}")
                    {
                        tb.Text = sum.ToString("F2");
                        tb.Foreground = isValid ? Brushes.Green : Brushes.Red;
                        break;
                    }
                }
                
                var status = isValid ? "✓" : "⚠";
                lines.Add($"{queue.Name}: {sum:F2} {status}");
            }
            
            RoutingSumText.Text = allValid ? "✓ All row sums = 1.0" : "⚠ Row sums: " + string.Join(" | ", lines);
            RoutingSumText.Foreground = allValid ? Brushes.Green : Brushes.OrangeRed;
        }

        private void AddPart_Click(object sender, RoutedEventArgs e)
        {
            var newPart = new PartViewModel
            {
                Name = $"NewPart{_parts.Count + 1}",
                Color = "#888888",
                SpawnProbability = 0.1
            };
            
            // Initialize service times and setup times for all queues
            foreach (var queue in _config.Queues)
            {
                newPart.ServiceTimes.Add(new ServiceTimeViewModel
                {
                    QueueId = queue.Id,
                    QueueName = queue.Name,
                    DistributionType = "Uniform",
                    Param1 = queue.MinServiceTime,
                    Param2 = queue.MaxServiceTime
                });
                
                newPart.SetupTimes.Add(new ServiceTimeViewModel
                {
                    QueueId = queue.Id,
                    QueueName = queue.Name,
                    DistributionType = "Constant",
                    Param1 = 0,
                    Param2 = 0
                });
                
                newPart.InitialQueueProbs.Add(new QueueProbViewModel
                {
                    QueueId = queue.Id,
                    QueueName = queue.Name,
                    Probability = 0
                });
                
                // Routing from this queue
                foreach (var toQueue in _config.Queues)
                {
                    if (toQueue.Id != queue.Id)
                    {
                        newPart.RoutingProbs.Add(new RoutingProbViewModel
                        {
                            FromQueueId = queue.Id,
                            FromQueueName = queue.Name,
                            ToQueueId = toQueue.Id,
                            ToQueueName = toQueue.Name,
                            Probability = 0
                        });
                    }
                }
                
                // Routing to exit
                newPart.RoutingProbs.Add(new RoutingProbViewModel
                {
                    FromQueueId = queue.Id,
                    FromQueueName = queue.Name,
                    ToQueueId = -1,
                    ToQueueName = "Exit",
                    Probability = 1.0
                });
            }
            
            // Set initial queue to first queue
            if (newPart.InitialQueueProbs.Count > 0)
            {
                newPart.InitialQueueProbs[0].Probability = 1.0;
            }
            
            _parts.Add(newPart);
            PartsListBox.SelectedItem = newPart;
            MarkDirty();
            
            StatusText.Text = $"Added new part: {newPart.Name}";
        }

        private void DeletePart_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedPart == null) return;
            
            var result = MessageBox.Show($"Delete part '{_selectedPart.Name}'?", "Confirm Delete",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                var name = _selectedPart.Name;
                _parts.Remove(_selectedPart);
                MarkDirty();
                StatusText.Text = $"Deleted part: {name}";
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                SavePartsToConfig();
                _onSave(_config);
                _isDirty = false;
                UpdateTitle();
                StatusText.Text = "Configuration saved successfully";
                Logger.Info("Parts configuration saved");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Logger.Error($"Failed to save parts config: {ex.Message}");
            }
        }

        private void Reload_Click(object sender, RoutedEventArgs e)
        {
            if (_isDirty)
            {
                var result = MessageBox.Show("Discard unsaved changes?", "Confirm Reload",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes) return;
            }
            
            _config = ConfigManager.LoadSimulationConfig();
            LoadPartsFromConfig();
            PartsListBox.ItemsSource = _parts;
            
            if (_parts.Count > 0)
            {
                PartsListBox.SelectedIndex = 0;
            }
            
            _isDirty = false;
            UpdateTitle();
            StatusText.Text = "Configuration reloaded from file";
        }

        private void MarkDirty()
        {
            _isDirty = true;
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            Title = _isDirty ? "Parts Editor *" : "Parts Editor";
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_isDirty)
            {
                var result = MessageBox.Show("Save changes before closing?", "Unsaved Changes",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    Save_Click(this, new RoutedEventArgs());
                }
                else if (result == MessageBoxResult.Cancel)
                {
                    e.Cancel = true;
                }
            }
            base.OnClosing(e);
        }
    }

    #region View Models

    public class PartViewModel : INotifyPropertyChanged
    {
        private string _name = "";
        private string _color = "#888888";
        private double _spawnProbability;
        private int _priority = 1;
        private double _dueDate = 0;
        private double _expectedProcessingTime = 0;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string Color
        {
            get => _color;
            set { _color = value; OnPropertyChanged(); OnPropertyChanged(nameof(ColorBrush)); }
        }

        public double SpawnProbability
        {
            get => _spawnProbability;
            set { _spawnProbability = value; OnPropertyChanged(); }
        }

        public int Priority
        {
            get => _priority;
            set { _priority = value; OnPropertyChanged(); }
        }

        public double DueDate
        {
            get => _dueDate;
            set { _dueDate = value; OnPropertyChanged(); }
        }

        public double ExpectedProcessingTime
        {
            get => _expectedProcessingTime;
            set { _expectedProcessingTime = value; OnPropertyChanged(); }
        }

        private bool _requiresTransporter = false;
        public bool RequiresTransporter
        {
            get => _requiresTransporter;
            set { _requiresTransporter = value; OnPropertyChanged(); }
        }

        public Brush ColorBrush
        {
            get
            {
                try
                {
                    return new SolidColorBrush((Color)ColorConverter.ConvertFromString(_color));
                }
                catch
                {
                    return Brushes.Gray;
                }
            }
        }

        public ObservableCollection<ServiceTimeViewModel> ServiceTimes { get; } = new();
        public ObservableCollection<ServiceTimeViewModel> SetupTimes { get; } = new();
        public ObservableCollection<QueueProbViewModel> InitialQueueProbs { get; } = new();
        public ObservableCollection<RoutingProbViewModel> RoutingProbs { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class ServiceTimeViewModel : INotifyPropertyChanged
    {
        public int QueueId { get; set; }
        public string QueueName { get; set; } = "";
        
        private string _distributionType = "Uniform";
        private double _param1;
        private double _param2;
        private double _param3;
        private string _description = "";

        public string DistributionType
        {
            get => _distributionType;
            set { _distributionType = value; OnPropertyChanged(); UpdateDescription(); }
        }

        public double Param1
        {
            get => _param1;
            set { _param1 = value; OnPropertyChanged(); UpdateDescription(); }
        }

        public double Param2
        {
            get => _param2;
            set { _param2 = value; OnPropertyChanged(); UpdateDescription(); }
        }

        public double Param3
        {
            get => _param3;
            set { _param3 = value; OnPropertyChanged(); UpdateDescription(); }
        }

        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        // Properties for determining which parameters are used
        public bool UsesParam2 => DistributionType?.ToLower() switch
        {
            "constant" => false,
            "exponential" => false,
            _ => true
        };

        public bool UsesParam3 => DistributionType?.ToLower() switch
        {
            "triangular" => true,
            _ => false
        };

        // Display properties for grayed out params
        public string Param1Display => $"{Param1:F0}";
        
        public string Param2Display => UsesParam2 ? $"{Param2:F0}" : "-";
        
        public string Param3Display => UsesParam3 ? $"{Param3:F0}" : "-";

        public Brush Param1Foreground => Brushes.Black;
        public Brush Param2Foreground => UsesParam2 ? Brushes.Black : Brushes.LightGray;
        public Brush Param3Foreground => UsesParam3 ? Brushes.Black : Brushes.LightGray;

        public void UpdateDescription()
        {
            // Zero out unused parameters
            if (!UsesParam2) _param2 = 0;
            if (!UsesParam3) _param3 = 0;
            
            try
            {
                var dist = DistributionRegistry.Create(DistributionType ?? "Uniform", Param1, Param2, Param3);
                Description = dist.GetDescription();
            }
            catch
            {
                Description = DistributionType?.ToLower() switch
                {
                    "uniform" => $"U({Param1:F0}, {Param2:F0}) ms",
                    "normal" => $"N(μ={Param1:F0}, σ={Param2:F0}) ms",
                    "exponential" => $"Exp(mean={Param1:F0}) ms",
                    "constant" => $"Fixed {Param1:F0} ms",
                    _ => $"{DistributionType}({Param1:F0}, {Param2:F0})"
                };
            }
            
            // Notify UI of display changes
            OnPropertyChanged(nameof(UsesParam2));
            OnPropertyChanged(nameof(UsesParam3));
            OnPropertyChanged(nameof(Param2Display));
            OnPropertyChanged(nameof(Param3Display));
            OnPropertyChanged(nameof(Param2Foreground));
            OnPropertyChanged(nameof(Param3Foreground));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class QueueProbViewModel : INotifyPropertyChanged
    {
        public int QueueId { get; set; }
        public string QueueName { get; set; } = "";
        
        private double _probability;
        public double Probability
        {
            get => _probability;
            set { _probability = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class RoutingProbViewModel : INotifyPropertyChanged
    {
        public int FromQueueId { get; set; }
        public string FromQueueName { get; set; } = "";
        public int ToQueueId { get; set; }
        public string ToQueueName { get; set; } = "";
        
        private double _probability;
        public double Probability
        {
            get => _probability;
            set { _probability = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    #endregion
}
