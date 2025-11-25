using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using QueueAnimation.Core;
using QueueAnimation.Configuration;

namespace QueueAnimation.Layout
{
    /// <summary>
    /// Manages custom canvas layouts with positioned queues and animated paths
    /// </summary>
    public class LayoutManager
    {
        private readonly Canvas _canvas;
        private readonly LayoutConfig _config;
        private readonly Dictionary<string, Point> _nodePositions = new();
        private readonly Dictionary<string, List<Point>> _pathPoints = new();
        private readonly List<UIElement> _pathElements = new();
        
        public double Scale => _config.Scale;
        public bool IsEnabled => _config.Enabled;

        public LayoutManager(Canvas canvas, LayoutConfig config)
        {
            _canvas = canvas;
            _config = config;
            BuildNodePositions();
            BuildPathPoints();
        }

        /// <summary>
        /// Build lookup dictionary of node center positions
        /// </summary>
        private void BuildNodePositions()
        {
            _nodePositions.Clear();
            
            // Input buffer position (center of buffer)
            var input = _config.InputBuffer;
            _nodePositions["input"] = new Point(
                input.X + (input.Width ?? 100) / 2,
                input.Y + (input.Height ?? 40) / 2
            );

            // Queue positions
            foreach (var kvp in _config.QueuePositions)
            {
                var pos = kvp.Value;
                _nodePositions[kvp.Key.ToString()] = new Point(pos.X, pos.Y);
            }

            // Exit point
            if (_config.ExitPoint != null)
            {
                _nodePositions["exit"] = new Point(_config.ExitPoint.X, _config.ExitPoint.Y);
            }
        }

        /// <summary>
        /// Build complete path point lists including waypoints
        /// </summary>
        private void BuildPathPoints()
        {
            _pathPoints.Clear();

            foreach (var path in _config.Paths)
            {
                string key = $"{path.From}->{path.To}";
                var points = new List<Point>();

                // Start point
                if (_nodePositions.TryGetValue(path.From, out var fromPoint))
                {
                    points.Add(fromPoint);
                }

                // Waypoints
                foreach (var wp in path.Waypoints)
                {
                    points.Add(new Point(wp.X, wp.Y));
                }

                // End point
                if (_nodePositions.TryGetValue(path.To, out var toPoint))
                {
                    points.Add(toPoint);
                }

                if (points.Count >= 2)
                {
                    _pathPoints[key] = points;
                }
            }
        }

        /// <summary>
        /// Get the configured position for a queue
        /// </summary>
        public NodePosition? GetQueuePosition(int queueId)
        {
            return _config.QueuePositions.TryGetValue(queueId, out var pos) ? pos : null;
        }

        /// <summary>
        /// Get input buffer configuration
        /// </summary>
        public NodePosition GetInputBufferPosition() => _config.InputBuffer;

        /// <summary>
        /// Get exit point position
        /// </summary>
        public NodePosition? GetExitPoint() => _config.ExitPoint;

        /// <summary>
        /// Draw all configured paths on the canvas
        /// </summary>
        public void DrawPaths()
        {
            if (!_config.ShowPaths) return;

            ClearPaths();

            var pathColor = Colors.LightGray;
            try
            {
                pathColor = (Color)ColorConverter.ConvertFromString(_config.PathColor);
            }
            catch { }

            foreach (var path in _config.Paths)
            {
                string key = $"{path.From}->{path.To}";
                if (!_pathPoints.TryGetValue(key, out var points) || points.Count < 2)
                    continue;

                // Determine path color
                var lineColor = pathColor;
                if (!string.IsNullOrEmpty(path.Color))
                {
                    try
                    {
                        lineColor = (Color)ColorConverter.ConvertFromString(path.Color);
                    }
                    catch { }
                }

                // Draw path as polyline
                var polyline = new Polyline
                {
                    Stroke = new SolidColorBrush(lineColor),
                    StrokeThickness = _config.PathThickness,
                    StrokeDashArray = new DoubleCollection { 4, 2 },
                    Opacity = 0.6
                };

                foreach (var pt in points)
                {
                    polyline.Points.Add(pt);
                }

                // Add arrow at end
                if (points.Count >= 2)
                {
                    var arrow = CreateArrow(points[^2], points[^1], lineColor);
                    _canvas.Children.Insert(0, arrow);
                    _pathElements.Add(arrow);
                }

                _canvas.Children.Insert(0, polyline);
                _pathElements.Add(polyline);
            }
        }

        /// <summary>
        /// Create an arrow head at the end of a path
        /// </summary>
        private Polygon CreateArrow(Point from, Point to, Color color)
        {
            double angle = Math.Atan2(to.Y - from.Y, to.X - from.X);
            double arrowSize = 8 * _config.Scale;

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
                Opacity = 0.6
            };
        }

        /// <summary>
        /// Clear all drawn path elements
        /// </summary>
        public void ClearPaths()
        {
            foreach (var element in _pathElements)
            {
                _canvas.Children.Remove(element);
            }
            _pathElements.Clear();
        }

        /// <summary>
        /// Check if a path exists between two nodes
        /// </summary>
        /// <param name="from">Source node ID</param>
        /// <param name="to">Destination node ID</param>
        /// <returns>True if path is defined, false otherwise</returns>
        public bool HasPath(string from, string to)
        {
            string key = GetPathKey(from, to);
            return _pathPoints.ContainsKey(key) && _pathPoints[key].Count >= 2;
        }

        /// <summary>
        /// Get all defined paths for validation
        /// </summary>
        public IEnumerable<(string From, string To)> GetAllPaths()
        {
            return _pathPoints.Keys.Select(k => 
            {
                var parts = k.Split("->");
                return (parts[0], parts[1]);
            });
        }

        /// <summary>
        /// Get path key for routing between nodes
        /// </summary>
        private string GetPathKey(string from, string to)
        {
            return $"{from}->{to}";
        }

        /// <summary>
        /// Animate a job along a defined path
        /// </summary>
        /// <param name="job">Job to animate</param>
        /// <param name="from">Source node ID ("input" or queue ID)</param>
        /// <param name="to">Destination node ID ("exit" or queue ID)</param>
        /// <param name="duration">Total animation duration in seconds</param>
        /// <param name="onComplete">Callback when animation completes</param>
        public void AnimateAlongPath(Job job, string from, string to, double duration, Action? onComplete = null)
        {
            string key = GetPathKey(from, to);

            // Try to find defined path
            if (!_pathPoints.TryGetValue(key, out var points) || points.Count < 2)
            {
                // Fallback: direct line animation
                if (_nodePositions.TryGetValue(to, out var destPoint))
                {
                    AnimateDirectTo(job, destPoint, duration, onComplete);
                }
                else
                {
                    onComplete?.Invoke();
                }
                return;
            }

            // Animate through waypoints
            AnimateThroughPoints(job, points, 0, duration / (points.Count - 1), onComplete);
        }

        /// <summary>
        /// Recursively animate through a list of points
        /// </summary>
        private void AnimateThroughPoints(Job job, List<Point> points, int currentIndex, 
            double segmentDuration, Action? onComplete)
        {
            if (currentIndex >= points.Count - 1)
            {
                onComplete?.Invoke();
                return;
            }

            var target = points[currentIndex + 1];
            AnimateDirectTo(job, target, segmentDuration, () =>
            {
                AnimateThroughPoints(job, points, currentIndex + 1, segmentDuration, onComplete);
            });
        }

        /// <summary>
        /// Animate directly to a point
        /// </summary>
        public void AnimateDirectTo(Job job, Point target, double duration, Action? onComplete = null)
        {
            duration = Math.Max(0.03, duration);

            var animX = new DoubleAnimation
            {
                To = target.X - job.Container.Width / 2,
                Duration = TimeSpan.FromSeconds(duration),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            var animY = new DoubleAnimation
            {
                To = target.Y - job.Container.Height / 2,
                Duration = TimeSpan.FromSeconds(duration),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            if (onComplete != null)
            {
                animX.Completed += (s, e) => onComplete();
            }

            job.Container.BeginAnimation(Canvas.LeftProperty, animX);
            job.Container.BeginAnimation(Canvas.TopProperty, animY);
        }

        /// <summary>
        /// Get center position of a node
        /// </summary>
        public Point? GetNodeCenter(string nodeId)
        {
            return _nodePositions.TryGetValue(nodeId, out var pt) ? pt : null;
        }

        /// <summary>
        /// Calculate total path length for timing calculations
        /// </summary>
        public double GetPathLength(string from, string to)
        {
            string key = GetPathKey(from, to);
            if (!_pathPoints.TryGetValue(key, out var points) || points.Count < 2)
            {
                // Return direct distance
                if (_nodePositions.TryGetValue(from, out var p1) && 
                    _nodePositions.TryGetValue(to, out var p2))
                {
                    return Distance(p1, p2);
                }
                return 100; // Default
            }

            double total = 0;
            for (int i = 0; i < points.Count - 1; i++)
            {
                total += Distance(points[i], points[i + 1]);
            }
            return total;
        }

        private double Distance(Point a, Point b)
        {
            return Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
        }
    }
}
