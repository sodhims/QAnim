using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using QueueAnimation.Configuration;

namespace QueueAnimation.UI
{
    public partial class QueueSettingsWindow : Window
    {
        private readonly SimulationConfig _config;
        public ObservableCollection<QueueViewModel> Queues { get; } = new();

        public QueueSettingsWindow(SimulationConfig config)
        {
            InitializeComponent();
            _config = config;
            
            LoadQueues();
            QueuesGrid.ItemsSource = Queues;
        }

        private void LoadQueues()
        {
            Queues.Clear();
            foreach (var queue in _config.Queues)
            {
                Queues.Add(new QueueViewModel
                {
                    Id = queue.Id,
                    Name = queue.Name,
                    NumberOfServers = queue.NumberOfServers,
                    Discipline = queue.Discipline
                });
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            // Update config from view models
            foreach (var queueVm in Queues)
            {
                var queue = _config.Queues.FirstOrDefault(q => q.Id == queueVm.Id);
                if (queue != null)
                {
                    queue.Name = queueVm.Name;
                    queue.NumberOfServers = queueVm.NumberOfServers;
                    queue.Discipline = queueVm.Discipline;
                }
            }

            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class QueueViewModel : INotifyPropertyChanged
    {
        private int _id;
        private string _name = "";
        private int _numberOfServers = 1;
        private string _discipline = "FCFS";

        public int Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(); }
        }

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public int NumberOfServers
        {
            get => _numberOfServers;
            set { _numberOfServers = value; OnPropertyChanged(); }
        }

        public string Discipline
        {
            get => _discipline;
            set 
            { 
                _discipline = value; 
                OnPropertyChanged(); 
                OnPropertyChanged(nameof(DisciplineDescription));
            }
        }

        public string DisciplineDescription => Discipline switch
        {
            "FCFS" => "First in, first out - fair queuing",
            "LCFS" => "Last in, first out - stack-like",
            "SIRO" => "Random selection from queue",
            "Priority" => "High priority jobs first",
            "SPT" => "Shortest jobs first - minimizes avg wait",
            "EDD" => "Jobs with earliest due dates first",
            "CriticalRatio" => "Most urgent jobs first (CR < 1 = late)",
            _ => ""
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
