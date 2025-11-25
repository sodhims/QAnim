using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using QueueAnimation.Core;

namespace QueueAnimation.Animation
{
    public class ServiceQueue : JobBuffer
    {
        private readonly DispatcherTimer _serviceTimer;
        private readonly Random _random;
        private DateTime _serviceStartTime;
        
        public int QueueId { get; }
        public int MinServiceTime { get; set; } = 1500;
        public int MaxServiceTime { get; set; } = 3500;
        public bool IsProcessing => _serviceTimer.IsEnabled;
        
        /// <summary>
        /// Function to generate service time based on job category
        /// Parameters: (jobCategory, random) -> service time in ms
        /// </summary>
        public Func<string, Random, int>? ServiceTimeGenerator { get; set; }
        
        public QueueStatistics Statistics { get; }
        
        public event Action<ServiceQueue, Job>? JobCompleted;
        public event Action? StatusChanged;

        public ServiceQueue(Canvas canvas, int queueId, string name, double x, double y,
            double width, double height, double spacing, Random random, int maxCapacity,
            int minServiceTime, int maxServiceTime)
            : base(canvas, name, x, y, width, height, spacing,
                  Color.FromRgb(255, 165, 0), Color.FromRgb(255, 250, 240))
        {
            QueueId = queueId;
            MaxCapacity = maxCapacity;
            MinServiceTime = minServiceTime;
            MaxServiceTime = maxServiceTime;
            _random = random;
            _serviceTimer = new DispatcherTimer();
            _serviceTimer.Tick += ServiceTimer_Tick;
            
            Statistics = new QueueStatistics
            {
                QueueId = queueId,
                QueueName = name,
                Capacity = maxCapacity
            };
        }

        public bool CanAccept => !IsFull;

        public void AcceptJob(Job job, Action? onArrival = null)
        {
            if (IsFull) return;
            
            int targetIndex = _jobs.Count;
            _jobs.Add(job);
            job.QueueArrivalTime = DateTime.Now; // Track when job arrived in queue
            Statistics.CurrentLength = _jobs.Count;

            AnimateJobTo(job, targetIndex, () =>
            {
                onArrival?.Invoke();
                StatusChanged?.Invoke();
                
                // Start service if timer is not running and we have jobs
                if (_jobs.Count > 0 && !_serviceTimer.IsEnabled)
                {
                    StartService();
                }
            });
        }

        /// <summary>
        /// Accept a job that has already been animated to this queue's position
        /// (used with LayoutManager path animation)
        /// </summary>
        public void AcceptJobAtPosition(Job job, Action? onComplete = null)
        {
            if (IsFull) return;
            
            int targetIndex = _jobs.Count;
            _jobs.Add(job);
            job.QueueArrivalTime = DateTime.Now; // Track when job arrived in queue
            Statistics.CurrentLength = _jobs.Count;
            
            // Position job at correct slot without animation
            var pos = GetPositionForIndex(targetIndex);
            Canvas.SetLeft(job.Container, pos.x);
            Canvas.SetTop(job.Container, pos.y);
            
            onComplete?.Invoke();
            StatusChanged?.Invoke();
            
            // Start service if timer is not running and we have jobs
            if (_jobs.Count > 0 && !_serviceTimer.IsEnabled)
            {
                StartService();
            }
        }

        private void StartService()
        {
            if (_jobs.Count > 0)
            {
                var currentJob = _jobs[0];
                currentJob.ServiceStartTime = DateTime.Now; // Track service start
                
                // Calculate wait time
                var waitTime = (currentJob.ServiceStartTime - currentJob.QueueArrivalTime).TotalMilliseconds;
                Statistics.TotalWaitTime += waitTime;
                
                int baseTime;
                
                // Use custom service time generator if available
                if (ServiceTimeGenerator != null)
                {
                    baseTime = ServiceTimeGenerator(currentJob.Category, _random);
                }
                else
                {
                    // Default: uniform distribution between min and max
                    baseTime = _random.Next(MinServiceTime, MaxServiceTime);
                }
                
                int serviceTime = (int)(baseTime * SpeedMultiplier);
                _serviceTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(30, serviceTime));
                _serviceStartTime = DateTime.Now;
                _serviceTimer.Start();
                
                Logger.Debug($"Queue {QueueId}: Starting service for Job {currentJob.Id} ({currentJob.Category}), wait={waitTime:F0}ms, service={baseTime}ms");
            }
        }

        private void ServiceTimer_Tick(object? sender, EventArgs e)
        {
            _serviceTimer.Stop();

            if (_jobs.Count > 0)
            {
                var job = _jobs[0];
                _jobs.RemoveAt(0);
                job.TimesServiced++;
                job.LastQueueId = QueueId;
                
                var now = DateTime.Now;
                double serviceTime = (now - _serviceStartTime).TotalMilliseconds;
                double totalTimeInSystem = (now - job.QueueArrivalTime).TotalMilliseconds; // Wait + Service
                
                Statistics.TotalServiceTime += serviceTime;
                Statistics.TotalTimeInSystem += totalTimeInSystem;
                Statistics.JobsProcessed++;
                Statistics.CurrentLength = _jobs.Count;
                
                ApplyPopEffect(job);
                
                Logger.Debug($"Queue {QueueId}: Job {job.Id} ({job.Category}) completed service #{job.TimesServiced}, total time={totalTimeInSystem:F0}ms");
                
                JobCompleted?.Invoke(this, job);
                Reposition();
                StatusChanged?.Invoke();

                if (_jobs.Count > 0)
                {
                    StartService();
                }
            }
        }

        private void ApplyPopEffect(Job job)
        {
            var scaleTransform = new ScaleTransform(1, 1);
            job.Container.RenderTransform = scaleTransform;
            job.Container.RenderTransformOrigin = new Point(0.5, 0.5);

            double duration = 0.08 * SpeedMultiplier;
            var scaleAnim = new DoubleAnimation
            {
                From = 1.0,
                To = 1.3,
                Duration = TimeSpan.FromSeconds(Math.Max(0.02, duration)),
                AutoReverse = true
            };

            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
            scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
        }

        public void Stop()
        {
            _serviceTimer.Stop();
            _isPaused = false;
        }

        private bool _isPaused;
        private TimeSpan _remainingServiceTime;

        public void Pause()
        {
            if (_serviceTimer.IsEnabled)
            {
                _remainingServiceTime = _serviceTimer.Interval - (DateTime.Now - _serviceStartTime);
                if (_remainingServiceTime < TimeSpan.Zero)
                    _remainingServiceTime = TimeSpan.FromMilliseconds(30);
                _serviceTimer.Stop();
                _isPaused = true;
            }
        }

        public void Resume()
        {
            if (_isPaused && _jobs.Count > 0)
            {
                _serviceTimer.Interval = _remainingServiceTime;
                _serviceStartTime = DateTime.Now;
                _serviceTimer.Start();
                _isPaused = false;
            }
        }

        public void ResetStatistics()
        {
            Statistics.Reset();
        }
    }
}
