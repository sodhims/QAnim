using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using QueueAnimation.Configuration;
using QueueAnimation.Core;

namespace QueueAnimation.Transport
{
    /// <summary>
    /// State of a transporter
    /// </summary>
    public enum TransporterState
    {
        Idle,
        MovingToPickup,
        Loading,
        MovingToDropoff,
        Unloading,
        Roving,
        ReturningHome
    }

    /// <summary>
    /// Movement mode for a transporter
    /// </summary>
    public enum TransporterMode
    {
        /// <summary>Waits at last location until called</summary>
        OnDemand,
        /// <summary>Returns to home position when idle</summary>
        Homing,
        /// <summary>Continuously follows a predefined path</summary>
        Roving
    }

    /// <summary>
    /// Represents a transport request for a job
    /// </summary>
    public class TransportRequest
    {
        public Job Job { get; set; } = null!;
        public string FromNode { get; set; } = "";
        public string ToNode { get; set; } = "";
        public Point PickupPosition { get; set; }
        public Point DropoffPosition { get; set; }
        public Action? OnPickedUp { get; set; }
        public Action? OnDelivered { get; set; }
        public DateTime RequestTime { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// Represents a single transporter/AGV that moves jobs between locations
    /// </summary>
    public class Transporter
    {
        private readonly TransporterConfig _config;
        private readonly Canvas _canvas;
        private readonly int _loadUnloadTimeMs;
        
        private Border _container = null!;
        private Rectangle _body = null!;
        private TextBlock _label = null!;
        private StackPanel _jobsPanel = null!;
        
        private Point _currentPosition;
        private Point _homePosition;
        private TransporterState _state = TransporterState.Idle;
        private TransporterMode _mode;
        
        private readonly List<Job> _carriedJobs = new();
        private readonly Queue<TransportRequest> _pendingRequests = new();
        private TransportRequest? _currentRequest;
        
        private Storyboard? _currentAnimation;
        private DispatcherTimer? _loadUnloadTimer;
        private bool _isPaused;
        private double _speedMultiplier = 1.0;
        
        // Roving mode
        private int _currentWaypointIndex;
        private DispatcherTimer? _dwellTimer;

        public int Id => _config.Id;
        public string Name => _config.Name;
        public TransporterState State => _state;
        public int Capacity => _config.Capacity;
        public int CurrentLoad => _carriedJobs.Count;
        public bool HasCapacity => _carriedJobs.Count < _config.Capacity;
        public Point CurrentPosition => _currentPosition;
        public bool IsEnabled => _config.Enabled;
        public bool IsPaused => _isPaused;
        public List<string> ServiceableNodes => _config.ServiceableNodes;

        public event Action? StateChanged;
        public event Action? RequestCompleted;

        public double SpeedMultiplier
        {
            get => _speedMultiplier;
            set => _speedMultiplier = Math.Max(0.1, value);
        }

        public Transporter(TransporterConfig config, Canvas canvas, int loadUnloadTimeMs)
        {
            _config = config;
            _canvas = canvas;
            _loadUnloadTimeMs = loadUnloadTimeMs;
            
            _homePosition = new Point(config.HomeX, config.HomeY);
            _currentPosition = _homePosition;
            
            _mode = Enum.TryParse<TransporterMode>(config.Mode, out var mode) 
                ? mode : TransporterMode.OnDemand;

            Logger.Info($"Transporter {config.Id} ({config.Name}) created at ({_homePosition.X}, {_homePosition.Y}), Mode={_mode}");
            CreateVisual();
        }

        /// <summary>
        /// Create the visual representation - grey square with rounded corners and black border
        /// Size is 2x a typical job circle (job radius=8, so 2x diameter = 32)
        /// </summary>
        private void CreateVisual()
        {
            double size = 32; // 2x job circle diameter (8 radius * 2 = 16, * 2 = 32)
            
            Logger.Info($"Transporter {_config.Id}: Creating visual at ({_currentPosition.X}, {_currentPosition.Y}), size={size}");
            
            _container = new Border
            {
                Width = size,
                Height = size,
                Background = Brushes.Transparent
            };

            var grid = new Grid();
            _container.Child = grid;

            // Transporter body - grey square with rounded corners and thick black border
            _body = new Rectangle
            {
                Width = size,
                Height = size,
                Fill = new SolidColorBrush(Colors.Gray),
                Stroke = Brushes.Black,
                StrokeThickness = 3,
                RadiusX = 6,
                RadiusY = 6
            };
            grid.Children.Add(_body);

            // Label (first 3 chars of name or T+Id)
            _label = new TextBlock
            {
                Text = _config.Name.Length > 0 
                    ? _config.Name.Substring(0, Math.Min(3, _config.Name.Length)) 
                    : $"T{_config.Id}",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(_label);

            // Panel for showing carried jobs (on top of transporter)
            _jobsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -14, 0, 0)
            };
            grid.Children.Add(_jobsPanel);

            // Position on canvas
            Canvas.SetLeft(_container, _currentPosition.X - size / 2);
            Canvas.SetTop(_container, _currentPosition.Y - size / 2);
            Canvas.SetZIndex(_container, 100);
            
            _canvas.Children.Add(_container);
            Logger.Info($"Transporter {_config.Id}: Added to canvas at Left={_currentPosition.X - size / 2}, Top={_currentPosition.Y - size / 2}");
        }

        /// <summary>
        /// Initialize transporter - start roving if in roving mode
        /// </summary>
        public void Initialize()
        {
            if (_mode == TransporterMode.Roving && _config.RovingPath.Count > 0)
            {
                _state = TransporterState.Roving;
                _currentWaypointIndex = 0;
                MoveToNextWaypoint();
            }
        }

        /// <summary>
        /// Request this transporter to move a job
        /// </summary>
        public bool RequestTransport(TransportRequest request)
        {
            Logger.Info($"Transporter {_config.Id}: RequestTransport from {request.FromNode} to {request.ToNode}, Job={request.Job?.Id}");
            
            if (!_config.Enabled)
            {
                Logger.Info($"Transporter {_config.Id}: Rejected - not enabled");
                return false;
            }
            
            // Check if we service these nodes
            if (_config.ServiceableNodes.Count > 0)
            {
                if (!_config.ServiceableNodes.Contains(request.FromNode) &&
                    !_config.ServiceableNodes.Contains(request.ToNode))
                {
                    Logger.Info($"Transporter {_config.Id}: Rejected - doesn't service nodes {request.FromNode} or {request.ToNode}");
                    return false;
                }
            }

            _pendingRequests.Enqueue(request);
            Logger.Info($"Transporter {_config.Id}: Request queued. State={_state}, PendingCount={_pendingRequests.Count}");
            
            // If idle or roving, start processing
            if (_state == TransporterState.Idle || _state == TransporterState.Roving)
            {
                ProcessNextRequest();
            }
            
            return true;
        }

        private void ProcessNextRequest()
        {
            Logger.Info($"Transporter {_config.Id}: ProcessNextRequest, PendingCount={_pendingRequests.Count}");
            
            if (_pendingRequests.Count == 0)
            {
                // No more requests
                if (_mode == TransporterMode.Homing && _state != TransporterState.ReturningHome)
                {
                    ReturnHome();
                }
                else if (_mode == TransporterMode.Roving)
                {
                    _state = TransporterState.Roving;
                    MoveToNextWaypoint();
                }
                else
                {
                    _state = TransporterState.Idle;
                    StateChanged?.Invoke();
                }
                return;
            }

            _currentRequest = _pendingRequests.Dequeue();
            _state = TransporterState.MovingToPickup;
            StateChanged?.Invoke();
            
            Logger.Info($"Transporter {_config.Id}: Moving to pickup at ({_currentRequest.PickupPosition.X}, {_currentRequest.PickupPosition.Y})");
            MoveTo(_currentRequest.PickupPosition, OnArrivedAtPickup);
        }

        private void OnArrivedAtPickup()
        {
            if (_currentRequest == null) return;
            
            _state = TransporterState.Loading;
            StateChanged?.Invoke();
            
            // Start load timer
            _loadUnloadTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(_loadUnloadTimeMs / _speedMultiplier)
            };
            _loadUnloadTimer.Tick += (s, e) =>
            {
                _loadUnloadTimer.Stop();
                CompleteLoading();
            };
            _loadUnloadTimer.Start();
        }

        private void CompleteLoading()
        {
            if (_currentRequest == null) return;
            
            // Pick up the job
            var job = _currentRequest.Job;
            _carriedJobs.Add(job);
            
            // Hide job visual (it's now "on" the transporter)
            if (job.Container != null)
            {
                job.Container.Visibility = Visibility.Collapsed;
            }
            
            UpdateJobVisuals();
            _currentRequest.OnPickedUp?.Invoke();
            
            // Move to dropoff
            _state = TransporterState.MovingToDropoff;
            StateChanged?.Invoke();
            
            MoveTo(_currentRequest.DropoffPosition, OnArrivedAtDropoff);
        }

        private void OnArrivedAtDropoff()
        {
            if (_currentRequest == null) return;
            
            _state = TransporterState.Unloading;
            StateChanged?.Invoke();
            
            // Start unload timer
            _loadUnloadTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(_loadUnloadTimeMs / _speedMultiplier)
            };
            _loadUnloadTimer.Tick += (s, e) =>
            {
                _loadUnloadTimer.Stop();
                CompleteUnloading();
            };
            _loadUnloadTimer.Start();
        }

        private void CompleteUnloading()
        {
            if (_currentRequest == null) return;
            
            var job = _currentRequest.Job;
            _carriedJobs.Remove(job);
            
            // Show job at dropoff position
            if (job.Container != null)
            {
                Canvas.SetLeft(job.Container, _currentRequest.DropoffPosition.X - 8);
                Canvas.SetTop(job.Container, _currentRequest.DropoffPosition.Y - 8);
                job.Container.Visibility = Visibility.Visible;
            }
            
            UpdateJobVisuals();
            _currentRequest.OnDelivered?.Invoke();
            
            RequestCompleted?.Invoke();
            _currentRequest = null;
            
            // Process next request or return to idle/home/roving
            ProcessNextRequest();
        }

        private void ReturnHome()
        {
            _state = TransporterState.ReturningHome;
            StateChanged?.Invoke();
            
            MoveTo(_homePosition, () =>
            {
                _state = TransporterState.Idle;
                StateChanged?.Invoke();
                
                // Check if any requests came in while returning
                if (_pendingRequests.Count > 0)
                {
                    ProcessNextRequest();
                }
            });
        }

        private void MoveToNextWaypoint()
        {
            if (_config.RovingPath.Count == 0) return;
            if (_state != TransporterState.Roving) return;
            
            var waypoint = _config.RovingPath[_currentWaypointIndex];
            var targetPos = new Point(waypoint.X, waypoint.Y);
            
            MoveTo(targetPos, () =>
            {
                // Check for pending requests at this waypoint
                if (_pendingRequests.Count > 0)
                {
                    ProcessNextRequest();
                    return;
                }
                
                // Dwell at waypoint if configured
                if (waypoint.DwellTimeMs > 0)
                {
                    _dwellTimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(waypoint.DwellTimeMs / _speedMultiplier)
                    };
                    _dwellTimer.Tick += (s, e) =>
                    {
                        _dwellTimer.Stop();
                        AdvanceToNextWaypoint();
                    };
                    _dwellTimer.Start();
                }
                else
                {
                    AdvanceToNextWaypoint();
                }
            });
        }

        private void AdvanceToNextWaypoint()
        {
            _currentWaypointIndex = (_currentWaypointIndex + 1) % _config.RovingPath.Count;
            
            // Check for pending requests before moving
            if (_pendingRequests.Count > 0)
            {
                ProcessNextRequest();
            }
            else
            {
                MoveToNextWaypoint();
            }
        }

        /// <summary>
        /// Move transporter to a position
        /// </summary>
        private void MoveTo(Point target, Action onComplete)
        {
            var distance = Math.Sqrt(
                Math.Pow(target.X - _currentPosition.X, 2) + 
                Math.Pow(target.Y - _currentPosition.Y, 2));
            
            if (distance < 1)
            {
                _currentPosition = target;
                onComplete();
                return;
            }
            
            var speed = _config.Speed * _speedMultiplier;
            var durationMs = (distance / speed) * 1000;
            var duration = TimeSpan.FromMilliseconds(Math.Max(50, durationMs));

            _currentAnimation?.Stop();
            
            var storyboard = new Storyboard();
            
            var animX = new DoubleAnimation
            {
                From = Canvas.GetLeft(_container),
                To = target.X - _container.Width / 2,
                Duration = duration,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            Storyboard.SetTarget(animX, _container);
            Storyboard.SetTargetProperty(animX, new PropertyPath(Canvas.LeftProperty));
            storyboard.Children.Add(animX);
            
            var animY = new DoubleAnimation
            {
                From = Canvas.GetTop(_container),
                To = target.Y - _container.Height / 2,
                Duration = duration,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            Storyboard.SetTarget(animY, _container);
            Storyboard.SetTargetProperty(animY, new PropertyPath(Canvas.TopProperty));
            storyboard.Children.Add(animY);
            
            storyboard.Completed += (s, e) =>
            {
                _currentPosition = target;
                _currentAnimation = null;
                onComplete();
            };
            
            _currentAnimation = storyboard;
            storyboard.Begin();
        }

        /// <summary>
        /// Update job indicator visuals on transporter
        /// </summary>
        private void UpdateJobVisuals()
        {
            _jobsPanel.Children.Clear();
            
            foreach (var job in _carriedJobs)
            {
                var indicator = new Ellipse
                {
                    Width = 10,
                    Height = 10,
                    Fill = Brushes.Orange,
                    Stroke = Brushes.White,
                    StrokeThickness = 1,
                    Margin = new Thickness(1, 0, 1, 0)
                };
                _jobsPanel.Children.Add(indicator);
            }
        }

        /// <summary>
        /// Pause transporter movement
        /// </summary>
        public void Pause()
        {
            _isPaused = true;
            _currentAnimation?.Pause();
            _loadUnloadTimer?.Stop();
            _dwellTimer?.Stop();
        }

        /// <summary>
        /// Resume transporter movement
        /// </summary>
        public void Resume()
        {
            _isPaused = false;
            _currentAnimation?.Resume();
            _loadUnloadTimer?.Start();
            _dwellTimer?.Start();
        }

        /// <summary>
        /// Reset transporter to initial state
        /// </summary>
        public void Reset()
        {
            _currentAnimation?.Stop();
            _loadUnloadTimer?.Stop();
            _dwellTimer?.Stop();
            
            _carriedJobs.Clear();
            _pendingRequests.Clear();
            _currentRequest = null;
            
            _currentPosition = _homePosition;
            Canvas.SetLeft(_container, _homePosition.X - _container.Width / 2);
            Canvas.SetTop(_container, _homePosition.Y - _container.Height / 2);
            
            _state = TransporterState.Idle;
            _currentWaypointIndex = 0;
            
            UpdateJobVisuals();
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Remove transporter from canvas
        /// </summary>
        public void Remove()
        {
            _currentAnimation?.Stop();
            _loadUnloadTimer?.Stop();
            _dwellTimer?.Stop();
            _canvas.Children.Remove(_container);
        }
    }
}
