using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using QueueAnimation.Core;

namespace QueueAnimation.Animation
{
    /// <summary>
    /// Represents a single server within a queue that can process one job at a time
    /// </summary>
    public class Server
    {
        private readonly Canvas _canvas;
        private readonly DispatcherTimer _serviceTimer;
        private readonly Random _random;
        private DateTime _serviceStartTime;
        
        public int ServerId { get; }
        public Job? CurrentJob { get; private set; }
        public bool IsBusy => CurrentJob != null;
        public double SpeedMultiplier { get; set; } = 1.0;
        
        // Visual elements
        private Rectangle? _serverSlot;
        private double _slotX;
        private double _slotY;
        private double _slotWidth;
        private double _slotHeight;
        
        // Service time generator
        public Func<string, Random, int>? ServiceTimeGenerator { get; set; }
        public int MinServiceTime { get; set; } = 1500;
        public int MaxServiceTime { get; set; } = 3500;
        
        public event EventHandler<Job>? JobCompleted;
        public event Action? StatusChanged;
        
        public Server(Canvas canvas, int serverId, Random random)
        {
            _canvas = canvas;
            ServerId = serverId;
            _random = random;
            
            _serviceTimer = new DispatcherTimer();
            _serviceTimer.Tick += ServiceTimer_Tick;
        }
        
        public void DrawSlot(double x, double y, double width, double height)
        {
            _slotX = x;
            _slotY = y;
            _slotWidth = width;
            _slotHeight = height;
            
            // Draw server slot background
            _serverSlot = new Rectangle
            {
                Width = width,
                Height = height,
                Fill = new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                Stroke = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                StrokeThickness = 1.5,
                RadiusX = 3,
                RadiusY = 3
            };
            
            Canvas.SetLeft(_serverSlot, x);
            Canvas.SetTop(_serverSlot, y);
            _canvas.Children.Add(_serverSlot);
        }
        
        public bool TryStartService(Job job)
        {
            if (IsBusy) return false;
            
            CurrentJob = job;
            job.ServiceStartTime = DateTime.Now;
            
            // Move job to server slot
            double centerX = _slotX + (_slotWidth / 2) - (job.Container.Width / 2);
            double centerY = _slotY + (_slotHeight / 2) - (job.Container.Height / 2);
            
            Canvas.SetLeft(job.Container, centerX);
            Canvas.SetTop(job.Container, centerY);
            
            // Calculate service time
            int baseTime;
            if (ServiceTimeGenerator != null)
            {
                baseTime = ServiceTimeGenerator(job.Category, _random);
            }
            else
            {
                baseTime = _random.Next(MinServiceTime, MaxServiceTime);
            }
            
            int serviceTime = (int)(baseTime * SpeedMultiplier);
            _serviceTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(30, serviceTime));
            _serviceStartTime = DateTime.Now;
            _serviceTimer.Start();
            
            StatusChanged?.Invoke();
            Logger.Debug($"Server {ServerId}: Started serving Job {job.Id}, service time={baseTime}ms");
            
            return true;
        }
        
        private void ServiceTimer_Tick(object? sender, EventArgs e)
        {
            _serviceTimer.Stop();
            
            if (CurrentJob != null)
            {
                var job = CurrentJob;
                var now = DateTime.Now;
                double serviceTime = (now - _serviceStartTime).TotalMilliseconds;
                
                job.TimesServiced++;
                
                Logger.Debug($"Server {ServerId}: Completed Job {job.Id}, service time={serviceTime:F0}ms");
                
                CurrentJob = null;
                JobCompleted?.Invoke(this, job);
                StatusChanged?.Invoke();
            }
        }
        
        public void Pause()
        {
            _serviceTimer.Stop();
        }
        
        public void Resume()
        {
            if (IsBusy && !_serviceTimer.IsEnabled)
            {
                _serviceTimer.Start();
            }
        }
        
        public void Clear()
        {
            _serviceTimer.Stop();
            CurrentJob = null;
        }
        
        public void Remove()
        {
            if (_serverSlot != null)
            {
                _canvas.Children.Remove(_serverSlot);
            }
        }
    }
}
