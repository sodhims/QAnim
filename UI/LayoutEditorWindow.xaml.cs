using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using QueueAnimation.Configuration;
using QueueAnimation.Core;

namespace QueueAnimation.UI
{
    public partial class LayoutEditorWindow : Window
    {
        private string _inputsFolder;
        private string _currentFilePath = "";
        private SimulationConfig _simConfig;
        private LayoutConfig _layoutConfig = new();
        private bool _isDirty;
        private bool _isLoading;
        
        // Visual elements
        private readonly Dictionary<string, FrameworkElement> _nodeElements = new();
        private readonly List<UIElement> _pathElements = new();
        
        // Drag state
        private FrameworkElement? _draggedElement;
        private Point _dragOffset;
        private string? _selectedNodeId;
        
        // Path creation
        private string? _pathStartNode;
        
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        public LayoutEditorWindow(string inputsFolder, SimulationConfig simConfig)
        {
            InitializeComponent();
            _inputsFolder = System.IO.Path.GetFullPath(inputsFolder);
            _simConfig = simConfig ?? throw new ArgumentNullException(nameof(simConfig));
            
            // Initialize with defaults first
            _layoutConfig = new LayoutConfig
            {
                Enabled = false,
                Scale = 1.0,
                ShowPaths = true,
                PathColor = "#AAAAAA",
                PathThickness = 2.0
            };
            
            // Try to load existing layout config
            string viewConfigPath = System.IO.Path.Combine(_inputsFolder, "view_config.json");
            if (File.Exists(viewConfigPath))
            {
                try
                {
                    var json = File.ReadAllText(viewConfigPath);
                    var viewConfig = JsonSerializer.Deserialize<ViewConfig>(json, _jsonOptions);
                    if (viewConfig?.Layout != null)
                    {
                        _layoutConfig = viewConfig.Layout;
                        // Ensure defaults for missing values
                        if (_layoutConfig.Scale <= 0) _layoutConfig.Scale = 1.0;
                        if (string.IsNullOrEmpty(_layoutConfig.PathColor)) _layoutConfig.PathColor = "#AAAAAA";
                        if (_layoutConfig.PathThickness <= 0) _layoutConfig.PathThickness = 2.0;
                        _currentFilePath = viewConfigPath;
                    }
                }
                catch (Exception ex)
                {
                    Logger.UIError("Failed to load layout config", ex);
                }
            }
            
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            _isLoading = true;
            
            try
            {
                EnableLayoutCheck.IsChecked = _layoutConfig.Enabled;
                ScaleSlider.Value = Math.Max(0.3, Math.Min(1.5, _layoutConfig.Scale));
                ShowPathsCheck.IsChecked = _layoutConfig.ShowPaths;
                PathThicknessSlider.Value = Math.Max(1, Math.Min(5, _layoutConfig.PathThickness));
                ScaleLabel.Text = _layoutConfig.Scale.ToString("F2");
                
                // Set path color combo
                for (int i = 0; i < PathColorCombo.Items.Count; i++)
                {
                    if (PathColorCombo.Items[i] is ComboBoxItem item && 
                        item.Tag?.ToString() == _layoutConfig.PathColor)
                    {
                        PathColorCombo.SelectedIndex = i;
                        break;
                    }
                }
                
                _isLoading = false;
                
                RedrawCanvas();
                UpdatePathsList();
                UpdateFilePathDisplay();
            }
            catch (Exception ex)
            {
                _isLoading = false;
                Logger.UIError("Failed to initialize layout", ex);
                MessageBox.Show($"Error initializing layout: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RedrawCanvas()
        {
            EditorCanvas.Children.Clear();
            _nodeElements.Clear();
            _pathElements.Clear();
            
            // Draw grid
            DrawGrid();
            
            // Draw paths first (behind nodes)
            if (ShowPathsCheck.IsChecked == true)
            {
                DrawPaths();
            }
            
            // Draw input buffer
            DrawInputBuffer();
            
            // Draw queues
            if (_simConfig?.Queues != null)
            {
                foreach (var qConfig in _simConfig.Queues)
                {
                    DrawQueue(qConfig);
                }
            }
            
            // Draw exit point
            DrawExitPoint();
        }

        private void DrawGrid()
        {
            var gridBrush = new SolidColorBrush(Color.FromRgb(240, 240, 240));
            int gridSize = 20;
            
            for (int x = 0; x < EditorCanvas.ActualWidth || x < 800; x += gridSize)
            {
                var line = new Line
                {
                    X1 = x, Y1 = 0,
                    X2 = x, Y2 = Math.Max(600, EditorCanvas.ActualHeight),
                    Stroke = gridBrush,
                    StrokeThickness = 1
                };
                EditorCanvas.Children.Add(line);
            }
            
            for (int y = 0; y < EditorCanvas.ActualHeight || y < 600; y += gridSize)
            {
                var line = new Line
                {
                    X1 = 0, Y1 = y,
                    X2 = Math.Max(800, EditorCanvas.ActualWidth), Y2 = y,
                    Stroke = gridBrush,
                    StrokeThickness = 1
                };
                EditorCanvas.Children.Add(line);
            }
        }

        private void DrawInputBuffer()
        {
            var pos = _layoutConfig.InputBuffer ?? new NodePosition { X = 50, Y = 30, Width = 200, Height = 40 };
            double width = pos.Width ?? 200;
            double height = pos.Height ?? 40;
            
            var border = new Border
            {
                Width = width,
                Height = height,
                Background = new SolidColorBrush(Color.FromRgb(240, 248, 255)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(100, 149, 237)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                Cursor = Cursors.SizeAll,
                Tag = "input"
            };
            
            var label = new TextBlock
            {
                Text = "Input Buffer",
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            border.Child = label;
            
            Canvas.SetLeft(border, pos.X);
            Canvas.SetTop(border, pos.Y);
            EditorCanvas.Children.Add(border);
            _nodeElements["input"] = border;
            
            border.MouseLeftButtonDown += Node_MouseLeftButtonDown;
        }

        private void DrawQueue(QueueConfig qConfig)
        {
            string nodeId = qConfig.Id.ToString();
            NodePosition? pos = null;
            _layoutConfig.QueuePositions?.TryGetValue(qConfig.Id, out pos);
            
            pos ??= new NodePosition { X = 100 + qConfig.Id * 150, Y = 150 };
            double width = pos.Width ?? 120;
            double height = pos.Height ?? 35;
            
            var border = new Border
            {
                Width = width,
                Height = height,
                Background = new SolidColorBrush(Color.FromRgb(255, 250, 240)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 165, 0)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3),
                Cursor = Cursors.SizeAll,
                Tag = nodeId
            };
            
            var label = new TextBlock
            {
                Text = $"{qConfig.Name} (ID:{qConfig.Id})",
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            border.Child = label;
            
            Canvas.SetLeft(border, pos.X);
            Canvas.SetTop(border, pos.Y);
            EditorCanvas.Children.Add(border);
            _nodeElements[nodeId] = border;
            
            border.MouseLeftButtonDown += Node_MouseLeftButtonDown;
        }

        private void DrawExitPoint()
        {
            var pos = _layoutConfig.ExitPoint ?? new NodePosition { X = 600, Y = 200 };
            
            var ellipse = new Ellipse
            {
                Width = 30,
                Height = 30,
                Fill = new SolidColorBrush(Colors.LightGreen),
                Stroke = new SolidColorBrush(Colors.DarkGreen),
                StrokeThickness = 2,
                Cursor = Cursors.SizeAll,
                Tag = "exit"
            };
            
            Canvas.SetLeft(ellipse, pos.X - 15);
            Canvas.SetTop(ellipse, pos.Y - 15);
            EditorCanvas.Children.Add(ellipse);
            _nodeElements["exit"] = ellipse;
            
            var label = new TextBlock
            {
                Text = "EXIT",
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.DarkGreen
            };
            Canvas.SetLeft(label, pos.X - 15);
            Canvas.SetTop(label, pos.Y - 30);
            EditorCanvas.Children.Add(label);
            
            ellipse.MouseLeftButtonDown += Node_MouseLeftButtonDown;
        }

        private void DrawPaths()
        {
            if (_layoutConfig.Paths == null) return;
            
            Color pathColor = Colors.Gray;
            try
            {
                pathColor = (Color)ColorConverter.ConvertFromString(_layoutConfig.PathColor);
            }
            catch { }
            
            foreach (var path in _layoutConfig.Paths)
            {
                var points = GetPathPoints(path);
                if (points.Count < 2) continue;
                
                Color lineColor = pathColor;
                if (!string.IsNullOrEmpty(path.Color))
                {
                    try { lineColor = (Color)ColorConverter.ConvertFromString(path.Color); }
                    catch { }
                }
                
                var polyline = new Polyline
                {
                    Stroke = new SolidColorBrush(lineColor),
                    StrokeThickness = _layoutConfig.PathThickness,
                    StrokeDashArray = new DoubleCollection { 4, 2 },
                    Opacity = 0.7
                };
                
                foreach (var pt in points)
                {
                    polyline.Points.Add(pt);
                }
                
                EditorCanvas.Children.Add(polyline);
                _pathElements.Add(polyline);
                
                // Draw waypoint markers
                for (int i = 1; i < path.Waypoints.Count + 1 && i < points.Count - 1; i++)
                {
                    var marker = new Ellipse
                    {
                        Width = 8,
                        Height = 8,
                        Fill = new SolidColorBrush(lineColor),
                        Opacity = 0.5
                    };
                    Canvas.SetLeft(marker, points[i].X - 4);
                    Canvas.SetTop(marker, points[i].Y - 4);
                    EditorCanvas.Children.Add(marker);
                    _pathElements.Add(marker);
                }
                
                // Arrow at end
                if (points.Count >= 2)
                {
                    var arrow = CreateArrow(points[^2], points[^1], lineColor);
                    EditorCanvas.Children.Add(arrow);
                    _pathElements.Add(arrow);
                }
            }
        }

        private List<Point> GetPathPoints(PathConfig path)
        {
            var points = new List<Point>();
            
            // Start point
            if (_nodeElements.TryGetValue(path.From, out var fromEl))
            {
                points.Add(GetNodeCenter(fromEl));
            }
            
            // Waypoints
            foreach (var wp in path.Waypoints)
            {
                points.Add(new Point(wp.X, wp.Y));
            }
            
            // End point
            if (_nodeElements.TryGetValue(path.To, out var toEl))
            {
                points.Add(GetNodeCenter(toEl));
            }
            
            return points;
        }

        private Point GetNodeCenter(FrameworkElement element)
        {
            double x = Canvas.GetLeft(element) + element.ActualWidth / 2;
            double y = Canvas.GetTop(element) + element.ActualHeight / 2;
            if (double.IsNaN(x)) x = Canvas.GetLeft(element) + element.Width / 2;
            if (double.IsNaN(y)) y = Canvas.GetTop(element) + element.Height / 2;
            return new Point(x, y);
        }

        private Polygon CreateArrow(Point from, Point to, Color color)
        {
            double angle = Math.Atan2(to.Y - from.Y, to.X - from.X);
            double arrowSize = 10;
            
            var tip = to;
            var left = new Point(
                to.X - arrowSize * Math.Cos(angle - Math.PI / 6),
                to.Y - arrowSize * Math.Sin(angle - Math.PI / 6)
            );
            var right = new Point(
                to.X - arrowSize * Math.Cos(angle + Math.PI / 6),
                to.Y - arrowSize * Math.Sin(angle + Math.PI / 6)
            );
            
            return new Polygon
            {
                Points = new PointCollection { tip, left, right },
                Fill = new SolidColorBrush(color),
                Opacity = 0.7
            };
        }

        private void UpdatePathsList()
        {
            PathsList.Items.Clear();
            if (_layoutConfig.Paths == null) return;
            
            foreach (var path in _layoutConfig.Paths)
            {
                string fromName = path.From == "input" ? "Input" : 
                    path.From == "exit" ? "Exit" : $"Queue {path.From}";
                string toName = path.To == "input" ? "Input" : 
                    path.To == "exit" ? "Exit" : $"Queue {path.To}";
                string waypoints = path.Waypoints.Count > 0 ? $" ({path.Waypoints.Count} waypoints)" : "";
                PathsList.Items.Add($"{fromName} → {toName}{waypoints}");
            }
        }

        #region Node Interaction

        private void Node_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement element) return;
            
            string nodeId = element.Tag?.ToString() ?? "";
            
            // Ctrl+Click to create path
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && _pathStartNode != null)
            {
                CreatePath(_pathStartNode, nodeId);
                _pathStartNode = null;
                StatusText.Text = "Path created";
                return;
            }
            
            // Start path creation or select
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                _pathStartNode = nodeId;
                StatusText.Text = $"Path start: {nodeId} - Ctrl+Click destination";
                return;
            }
            
            // Regular click - select and start drag
            SelectNode(nodeId);
            _draggedElement = element;
            _dragOffset = e.GetPosition(element);
            element.CaptureMouse();
            e.Handled = true;
        }

        private void SelectNode(string nodeId)
        {
            _selectedNodeId = nodeId;
            _isLoading = true;
            
            // Update selection highlight
            foreach (var kvp in _nodeElements)
            {
                if (kvp.Value is Border border)
                {
                    border.BorderThickness = new Thickness(kvp.Key == nodeId ? 3 : 2);
                }
                else if (kvp.Value is Ellipse ellipse)
                {
                    ellipse.StrokeThickness = kvp.Key == nodeId ? 3 : 2;
                }
            }
            
            // Update properties panel
            SelectedNodeLabel.Text = nodeId == "input" ? "Input Buffer" : 
                nodeId == "exit" ? "Exit Point" : $"Queue {nodeId}";
            NodePropertiesPanel.Visibility = Visibility.Visible;
            
            // Get position
            NodePosition? pos = GetNodePosition(nodeId);
            if (pos != null)
            {
                NodeXText.Text = pos.X.ToString("F0");
                NodeYText.Text = pos.Y.ToString("F0");
                NodeWidthText.Text = pos.Width?.ToString("F0") ?? "";
                NodeHeightText.Text = pos.Height?.ToString("F0") ?? "";
            }
            
            _isLoading = false;
        }

        private NodePosition? GetNodePosition(string nodeId)
        {
            if (nodeId == "input") return _layoutConfig.InputBuffer;
            if (nodeId == "exit") return _layoutConfig.ExitPoint;
            if (int.TryParse(nodeId, out int queueId))
            {
                if (_layoutConfig.QueuePositions?.TryGetValue(queueId, out var pos) == true)
                    return pos;
            }
            return null;
        }

        private void SetNodePosition(string nodeId, double x, double y, double? width = null, double? height = null)
        {
            var pos = new NodePosition { X = x, Y = y, Width = width, Height = height };
            
            if (nodeId == "input")
            {
                _layoutConfig.InputBuffer = pos;
            }
            else if (nodeId == "exit")
            {
                _layoutConfig.ExitPoint = pos;
            }
            else if (int.TryParse(nodeId, out int queueId))
            {
                _layoutConfig.QueuePositions ??= new();
                _layoutConfig.QueuePositions[queueId] = pos;
            }
            
            _isDirty = true;
        }

        #endregion

        #region Canvas Events

        private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var pos = e.GetPosition(EditorCanvas);
            
            // Shift+Click to add waypoint to selected path
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && PathsList.SelectedIndex >= 0)
            {
                AddWaypointToPath(PathsList.SelectedIndex, pos);
                return;
            }
            
            // Click on empty space clears selection
            _selectedNodeId = null;
            NodePropertiesPanel.Visibility = Visibility.Collapsed;
            SelectedNodeLabel.Text = "None";
            _pathStartNode = null;
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            var pos = e.GetPosition(EditorCanvas);
            MousePosText.Text = $"X: {pos.X:F0}, Y: {pos.Y:F0}";
            
            if (_draggedElement != null && e.LeftButton == MouseButtonState.Pressed)
            {
                double newX = pos.X - _dragOffset.X;
                double newY = pos.Y - _dragOffset.Y;
                
                // Snap to grid
                if (SnapToGridCheck.IsChecked == true)
                {
                    newX = Math.Round(newX / 10) * 10;
                    newY = Math.Round(newY / 10) * 10;
                }
                
                Canvas.SetLeft(_draggedElement, newX);
                Canvas.SetTop(_draggedElement, newY);
                
                // Update config
                string nodeId = _draggedElement.Tag?.ToString() ?? "";
                var oldPos = GetNodePosition(nodeId);
                SetNodePosition(nodeId, newX, newY, oldPos?.Width, oldPos?.Height);
                
                // Update property textboxes
                if (_selectedNodeId == nodeId)
                {
                    _isLoading = true;
                    NodeXText.Text = newX.ToString("F0");
                    NodeYText.Text = newY.ToString("F0");
                    _isLoading = false;
                }
                
                // Redraw paths
                RedrawPaths();
            }
        }

        private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_draggedElement != null)
            {
                _draggedElement.ReleaseMouseCapture();
                _draggedElement = null;
            }
        }

        private void RedrawPaths()
        {
            foreach (var el in _pathElements)
            {
                EditorCanvas.Children.Remove(el);
            }
            _pathElements.Clear();
            
            if (ShowPathsCheck.IsChecked == true)
            {
                DrawPaths();
            }
        }

        #endregion

        #region Path Management

        private void CreatePath(string from, string to)
        {
            _layoutConfig.Paths ??= new();
            
            // Check if path already exists
            if (_layoutConfig.Paths.Any(p => p.From == from && p.To == to))
            {
                MessageBox.Show("Path already exists", "Info", MessageBoxButton.OK);
                return;
            }
            
            _layoutConfig.Paths.Add(new PathConfig { From = from, To = to });
            _isDirty = true;
            UpdatePathsList();
            RedrawPaths();
        }

        private void AddWaypointToPath(int pathIndex, Point position)
        {
            if (pathIndex < 0 || pathIndex >= (_layoutConfig.Paths?.Count ?? 0)) return;
            
            var path = _layoutConfig.Paths![pathIndex];
            path.Waypoints.Add(new Waypoint { X = position.X, Y = position.Y });
            _isDirty = true;
            UpdatePathsList();
            RedrawPaths();
            StatusText.Text = $"Waypoint added at ({position.X:F0}, {position.Y:F0})";
        }

        private void DeletePath_Click(object sender, RoutedEventArgs e)
        {
            if (PathsList.SelectedIndex < 0) return;
            
            _layoutConfig.Paths?.RemoveAt(PathsList.SelectedIndex);
            _isDirty = true;
            UpdatePathsList();
            RedrawPaths();
        }

        private void PathsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Could highlight the selected path
        }

        #endregion

        #region Property Changes

        private void NodePosition_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isLoading || _selectedNodeId == null) return;
            
            if (double.TryParse(NodeXText.Text, out double x) && 
                double.TryParse(NodeYText.Text, out double y))
            {
                var oldPos = GetNodePosition(_selectedNodeId);
                SetNodePosition(_selectedNodeId, x, y, oldPos?.Width, oldPos?.Height);
                
                if (_nodeElements.TryGetValue(_selectedNodeId, out var el))
                {
                    Canvas.SetLeft(el, x);
                    Canvas.SetTop(el, y);
                }
                RedrawPaths();
            }
        }

        private void NodeSize_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isLoading || _selectedNodeId == null) return;
            
            var pos = GetNodePosition(_selectedNodeId);
            if (pos == null) return;
            
            double? width = string.IsNullOrEmpty(NodeWidthText.Text) ? null : 
                double.TryParse(NodeWidthText.Text, out double w) ? w : null;
            double? height = string.IsNullOrEmpty(NodeHeightText.Text) ? null :
                double.TryParse(NodeHeightText.Text, out double h) ? h : null;
            
            SetNodePosition(_selectedNodeId, pos.X, pos.Y, width, height);
            RedrawCanvas();
        }

        private void EnableLayout_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _layoutConfig.Enabled = EnableLayoutCheck.IsChecked == true;
            _isDirty = true;
        }

        private void ShowPaths_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _layoutConfig.ShowPaths = ShowPathsCheck.IsChecked == true;
            _isDirty = true;
            RedrawCanvas();
        }

        private void PathColor_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading || PathColorCombo.SelectedItem is not ComboBoxItem item) return;
            _layoutConfig.PathColor = item.Tag?.ToString() ?? "#AAAAAA";
            _isDirty = true;
            RedrawPaths();
        }

        private void PathThickness_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isLoading) return;
            _layoutConfig.PathThickness = PathThicknessSlider.Value;
            _isDirty = true;
            RedrawPaths();
        }

        private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isLoading || ScaleLabel == null) return;
            _layoutConfig.Scale = ScaleSlider.Value;
            ScaleLabel.Text = ScaleSlider.Value.ToString("F2");
            _isDirty = true;
        }

        #endregion

        #region File Operations

        private void NewLayout_Click(object sender, RoutedEventArgs e)
        {
            if (_isDirty && MessageBox.Show("Discard unsaved changes?", "Confirm", 
                MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            
            _layoutConfig = new LayoutConfig
            {
                Enabled = true,
                Scale = 1.0,
                ShowPaths = true,
                PathColor = "#AAAAAA",
                PathThickness = 2.0,
                InputBuffer = new NodePosition { X = 50, Y = 30, Width = 200, Height = 40 },
                ExitPoint = new NodePosition { X = 600, Y = 200 },
                QueuePositions = new(),
                Paths = new()
            };
            
            // Set default queue positions
            if (_simConfig?.Queues != null)
            {
                for (int i = 0; i < _simConfig.Queues.Count; i++)
                {
                    _layoutConfig.QueuePositions[_simConfig.Queues[i].Id] = 
                        new NodePosition { X = 100 + i * 150, Y = 150 };
                }
            }
            
            _currentFilePath = "";
            _isDirty = false;
            InitializeLayout();
        }

        private void LoadLayout_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                InitialDirectory = _inputsFolder
            };
            
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var viewConfig = JsonSerializer.Deserialize<ViewConfig>(json, _jsonOptions);
                    if (viewConfig?.Layout != null)
                    {
                        _layoutConfig = viewConfig.Layout;
                        _currentFilePath = dialog.FileName;
                        _isDirty = false;
                        InitializeLayout();
                        StatusText.Text = "Layout loaded";
                    }
                    else
                    {
                        MessageBox.Show("No layout configuration found in file", "Error", 
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error loading file: {ex.Message}", "Error", 
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void SaveLayout_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentFilePath))
            {
                SaveLayoutAs_Click(sender, e);
                return;
            }
            
            SaveToFile(_currentFilePath);
        }

        private void SaveLayoutAs_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                InitialDirectory = _inputsFolder,
                FileName = "view_config.json"
            };
            
            if (dialog.ShowDialog() == true)
            {
                SaveToFile(dialog.FileName);
                _currentFilePath = dialog.FileName;
                UpdateFilePathDisplay();
            }
        }

        private void SaveToFile(string filePath)
        {
            try
            {
                // Load existing view config or create new
                ViewConfig viewConfig;
                if (File.Exists(filePath))
                {
                    var json = File.ReadAllText(filePath);
                    viewConfig = JsonSerializer.Deserialize<ViewConfig>(json, _jsonOptions) ?? new ViewConfig();
                }
                else
                {
                    viewConfig = new ViewConfig();
                }
                
                viewConfig.Layout = _layoutConfig;
                
                var output = JsonSerializer.Serialize(viewConfig, _jsonOptions);
                File.WriteAllText(filePath, output);
                
                _isDirty = false;
                StatusText.Text = "Layout saved";
                Logger.UIInfo($"Layout saved to {filePath}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving file: {ex.Message}", "Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Logger.UIError("Failed to save layout", ex);
            }
        }

        private void UpdateFilePathDisplay()
        {
            FilePathText.Text = string.IsNullOrEmpty(_currentFilePath) ? 
                "New Layout" : System.IO.Path.GetFileName(_currentFilePath);
        }

        #endregion

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isDirty)
            {
                var result = MessageBox.Show("Save changes before closing?", "Save Changes",
                    MessageBoxButton.YesNoCancel);
                
                if (result == MessageBoxResult.Cancel)
                {
                    e.Cancel = true;
                    return;
                }
                
                if (result == MessageBoxResult.Yes)
                {
                    SaveLayout_Click(this, new RoutedEventArgs());
                }
            }
            
            base.OnClosing(e);
        }
    }
}
