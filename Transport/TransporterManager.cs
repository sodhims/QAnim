using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using QueueAnimation.Configuration;
using QueueAnimation.Core;
using QueueAnimation.Layout;

namespace QueueAnimation.Transport
{
    /// <summary>
    /// Manages all transporters in the simulation
    /// </summary>
    public class TransporterManager
    {
        private readonly Canvas _canvas;
        private readonly TransporterSystemConfig _config;
        private readonly LayoutManager? _layoutManager;
        
        private readonly List<Transporter> _transporters = new();
        private readonly Queue<TransportRequest> _unassignedRequests = new();
        private readonly List<Polyline> _pathVisuals = new();
        
        private bool _isPaused;
        private double _speedMultiplier = 1.0;
        
        // Statistics
        private int _totalTransportRequests;
        private int _completedTransports;

        public bool IsEnabled => _config.Enabled;
        public bool IsPaused => _isPaused;
        public int TransporterCount => _transporters.Count;
        public int ActiveTransporters => _transporters.Count(t => t.State != TransporterState.Idle);
        
        public event Action? StatusChanged;

        public double SpeedMultiplier
        {
            get => _speedMultiplier;
            set
            {
                _speedMultiplier = Math.Max(0.1, value);
                foreach (var t in _transporters)
                {
                    t.SpeedMultiplier = _speedMultiplier;
                }
            }
        }

        public TransporterManager(Canvas canvas, TransporterSystemConfig config, LayoutManager? layoutManager)
        {
            _canvas = canvas;
            _config = config;
            _layoutManager = layoutManager;
        }

        /// <summary>
        /// Initialize all transporters from config
        /// </summary>
        public void Initialize()
        {
            Logger.Info($"TransporterManager.Initialize() called. Enabled={_config.Enabled}, TransporterCount={_config.Transporters.Count}");
            
            Clear();
            
            if (!_config.Enabled)
            {
                Logger.Info("Transporter system is disabled");
                return;
            }
            
            foreach (var tc in _config.Transporters.Where(t => t.Enabled))
            {
                Logger.Info($"Creating transporter: Id={tc.Id}, Name={tc.Name}, Home=({tc.HomeX},{tc.HomeY})");
                var transporter = new Transporter(tc, _canvas, _config.LoadUnloadTimeMs);
                transporter.SpeedMultiplier = _speedMultiplier;
                transporter.StateChanged += () => StatusChanged?.Invoke();
                transporter.RequestCompleted += () =>
                {
                    _completedTransports++;
                    ProcessUnassignedRequests();
                    StatusChanged?.Invoke();
                };
                
                _transporters.Add(transporter);
                transporter.Initialize();
            }
            
            if (_config.ShowTransporterPaths)
            {
                DrawTransporterPaths();
            }
            
            Logger.Info($"TransporterManager initialized with {_transporters.Count} transporters");
        }

        /// <summary>
        /// Request transport for a job between nodes
        /// </summary>
        public bool RequestTransport(Job job, string fromNode, string toNode, 
            Point pickupPosition, Point dropoffPosition,
            Action? onPickedUp = null, Action? onDelivered = null)
        {
            Logger.Info($"TransporterManager.RequestTransport: Job={job?.Id}, From={fromNode}, To={toNode}, Enabled={_config.Enabled}, TransporterCount={_transporters.Count}");
            
            if (!_config.Enabled || _transporters.Count == 0)
            {
                Logger.Info($"TransporterManager: Request rejected - Enabled={_config.Enabled}, Count={_transporters.Count}");
                return false;
            }

            var request = new TransportRequest
            {
                Job = job!,
                FromNode = fromNode,
                ToNode = toNode,
                PickupPosition = pickupPosition,
                DropoffPosition = dropoffPosition,
                OnPickedUp = onPickedUp,
                OnDelivered = onDelivered,
                RequestTime = DateTime.Now
            };

            _totalTransportRequests++;
            
            // Find best transporter
            var transporter = FindBestTransporter(request);
            
            if (transporter != null)
            {
                Logger.Info($"TransporterManager: Assigning to Transporter {transporter.Id}");
                transporter.RequestTransport(request);
                StatusChanged?.Invoke();
                return true;
            }
            
            // No transporter available - queue request
            _unassignedRequests.Enqueue(request);
            Logger.Info($"Transport request queued - no transporter available for {fromNode} -> {toNode}");
            return true;
        }

        /// <summary>
        /// Find the best transporter for a request
        /// </summary>
        private Transporter? FindBestTransporter(TransportRequest request)
        {
            var candidates = _transporters
                .Where(t => t.IsEnabled)
                .Where(t => CanServiceNodes(t, request.FromNode, request.ToNode))
                .ToList();

            if (candidates.Count == 0) return null;

            // Priority 1: Idle transporters - pick closest to pickup
            var idleTransporters = candidates
                .Where(t => t.State == TransporterState.Idle || t.State == TransporterState.Roving)
                .ToList();
            
            if (idleTransporters.Count > 0)
            {
                return idleTransporters
                    .OrderBy(t => Distance(t.CurrentPosition, request.PickupPosition))
                    .First();
            }

            // Priority 2: Transporters with capacity - pick one with most capacity
            var withCapacity = candidates
                .Where(t => t.HasCapacity)
                .ToList();
            
            if (withCapacity.Count > 0)
            {
                return withCapacity
                    .OrderByDescending(t => t.Capacity - t.CurrentLoad)
                    .First();
            }

            // Priority 3: Any transporter (will queue)
            return candidates.FirstOrDefault();
        }

        private bool CanServiceNodes(Transporter t, string fromNode, string toNode)
        {
            if (t.ServiceableNodes.Count == 0) return true;
            return t.ServiceableNodes.Contains(fromNode) || t.ServiceableNodes.Contains(toNode);
        }

        private double Distance(Point a, Point b)
        {
            return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        }

        /// <summary>
        /// Process any unassigned requests when a transporter becomes available
        /// </summary>
        private void ProcessUnassignedRequests()
        {
            while (_unassignedRequests.Count > 0)
            {
                var request = _unassignedRequests.Peek();
                var transporter = FindBestTransporter(request);
                
                if (transporter != null && 
                    (transporter.State == TransporterState.Idle || transporter.State == TransporterState.Roving))
                {
                    _unassignedRequests.Dequeue();
                    transporter.RequestTransport(request);
                }
                else
                {
                    break;
                }
            }
        }

        /// <summary>
        /// Draw roving paths on canvas
        /// </summary>
        private void DrawTransporterPaths()
        {
            ClearPathVisuals();
            
            var pathColor = (Color)ColorConverter.ConvertFromString(_config.TransporterPathColor);
            var brush = new SolidColorBrush(pathColor);
            
            foreach (var tc in _config.Transporters.Where(t => t.Enabled && t.RovingPath.Count > 1))
            {
                var points = new PointCollection();
                points.Add(new Point(tc.HomeX, tc.HomeY));
                
                foreach (var wp in tc.RovingPath)
                {
                    points.Add(new Point(wp.X, wp.Y));
                }
                
                // Close the loop
                points.Add(new Point(tc.HomeX, tc.HomeY));
                
                var polyline = new Polyline
                {
                    Points = points,
                    Stroke = brush,
                    StrokeThickness = 2,
                    StrokeDashArray = new DoubleCollection { 4, 2 },
                    Opacity = 0.6
                };
                
                Canvas.SetZIndex(polyline, 5);
                _canvas.Children.Add(polyline);
                _pathVisuals.Add(polyline);
            }
        }

        private void ClearPathVisuals()
        {
            foreach (var visual in _pathVisuals)
            {
                _canvas.Children.Remove(visual);
            }
            _pathVisuals.Clear();
        }

        /// <summary>
        /// Pause all transporters
        /// </summary>
        public void Pause()
        {
            _isPaused = true;
            foreach (var t in _transporters)
            {
                t.Pause();
            }
        }

        /// <summary>
        /// Resume all transporters
        /// </summary>
        public void Resume()
        {
            _isPaused = false;
            foreach (var t in _transporters)
            {
                t.Resume();
            }
        }

        /// <summary>
        /// Reset all transporters
        /// </summary>
        public void Reset()
        {
            _totalTransportRequests = 0;
            _completedTransports = 0;
            _unassignedRequests.Clear();
            
            foreach (var t in _transporters)
            {
                t.Reset();
            }
        }

        /// <summary>
        /// Clear all transporters
        /// </summary>
        public void Clear()
        {
            foreach (var t in _transporters)
            {
                t.Remove();
            }
            _transporters.Clear();
            ClearPathVisuals();
            _unassignedRequests.Clear();
        }

        /// <summary>
        /// Get statistics for all transporters
        /// </summary>
        public TransportStatistics GetStatistics()
        {
            return new TransportStatistics
            {
                TotalRequests = _totalTransportRequests,
                CompletedTransports = _completedTransports,
                PendingRequests = _unassignedRequests.Count,
                ActiveTransporters = _transporters.Count(t => t.State != TransporterState.Idle),
                IdleTransporters = _transporters.Count(t => t.State == TransporterState.Idle),
                TransporterStatuses = _transporters.Select(t => new TransporterStatus
                {
                    Id = t.Id,
                    Name = t.Name,
                    State = t.State.ToString(),
                    CurrentLoad = t.CurrentLoad,
                    Capacity = t.Capacity
                }).ToList()
            };
        }
    }

    /// <summary>
    /// Transport system statistics
    /// </summary>
    public class TransportStatistics
    {
        public int TotalRequests { get; set; }
        public int CompletedTransports { get; set; }
        public int PendingRequests { get; set; }
        public int ActiveTransporters { get; set; }
        public int IdleTransporters { get; set; }
        public List<TransporterStatus> TransporterStatuses { get; set; } = new();
    }

    /// <summary>
    /// Status of a single transporter
    /// </summary>
    public class TransporterStatus
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string State { get; set; } = "";
        public int CurrentLoad { get; set; }
        public int Capacity { get; set; }
    }
}
