using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace QueueAnimation.Core
{
    public class QueueStatistics : INotifyPropertyChanged
    {
        private int _queueId;
        private string _queueName = "";
        private int _capacity;
        private int _jobsProcessed;
        private int _jobsRerouted;
        private int _currentLength;
        private int _maxLength;
        private double _totalServiceTime;
        private double _totalWaitTime;
        private double _totalTimeInSystem;

        public int QueueId
        {
            get => _queueId;
            set { _queueId = value; OnPropertyChanged(); }
        }

        public string QueueName
        {
            get => _queueName;
            set { _queueName = value; OnPropertyChanged(); }
        }

        public int Capacity
        {
            get => _capacity;
            set { _capacity = value; OnPropertyChanged(); }
        }

        public int JobsProcessed
        {
            get => _jobsProcessed;
            set { _jobsProcessed = value; OnPropertyChanged(); OnPropertyChanged(nameof(AvgServiceTime)); OnPropertyChanged(nameof(AvgWaitTime)); OnPropertyChanged(nameof(AvgTimeInSystem)); }
        }

        public int JobsRerouted
        {
            get => _jobsRerouted;
            set { _jobsRerouted = value; OnPropertyChanged(); }
        }

        public int CurrentLength
        {
            get => _currentLength;
            set { _currentLength = value; OnPropertyChanged(); if (value > _maxLength) MaxLength = value; }
        }

        public int MaxLength
        {
            get => _maxLength;
            set { _maxLength = value; OnPropertyChanged(); }
        }

        public double TotalServiceTime
        {
            get => _totalServiceTime;
            set { _totalServiceTime = value; OnPropertyChanged(); OnPropertyChanged(nameof(AvgServiceTime)); }
        }

        public double TotalWaitTime
        {
            get => _totalWaitTime;
            set { _totalWaitTime = value; OnPropertyChanged(); OnPropertyChanged(nameof(AvgWaitTime)); }
        }

        public double TotalTimeInSystem
        {
            get => _totalTimeInSystem;
            set { _totalTimeInSystem = value; OnPropertyChanged(); OnPropertyChanged(nameof(AvgTimeInSystem)); }
        }

        public double AvgServiceTime => _jobsProcessed > 0 ? _totalServiceTime / _jobsProcessed : 0;
        public double AvgWaitTime => _jobsProcessed > 0 ? _totalWaitTime / _jobsProcessed : 0;
        public double AvgTimeInSystem => _jobsProcessed > 0 ? _totalTimeInSystem / _jobsProcessed : 0;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public void Reset()
        {
            JobsProcessed = 0;
            JobsRerouted = 0;
            CurrentLength = 0;
            MaxLength = 0;
            TotalServiceTime = 0;
            TotalWaitTime = 0;
            TotalTimeInSystem = 0;
        }
    }

    public class SystemStatistics : INotifyPropertyChanged
    {
        private int _totalJobsCreated;
        private int _totalJobsCompleted;
        private int _totalReroutes;
        private int _jobsInSystem;
        private int _jobsRejectedNoPath;

        public int TotalJobsCreated
        {
            get => _totalJobsCreated;
            set { _totalJobsCreated = value; OnPropertyChanged(); }
        }

        public int TotalJobsCompleted
        {
            get => _totalJobsCompleted;
            set { _totalJobsCompleted = value; OnPropertyChanged(); }
        }

        public int TotalReroutes
        {
            get => _totalReroutes;
            set { _totalReroutes = value; OnPropertyChanged(); }
        }

        public int JobsInSystem
        {
            get => _jobsInSystem;
            set { _jobsInSystem = value; OnPropertyChanged(); }
        }

        public int JobsRejectedNoPath
        {
            get => _jobsRejectedNoPath;
            set { _jobsRejectedNoPath = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public void Reset()
        {
            TotalJobsCreated = 0;
            TotalJobsCompleted = 0;
            TotalReroutes = 0;
            JobsInSystem = 0;
            JobsRejectedNoPath = 0;
        }
    }
}
