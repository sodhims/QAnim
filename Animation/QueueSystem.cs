using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using QueueAnimation.Core;
using QueueAnimation.Configuration;
using QueueAnimation.Layout;
using QueueAnimation.Transport;

namespace QueueAnimation.Animation
{
    public class QueueSystem
    {
        private readonly Canvas _canvas;
        private readonly Random _random = new();
        private readonly DispatcherTimer _entryTimer;
        private readonly DispatcherTimer _jobGeneratorTimer;
        
        private JobBuffer _inputBuffer = null!;
        private readonly List<ServiceQueue> _serviceQueues = new();
        private int _nextJobId = 1;
        
        private SimulationConfig _config = null!;
        private ViewConfig _viewConfig = null!;
        private Dictionary<string, Color> _categoryColors = new();
        private LayoutManager? _layoutManager;
        private TransporterManager? _transporterManager;
        
        public ObservableCollection<QueueStatistics> QueueStats { get; } = new();
        public SystemStatistics SystemStats { get; } = new();
        
        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }
        
        private DateTime _simulationStartTime;
        private TimeSpan _pausedDuration;
        private DateTime? _pauseStartTime;
        
        private double _animationSpeedMultiplier = 1.0;
        public double AnimationSpeedMultiplier
        {
            get => _animationSpeedMultiplier;
            set
            {
                _animationSpeedMultiplier = value;
                if (_inputBuffer != null) _inputBuffer.SpeedMultiplier = value;
                foreach (var queue in _serviceQueues)
                {
                    queue.SpeedMultiplier = value;
                }
                if (_transporterManager != null)
                {
                    _transporterManager.SpeedMultiplier = value;
                }
            }
        }
        
        public event Action? StatusChanged;

        private double _circleRadius;
        private double _spacing;
        
        /// <summary>
        /// Build a lookup of per-category, per-queue distributions
        /// Key: "category:queueId", Value: DistributionConfig
        /// </summary>
        private Dictionary<string, DistributionConfig> _serviceTimeDistributions = new();

        public QueueSystem(Canvas canvas)
        {
            _canvas = canvas;
            
            _entryTimer = new DispatcherTimer();
            _entryTimer.Tick += EntryTimer_Tick;
            
            _jobGeneratorTimer = new DispatcherTimer();
            _jobGeneratorTimer.Tick += JobGeneratorTimer_Tick;
        }
        
        /// <summary>
        /// Build the service time distribution lookup from config
        /// </summary>
        private void BuildServiceTimeDistributions()
        {
            _serviceTimeDistributions.Clear();
            
            foreach (var category in _config.JobCategories)
            {
                foreach (var kvp in category.QueueServiceTimes)
                {
                    string key = $"{category.Name}:{kvp.Key}";
                    _serviceTimeDistributions[key] = kvp.Value;
                    Logger.Info($"Service time for {category.Name} at Queue {kvp.Key}: {DistributionSampler.Describe(kvp.Value)}");
                }
            }
        }
        
        /// <summary>
        /// Create a service time generator function for a specific queue
        /// </summary>
        private Func<string, Random, int> CreateServiceTimeGenerator(int queueId, QueueConfig queueConfig)
        {
            return (jobCategory, random) =>
            {
                string key = $"{jobCategory}:{queueId}";
                
                // Check for per-category, per-queue distribution
                if (_serviceTimeDistributions.TryGetValue(key, out var distConfig))
                {
                    return DistributionSampler.Sample(distConfig, random);
                }
                
                // Fallback to queue's default uniform distribution
                return random.Next(queueConfig.MinServiceTime, queueConfig.MaxServiceTime);
            };
        }

        public void LoadConfig(SimulationConfig config, ViewConfig viewConfig)
        {
            _config = config;
            _viewConfig = viewConfig;
            _circleRadius = viewConfig.CircleRadius;
            _spacing = viewConfig.Spacing;
            _animationSpeedMultiplier = viewConfig.AnimationSpeed;
            
            // Initialize layout manager if layout is configured
            if (viewConfig.Layout != null && viewConfig.Layout.Enabled)
            {
                _layoutManager = new LayoutManager(_canvas, viewConfig.Layout);
                // Apply scale to circle radius and spacing
                _circleRadius *= _layoutManager.Scale;
                _spacing *= _layoutManager.Scale;
                Logger.Info($"Layout enabled with scale {_layoutManager.Scale}");
            }
            else
            {
                _layoutManager = null;
            }
            
            // Initialize transporter manager if enabled
            Logger.Info($"LoadConfig: Transporters config null={config.Transporters == null}");
            if (config.Transporters != null)
            {
                Logger.Info($"LoadConfig: Transporters.Enabled={config.Transporters.Enabled}, Count={config.Transporters.Transporters.Count}");
            }
            
            if (config.Transporters != null && config.Transporters.Enabled)
            {
                _transporterManager = new TransporterManager(_canvas, config.Transporters, _layoutManager);
                _transporterManager.SpeedMultiplier = _animationSpeedMultiplier;
                _transporterManager.StatusChanged += () => StatusChanged?.Invoke();
                Logger.Info($"Transporter system enabled with {config.Transporters.Transporters.Count} transporters");
            }
            else
            {
                _transporterManager = null;
                Logger.Info("Transporter system disabled or not configured");
            }
            
            // Parse category colors
            _categoryColors.Clear();
            foreach (var cat in config.JobCategories)
            {
                try
                {
                    var color = (Color)ColorConverter.ConvertFromString(cat.Color);
                    _categoryColors[cat.Name] = color;
                }
                catch
                {
                    _categoryColors[cat.Name] = Colors.Gray;
                }
            }
            
            // Override with view config colors if present
            foreach (var kvp in viewConfig.CategoryColors)
            {
                try
                {
                    var color = (Color)ColorConverter.ConvertFromString(kvp.Value);
                    _categoryColors[kvp.Key] = color;
                }
                catch { }
            }
            
            Logger.Info($"Config loaded: {config.Queues.Count} queues, {config.JobCategories.Count} job categories");
        }

        public void UpdateCategoryColor(string category, Color color)
        {
            _categoryColors[category] = color;
            _viewConfig.CategoryColors[category] = color.ToString();
        }

        public Color GetCategoryColor(string category)
        {
            return _categoryColors.TryGetValue(category, out var color) ? color : Colors.Gray;
        }

        public IEnumerable<string> GetCategories() => _config.JobCategories.Select(c => c.Name);

        /// <summary>
        /// Check if a job's category requires transporter for movement
        /// </summary>
        private bool JobRequiresTransporter(Job job)
        {
            if (_transporterManager == null || !_transporterManager.IsEnabled)
            {
                return false;
            }
            
            var category = _config.JobCategories.FirstOrDefault(c => c.Name == job.Category);
            bool requires = category?.RequiresTransporter ?? false;
            
            if (requires)
            {
                Logger.Info($"Job {job.Id} ({job.Category}) requires transporter");
            }
            
            return requires;
        }

        /// <summary>
        /// Get position for a node (input, exit, or queue id)
        /// </summary>
        private Point GetNodePosition(string nodeId)
        {
            if (_layoutManager != null && _layoutManager.IsEnabled)
            {
                if (nodeId == "input")
                {
                    var inputPos = _layoutManager.GetInputBufferPosition();
                    return new Point(inputPos.X + (inputPos.Width ?? 100) / 2, inputPos.Y + (inputPos.Height ?? 50) / 2);
                }
                else if (nodeId == "exit")
                {
                    var exitPos = _layoutManager.GetExitPoint();
                    if (exitPos != null)
                        return new Point(exitPos.X, exitPos.Y);
                    return new Point(800, 400);
                }
                else if (int.TryParse(nodeId, out int queueId))
                {
                    var queuePos = _layoutManager.GetQueuePosition(queueId);
                    if (queuePos != null)
                        return new Point(queuePos.X, queuePos.Y);
                    return new Point(400, 200 + queueId * 100);
                }
            }
            
            // Fallback for non-layout mode - use calculated positions
            if (nodeId == "input")
                return new Point(200, 50);
            else if (nodeId == "exit")
                return new Point(800, 400);
            else if (int.TryParse(nodeId, out int qId))
            {
                // Calculate queue position based on index (similar to InitializeVerticalLayout)
                return new Point(400, 150 + qId * 120);
            }
            
            return new Point(400, 300);
        }

        public void Initialize()
        {
            Logger.Info("Initializing QueueSystem...");
            
            _canvas.Children.Clear();
            _serviceQueues.Clear();
            QueueStats.Clear();
            SystemStats.Reset();
            _nextJobId = 1;
            
            // Build service time distribution lookup
            BuildServiceTimeDistributions();

            if (_layoutManager != null && _layoutManager.IsEnabled)
            {
                InitializeWithLayout();
            }
            else
            {
                InitializeVerticalLayout();
            }

            // Initialize transporters
            _transporterManager?.Initialize();

            Logger.Info($"Initialized with {_config.Queues.Count} queues");
            StatusChanged?.Invoke();
        }

        /// <summary>
        /// Initialize with automatic vertical layout (original behavior)
        /// </summary>
        private void InitializeVerticalLayout()
        {
            double inputBufferWidth = 700;
            double inputBufferHeight = 60;
            int itemsPerRow = (int)(inputBufferWidth / _spacing);
            
            double queueHeight = _circleRadius * 2 + 15;

            double inputY = 20;
            double queueStartY = inputY + inputBufferHeight + 30;

            _inputBuffer = new JobBuffer(_canvas, "Input Buffer", 
                100, inputY + 5, inputBufferWidth, inputBufferHeight, _spacing,
                Color.FromRgb(100, 149, 237), Color.FromRgb(240, 248, 255));
            _inputBuffer.SpeedMultiplier = _animationSpeedMultiplier;
            _inputBuffer.MaxCapacity = _config.System.InputBufferSize;
            _inputBuffer.ItemsPerRow = itemsPerRow;
            _inputBuffer.RowSpacing = 2;
            _inputBuffer.Draw(10, inputY);

            for (int i = 0; i < _config.Queues.Count; i++)
            {
                var qConfig = _config.Queues[i];
                double queueY = queueStartY + (i * (queueHeight + 15));
                
                // Width proportional to this queue's capacity
                double queueWidth = (qConfig.Capacity + 2) * _spacing + 20;
                
                var queue = new ServiceQueue(_canvas, qConfig.Id, qConfig.Name,
                    100, queueY + 5, queueWidth, queueHeight, _spacing, _random, 
                    qConfig.Capacity, qConfig.MinServiceTime, qConfig.MaxServiceTime);
                
                queue.SpeedMultiplier = _animationSpeedMultiplier;
                queue.ServiceTimeGenerator = CreateServiceTimeGenerator(qConfig.Id, qConfig);
                queue.JobCompleted += OnJobCompleted;
                queue.StatusChanged += () => StatusChanged?.Invoke();
                queue.Draw(10, queueY);
                
                _serviceQueues.Add(queue);
                QueueStats.Add(queue.Statistics);
            }
        }

        /// <summary>
        /// Initialize with custom canvas layout from configuration
        /// </summary>
        private void InitializeWithLayout()
        {
            // Draw paths first (so they appear behind everything)
            _layoutManager!.DrawPaths();

            // Create input buffer at configured position
            var inputPos = _layoutManager.GetInputBufferPosition();
            double inputWidth = inputPos.Width ?? 300;
            double inputHeight = inputPos.Height ?? 50;
            int itemsPerRow = Math.Max(1, (int)(inputWidth / _spacing));

            _inputBuffer = new JobBuffer(_canvas, "Input Buffer",
                inputPos.X, inputPos.Y, inputWidth, inputHeight, _spacing,
                Color.FromRgb(100, 149, 237), Color.FromRgb(240, 248, 255));
            _inputBuffer.SpeedMultiplier = _animationSpeedMultiplier;
            _inputBuffer.MaxCapacity = _config.System.InputBufferSize;
            _inputBuffer.ItemsPerRow = itemsPerRow;
            _inputBuffer.RowSpacing = 2;
            _inputBuffer.Draw(inputPos.X + inputPos.LabelOffsetX, inputPos.Y + inputPos.LabelOffsetY);

            // Create queues at configured positions
            double queueHeight = _circleRadius * 2 + 15;

            foreach (var qConfig in _config.Queues)
            {
                var qPos = _layoutManager.GetQueuePosition(qConfig.Id);
                
                double queueX, queueY;
                double queueWidth = (qConfig.Capacity + 2) * _spacing + 20;

                if (qPos != null)
                {
                    queueX = qPos.X;
                    queueY = qPos.Y;
                    if (qPos.Width.HasValue) queueWidth = qPos.Width.Value;
                    if (qPos.Height.HasValue) queueHeight = qPos.Height.Value;
                }
                else
                {
                    // Fallback position if not defined
                    queueX = 100;
                    queueY = 150 + qConfig.Id * (queueHeight + 20);
                }

                var queue = new ServiceQueue(_canvas, qConfig.Id, qConfig.Name,
                    queueX, queueY, queueWidth, queueHeight, _spacing, _random,
                    qConfig.Capacity, qConfig.MinServiceTime, qConfig.MaxServiceTime);

                Logger.Info($"Creating queue {qConfig.Id} with name: '{qConfig.Name}'");

                queue.SpeedMultiplier = _animationSpeedMultiplier;
                queue.ServiceTimeGenerator = CreateServiceTimeGenerator(qConfig.Id, qConfig);
                queue.JobCompleted += OnJobCompleted;
                queue.StatusChanged += () => StatusChanged?.Invoke();

                double labelX = qPos?.LabelOffsetX ?? -90;
                double labelY = qPos?.LabelOffsetY ?? 0;
                queue.Draw(queueX + labelX, queueY + labelY);

                _serviceQueues.Add(queue);
                QueueStats.Add(queue.Statistics);
            }

            // Draw exit point indicator if configured
            var exitPos = _layoutManager.GetExitPoint();
            if (exitPos != null)
            {
                DrawExitPoint(exitPos);
            }
        }

        /// <summary>
        /// Draw exit point indicator on canvas
        /// </summary>
        private void DrawExitPoint(NodePosition pos)
        {
            var exitLabel = new TextBlock
            {
                Text = "EXIT",
                FontSize = 11 * (_layoutManager?.Scale ?? 1.0),
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.DarkGreen
            };
            Canvas.SetLeft(exitLabel, pos.X - 15);
            Canvas.SetTop(exitLabel, pos.Y - 20);
            _canvas.Children.Add(exitLabel);

            var exitMarker = new System.Windows.Shapes.Ellipse
            {
                Width = 20 * (_layoutManager?.Scale ?? 1.0),
                Height = 20 * (_layoutManager?.Scale ?? 1.0),
                Fill = Brushes.LightGreen,
                Stroke = Brushes.DarkGreen,
                StrokeThickness = 2
            };
            Canvas.SetLeft(exitMarker, pos.X - 10 * (_layoutManager?.Scale ?? 1.0));
            Canvas.SetTop(exitMarker, pos.Y - 10 * (_layoutManager?.Scale ?? 1.0));
            _canvas.Children.Add(exitMarker);
        }

        private Job CreateJob()
        {
            // Select category based on spawn probabilities
            double roll = _random.NextDouble();
            double cumulative = 0;
            JobCategoryConfig? selectedCategory = null;
            
            foreach (var cat in _config.JobCategories)
            {
                cumulative += cat.SpawnProbability;
                if (roll <= cumulative)
                {
                    selectedCategory = cat;
                    break;
                }
            }
            
            selectedCategory ??= _config.JobCategories.FirstOrDefault() ?? new JobCategoryConfig { Name = "Default", Color = "#808080" };
            
            var color = _categoryColors.TryGetValue(selectedCategory.Name, out var c) ? c : Colors.Gray;
            
            var job = new Job
            {
                Id = _nextJobId++,
                Category = selectedCategory.Name
            };
            job.CreateVisual(_circleRadius, color);
            
            return job;
        }

        private ServiceQueue? SelectInitialQueue(Job job)
        {
            var category = _config.JobCategories.FirstOrDefault(c => c.Name == job.Category);
            if (category == null) return _serviceQueues.FirstOrDefault(q => q.CanAccept);
            
            double roll = _random.NextDouble();
            double cumulative = 0;
            
            foreach (var kvp in category.InitialQueueProbabilities)
            {
                cumulative += kvp.Value;
                if (roll <= cumulative)
                {
                    var queue = _serviceQueues.FirstOrDefault(q => q.QueueId == kvp.Key && q.CanAccept);
                    if (queue != null) return queue;
                }
            }
            
            // Fallback: find any available queue
            return _serviceQueues.FirstOrDefault(q => q.CanAccept);
        }

        private int SelectNextQueue(Job job, int currentQueueId)
        {
            var category = _config.JobCategories.FirstOrDefault(c => c.Name == job.Category);
            if (category == null) return -1;
            
            string queueKey = currentQueueId.ToString();
            if (!category.RoutingProbabilities.TryGetValue(queueKey, out var routing))
                return -1;
            
            double roll = _random.NextDouble();
            double cumulative = 0;
            
            foreach (var kvp in routing)
            {
                cumulative += kvp.Value;
                if (roll <= cumulative)
                {
                    return kvp.Key; // -1 means exit system
                }
            }
            
            return -1;
        }

        public void Start()
        {
            if (IsRunning)
            {
                Logger.Warn("Start called but already running");
                return;
            }
            
            Logger.Info("Starting simulation...");
            IsRunning = true;
            _simulationStartTime = DateTime.Now;
            _pausedDuration = TimeSpan.Zero;
            
            int initialJobs = Math.Min(20, _config.System.InputBufferSize);
            for (int i = 0; i < initialJobs; i++)
            {
                var job = CreateJob();
                _canvas.Children.Add(job.Container);
                _inputBuffer.AddJob(job);
                SystemStats.TotalJobsCreated++;
                SystemStats.JobsInSystem++;
            }
            
            ScheduleNextEntry();
            ScheduleJobGeneration();
        }

        public void Stop()
        {
            Logger.Info($"Stopping. Created={SystemStats.TotalJobsCreated}, Completed={SystemStats.TotalJobsCompleted}");
            
            IsRunning = false;
            IsPaused = false;
            _entryTimer.Stop();
            _jobGeneratorTimer.Stop();
            
            foreach (var queue in _serviceQueues)
            {
                queue.Stop();
            }
            
            _transporterManager?.Reset();
        }

        public void Pause()
        {
            if (!IsRunning || IsPaused) return;
            
            Logger.Info("Pausing simulation...");
            IsPaused = true;
            _pauseStartTime = DateTime.Now;
            _entryTimer.Stop();
            _jobGeneratorTimer.Stop();
            
            foreach (var queue in _serviceQueues)
            {
                queue.Pause();
            }
            
            _transporterManager?.Pause();
        }

        public void Resume()
        {
            if (!IsRunning || !IsPaused) return;
            
            Logger.Info("Resuming simulation...");
            IsPaused = false;
            
            if (_pauseStartTime.HasValue)
            {
                _pausedDuration += DateTime.Now - _pauseStartTime.Value;
                _pauseStartTime = null;
            }
            
            foreach (var queue in _serviceQueues)
            {
                queue.Resume();
            }
            
            _transporterManager?.Resume();
            
            ScheduleNextEntry();
            ScheduleJobGeneration();
        }

        public void Reset()
        {
            Logger.Info("Resetting...");
            Stop();
            
            var toRemove = _canvas.Children.OfType<Grid>().ToList();
            foreach (var item in toRemove)
            {
                _canvas.Children.Remove(item);
            }
            
            _inputBuffer?.Clear();
            foreach (var queue in _serviceQueues)
            {
                queue.Clear();
                queue.ResetStatistics();
            }
            SystemStats.Reset();
            _nextJobId = 1;
            
            Initialize();
        }

        private void ScheduleJobGeneration()
        {
            if (!IsRunning) return;
            
            int baseDelay = _random.Next(_config.System.MinJobGenerationDelay, _config.System.MaxJobGenerationDelay);
            int delay = (int)(baseDelay * _animationSpeedMultiplier);
            _jobGeneratorTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, delay));
            _jobGeneratorTimer.Start();
        }

        private void JobGeneratorTimer_Tick(object? sender, EventArgs e)
        {
            _jobGeneratorTimer.Stop();
            
            if (!IsRunning) return;
            
            if (!_inputBuffer.IsFull)
            {
                var job = CreateJob();
                _canvas.Children.Add(job.Container);
                _inputBuffer.AddJob(job);
                SystemStats.TotalJobsCreated++;
                SystemStats.JobsInSystem++;
                StatusChanged?.Invoke();
                
                // Try to schedule entry if not already scheduled
                ScheduleNextEntry();
            }
            
            ScheduleJobGeneration();
        }

        private void ScheduleNextEntry()
        {
            if (!IsRunning) return;
            if (_inputBuffer.Count == 0) return;
            if (_entryTimer.IsEnabled) return; // Already scheduled
            
            int baseDelay = _random.Next(_config.System.MinEntryDelay, _config.System.MaxEntryDelay);
            int delay = (int)(baseDelay * _animationSpeedMultiplier);
            _entryTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, delay));
            _entryTimer.Start();
        }

        private void EntryTimer_Tick(object? sender, EventArgs e)
        {
            _entryTimer.Stop();

            if (!IsRunning) return;
            if (_inputBuffer.Count == 0) return;

            var job = _inputBuffer.Jobs.FirstOrDefault();
            if (job == null)
            {
                ScheduleNextEntry();
                return;
            }

            var selectedQueue = SelectInitialQueue(job);
            
            if (selectedQueue != null)
            {
                // Check if path exists when layout is enabled
                if (_layoutManager != null && _layoutManager.IsEnabled)
                {
                    string fromNode = "input";
                    string toNode = selectedQueue.QueueId.ToString();
                    
                    if (!_layoutManager.HasPath(fromNode, toNode))
                    {
                        // Log error and reject job
                        string errorMsg = $"Job {job.Id} ({job.Category}) REJECTED: No path defined from Input to Queue {selectedQueue.QueueId}";
                        Logger.Error(errorMsg);
                        
                        // Remove job from input buffer and system
                        _inputBuffer.RemoveFirst();
                        _inputBuffer.Reposition();
                        _canvas.Children.Remove(job.Container);
                        SystemStats.JobsInSystem--;
                        SystemStats.JobsRejectedNoPath++;
                        StatusChanged?.Invoke();
                        
                        ScheduleNextEntry();
                        return;
                    }
                }
                
                _inputBuffer.RemoveFirst();
                _inputBuffer.Reposition();
                
                Logger.Debug($"Job {job.Id} ({job.Category}) -> Queue {selectedQueue.QueueId}");
                
                // Check if job requires transporter
                if (JobRequiresTransporter(job))
                {
                    var pickupPos = GetNodePosition("input");
                    var dropoffPos = GetNodePosition(selectedQueue.QueueId.ToString());
                    
                    // Position job at pickup point initially
                    Canvas.SetLeft(job.Container, pickupPos.X - _circleRadius);
                    Canvas.SetTop(job.Container, pickupPos.Y - _circleRadius);
                    
                    _transporterManager!.RequestTransport(
                        job,
                        "input",
                        selectedQueue.QueueId.ToString(),
                        pickupPos,
                        dropoffPos,
                        onPickedUp: () =>
                        {
                            Logger.Debug($"Job {job.Id} picked up by transporter");
                        },
                        onDelivered: () =>
                        {
                            Logger.Debug($"Job {job.Id} delivered to Queue {selectedQueue.QueueId}");
                            selectedQueue.AcceptJobAtPosition(job, () =>
                            {
                                StatusChanged?.Invoke();
                            });
                            ScheduleNextEntry();
                        });
                    
                    // Schedule next entry immediately (don't wait for transport)
                    ScheduleNextEntry();
                }
                // Use path animation if layout is enabled
                else if (_layoutManager != null && _layoutManager.IsEnabled)
                {
                    // Calculate animation duration based on path length
                    double pathLength = _layoutManager.GetPathLength("input", selectedQueue.QueueId.ToString());
                    double duration = Math.Max(0.2, (pathLength / 300.0) * _animationSpeedMultiplier);
                    
                    _layoutManager.AnimateAlongPath(job, "input", selectedQueue.QueueId.ToString(), duration, () =>
                    {
                        selectedQueue.AcceptJobAtPosition(job, () =>
                        {
                            StatusChanged?.Invoke();
                            ScheduleNextEntry();
                        });
                    });
                }
                else
                {
                    selectedQueue.AcceptJob(job, () =>
                    {
                        StatusChanged?.Invoke();
                        ScheduleNextEntry();
                    });
                }
            }
            else
            {
                // All queues full - retry after a short delay
                Logger.Debug("All queues full, retrying entry...");
                int delay = (int)(200 * _animationSpeedMultiplier);
                _entryTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(30, delay));
                _entryTimer.Start();
            }
        }

        private void OnJobCompleted(ServiceQueue sourceQueue, Job job)
        {
            int nextQueueId = SelectNextQueue(job, sourceQueue.QueueId);
            
            if (nextQueueId >= 0)
            {
                var targetQueue = _serviceQueues.FirstOrDefault(q => q.QueueId == nextQueueId && q.CanAccept);
                
                if (targetQueue != null)
                {
                    // Check if path exists when layout is enabled
                    if (_layoutManager != null && _layoutManager.IsEnabled)
                    {
                        string fromNode = sourceQueue.QueueId.ToString();
                        string toNode = targetQueue.QueueId.ToString();
                        
                        if (!_layoutManager.HasPath(fromNode, toNode))
                        {
                            // Log error and reject job
                            string errorMsg = $"Job {job.Id} ({job.Category}) REJECTED: No path defined from Queue {sourceQueue.QueueId} to Queue {targetQueue.QueueId}";
                            Logger.Error(errorMsg);
                            
                            // Remove job from system
                            _canvas.Children.Remove(job.Container);
                            SystemStats.JobsInSystem--;
                            SystemStats.JobsRejectedNoPath++;
                            StatusChanged?.Invoke();
                            return;
                        }
                    }
                    
                    Logger.Info($"Job {job.Id} ({job.Category}): Queue {sourceQueue.QueueId} -> Queue {nextQueueId}");
                    
                    // Make two-tone if moving to different queue
                    if (!job.SecondaryColor.HasValue)
                    {
                        job.MakeTwoTone(_categoryColors.TryGetValue(job.Category, out var c) ? 
                            Color.FromRgb((byte)(c.R/2), (byte)(c.G/2), (byte)(c.B/2)) : Colors.DarkGray);
                    }
                    
                    sourceQueue.Statistics.JobsRerouted++;
                    SystemStats.TotalReroutes++;
                    
                    // Check if job requires transporter
                    if (JobRequiresTransporter(job))
                    {
                        var pickupPos = GetNodePosition(sourceQueue.QueueId.ToString());
                        var dropoffPos = GetNodePosition(targetQueue.QueueId.ToString());
                        
                        _transporterManager!.RequestTransport(
                            job,
                            sourceQueue.QueueId.ToString(),
                            targetQueue.QueueId.ToString(),
                            pickupPos,
                            dropoffPos,
                            onPickedUp: () =>
                            {
                                Logger.Debug($"Job {job.Id} picked up for transfer to Queue {nextQueueId}");
                            },
                            onDelivered: () =>
                            {
                                Logger.Debug($"Job {job.Id} delivered to Queue {nextQueueId}");
                                targetQueue.AcceptJobAtPosition(job);
                                StatusChanged?.Invoke();
                            });
                        return;
                    }
                    // Use path animation if layout is enabled
                    else if (_layoutManager != null && _layoutManager.IsEnabled)
                    {
                        double pathLength = _layoutManager.GetPathLength(
                            sourceQueue.QueueId.ToString(), targetQueue.QueueId.ToString());
                        double duration = Math.Max(0.2, (pathLength / 300.0) * _animationSpeedMultiplier);
                        
                        _layoutManager.AnimateAlongPath(job, 
                            sourceQueue.QueueId.ToString(), 
                            targetQueue.QueueId.ToString(), 
                            duration, () =>
                        {
                            targetQueue.AcceptJobAtPosition(job);
                            StatusChanged?.Invoke();
                        });
                    }
                    else
                    {
                        targetQueue.AcceptJob(job);
                        StatusChanged?.Invoke();
                    }
                    return;
                }
            }
            
            // Job exits system
            Logger.Debug($"Job {job.Id} ({job.Category}) completed after {job.TimesServiced} services");
            
            // Check if job requires transporter for exit
            if (JobRequiresTransporter(job))
            {
                var pickupPos = GetNodePosition(sourceQueue.QueueId.ToString());
                var dropoffPos = GetNodePosition("exit");
                
                _transporterManager!.RequestTransport(
                    job,
                    sourceQueue.QueueId.ToString(),
                    "exit",
                    pickupPos,
                    dropoffPos,
                    onPickedUp: () =>
                    {
                        Logger.Debug($"Job {job.Id} picked up for exit");
                    },
                    onDelivered: () =>
                    {
                        Logger.Debug($"Job {job.Id} delivered to exit");
                        _canvas.Children.Remove(job.Container);
                        SystemStats.TotalJobsCompleted++;
                        SystemStats.JobsInSystem--;
                        StatusChanged?.Invoke();
                    });
                return;
            }
            
            // Animate to exit point if layout is enabled
            if (_layoutManager != null && _layoutManager.IsEnabled)
            {
                var exitPoint = _layoutManager.GetExitPoint();
                if (exitPoint != null)
                {
                    string fromNode = sourceQueue.QueueId.ToString();
                    
                    // Check if path to exit exists
                    if (!_layoutManager.HasPath(fromNode, "exit"))
                    {
                        // Log error and reject job
                        string errorMsg = $"Job {job.Id} ({job.Category}) REJECTED: No path defined from Queue {sourceQueue.QueueId} to Exit";
                        Logger.Error(errorMsg);
                        
                        // Remove job from system
                        _canvas.Children.Remove(job.Container);
                        SystemStats.JobsInSystem--;
                        SystemStats.JobsRejectedNoPath++;
                        StatusChanged?.Invoke();
                        return;
                    }
                    
                    double pathLength = _layoutManager.GetPathLength(sourceQueue.QueueId.ToString(), "exit");
                    double duration = Math.Max(0.2, (pathLength / 300.0) * _animationSpeedMultiplier);
                    
                    _layoutManager.AnimateAlongPath(job,
                        sourceQueue.QueueId.ToString(),
                        "exit",
                        duration, () =>
                    {
                        _canvas.Children.Remove(job.Container);
                        SystemStats.TotalJobsCompleted++;
                        SystemStats.JobsInSystem--;
                        StatusChanged?.Invoke();
                    });
                    return;
                }
            }
            
            // Direct removal (no exit animation)
            _canvas.Children.Remove(job.Container);
            SystemStats.TotalJobsCompleted++;
            SystemStats.JobsInSystem--;
            StatusChanged?.Invoke();
        }

        public string GetStatus()
        {
            var queueCounts = _serviceQueues.Select(q => $"Q{q.QueueId + 1}:{q.Count}/{q.MaxCapacity}");
            return $"Input: {_inputBuffer.Count} | {string.Join(" ", queueCounts)}";
        }

        public double GetSimulationTime()
        {
            if (!IsRunning) return 0;
            
            var elapsed = DateTime.Now - _simulationStartTime;
            var activeTime = elapsed - _pausedDuration;
            
            // If currently paused, subtract current pause duration
            if (IsPaused && _pauseStartTime.HasValue)
            {
                activeTime -= (DateTime.Now - _pauseStartTime.Value);
            }
            
            return activeTime.TotalMilliseconds;
        }
    }
}
