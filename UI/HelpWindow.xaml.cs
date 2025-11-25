using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace QueueAnimation.UI
{
    public partial class HelpWindow : Window
    {
        public HelpWindow()
        {
            InitializeComponent();
            ShowSection("Overview");
        }

        private void NavButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string section)
            {
                ShowSection(section);
            }
        }

        private void ShowSection(string section)
        {
            ContentPanel.Children.Clear();
            
            switch (section)
            {
                case "Overview":
                    ShowOverview();
                    break;
                case "GettingStarted":
                    ShowGettingStarted();
                    break;
                case "PartsEditor":
                    ShowPartsEditor();
                    break;
                case "Distributions":
                    ShowDistributions();
                    break;
                case "SetupTimes":
                    ShowSetupTimes();
                    break;
                case "Routing":
                    ShowRouting();
                    break;
                case "Layout":
                    ShowLayout();
                    break;
                case "Config":
                    ShowConfig();
                    break;
                case "Dashboard":
                    ShowDashboard();
                    break;
                case "Shortcuts":
                    ShowShortcuts();
                    break;
            }
        }

        #region Content Sections

        private void ShowOverview()
        {
            AddHeader("Queue Animation System");
            AddParagraph("This application simulates a discrete-event queueing system with visual animation. " +
                "Parts (jobs) flow through a network of queues, each with configurable service times, " +
                "routing probabilities, and setup times.");
            
            AddSubHeader("Key Features");
            AddBulletList(new[]
            {
                "Visual animation of parts moving through queues",
                "10 probability distributions for service/setup times",
                "Per-part-type, per-queue configuration",
                "Configurable routing with transition matrix",
                "Setup times when switching part types",
                "Custom layout editor for queue positioning",
                "Real-time statistics tracking",
                "Speed control from 1x to 100x"
            });
            
            AddSubHeader("Concepts");
            AddParagraph("• Parts (Jobs): Items that flow through the system. Each part has a type (e.g., TypeA, TypeB) " +
                "which determines its processing characteristics.");
            AddParagraph("• Queues: Processing stations where parts wait and are serviced. Each queue has capacity limits " +
                "and service time distributions.");
            AddParagraph("• Service Time: How long it takes to process a part at a queue.");
            AddParagraph("• Setup Time: Additional time required when switching from one part type to another.");
            AddParagraph("• Routing: After processing, parts are routed to other queues or exit based on probabilities.");
        }

        private void ShowGettingStarted()
        {
            AddHeader("Getting Started");
            
            AddSubHeader("1. Run the Simulation");
            AddParagraph("Click the 'Start' button to begin the simulation. Parts will spawn in the input buffer " +
                "and flow through the queue network based on your configuration.");
            
            AddSubHeader("2. Control Speed");
            AddParagraph("Use the speed slider (1x to 100x) to control animation speed. Higher speeds are useful " +
                "for collecting statistics quickly.");
            
            AddSubHeader("3. Configure Parts");
            AddParagraph("Go to Tools → Parts Editor to configure part types, service times, setup times, and routing.");
            
            AddSubHeader("4. Edit Layout");
            AddParagraph("Use Tools → Layout Editor (standalone app) or edit view_config.json to customize queue positions.");
            
            AddSubHeader("5. View Statistics");
            AddParagraph("The statistics panel shows real-time metrics for each queue: processed count, queue length, " +
                "wait times, and utilization.");
        }

        private void ShowPartsEditor()
        {
            AddHeader("Parts Editor");
            AddParagraph("The Parts Editor (Tools → Parts Editor) allows you to configure all aspects of part types.");
            
            AddSubHeader("Part Information");
            AddBulletList(new[]
            {
                "Name: Unique identifier for the part type",
                "Color: Hex color code (e.g., #FF4444) for visual display",
                "Spawn Probability: Relative probability of spawning this type (0.0 - 1.0)"
            });
            
            AddSubHeader("Processing Times");
            AddParagraph("Configure how long each part type takes to process at each queue. Select a distribution " +
                "type and set the parameters. See the Distributions section for details.");
            
            AddSubHeader("Setup Times");
            AddParagraph("Configure the setup time required when a queue switches to processing this part type. " +
                "Set to Constant(0) for no setup time.");
            
            AddSubHeader("Initial Queue Assignment");
            AddParagraph("Probabilities for where new parts of this type first enter the system. Must sum to 1.0.");
            
            AddSubHeader("Transition Matrix");
            AddParagraph("After processing at each queue, the probability of routing to other queues or exiting. " +
                "Each row must sum to 1.0.");
        }

        private void ShowDistributions()
        {
            AddHeader("Probability Distributions");
            AddParagraph("Service and setup times are sampled from probability distributions. " +
                "Choose the appropriate distribution based on your modeling needs.");
            
            AddDistributionInfo("Constant", 
                "Always returns the same value. Use for deterministic/fixed times.",
                "Param1 = Value (ms)",
                "Example: Constant(2000) always returns 2000ms");
            
            AddDistributionInfo("Uniform",
                "Equal probability across a range. Simple and commonly used.",
                "Param1 = Minimum (ms), Param2 = Maximum (ms)",
                "Example: Uniform(1000, 3000) returns values between 1-3 seconds with equal probability");
            
            AddDistributionInfo("Normal (Gaussian)",
                "Bell curve distribution. Most values near the mean, fewer at extremes. " +
                "Good for natural variation around an expected value.",
                "Param1 = Mean (μ, ms), Param2 = Standard Deviation (σ, ms)",
                "Example: Normal(2000, 500) averages 2s with most values between 1-3s");
            
            AddDistributionInfo("Exponential",
                "Memoryless distribution. High probability of short times, long tail for rare long times. " +
                "Classic for inter-arrival times and some service times.",
                "Param1 = Mean (ms)",
                "Example: Exponential(1500) averages 1.5s but can occasionally be much longer");
            
            AddDistributionInfo("Erlang",
                "Sum of k exponential distributions. Models multi-stage processes. " +
                "Less variable than exponential, approaches normal as k increases.",
                "Param1 = Shape (k, integer stages), Param2 = Scale (θ, ms per stage)",
                "Example: Erlang(3, 500) = 3 stages of 500ms each, averaging 1500ms total");
            
            AddDistributionInfo("Gamma",
                "Generalization of Erlang with non-integer shape. Flexible for various patterns.",
                "Param1 = Shape (α), Param2 = Scale (β, ms)",
                "Example: Gamma(2.5, 800) for fractional-stage processes");
            
            AddDistributionInfo("Weibull",
                "Used for reliability and failure modeling. Shape parameter controls failure rate pattern.",
                "Param1 = Shape (k), Param2 = Scale (λ, ms)\n" +
                "k < 1: Decreasing failure rate (infant mortality)\n" +
                "k = 1: Constant failure rate (same as exponential)\n" +
                "k > 1: Increasing failure rate (wear-out)",
                "Example: Weibull(2, 2000) for wear-out type failures");
            
            AddDistributionInfo("LogNormal",
                "Right-skewed distribution where the logarithm is normally distributed. " +
                "Good for processes that can't be negative and have occasional long durations.",
                "Param1 = μ (log-scale mean), Param2 = σ (log-scale std dev)",
                "Example: LogNormal(7.5, 0.5) for positively skewed service times");
            
            AddDistributionInfo("Triangular",
                "Simple distribution defined by min, max, and mode (most likely value). " +
                "Easy to estimate from expert knowledge.",
                "Param1 = Minimum (ms), Param2 = Maximum (ms), Param3 = Mode (ms)",
                "Example: Triangular(1000, 5000, 2000) - min 1s, max 5s, most likely 2s");
            
            AddDistributionInfo("Beta",
                "Bounded distribution, flexible shape. Good for modeling proportions or bounded times.",
                "Param1 = Alpha (α), Param2 = Beta (β)\n" +
                "α = β = 1: Uniform\n" +
                "α = β > 1: Bell-shaped\n" +
                "α < β: Skewed left\n" +
                "α > β: Skewed right",
                "Example: Beta(2, 5) for right-skewed bounded times");
        }

        private void ShowSetupTimes()
        {
            AddHeader("Setup Times");
            AddParagraph("Setup time is the additional time required when a queue switches from processing one " +
                "part type to another. This models real-world changeover, tooling changes, or reconfiguration.");
            
            AddSubHeader("How Setup Times Work");
            AddBulletList(new[]
            {
                "Setup time is added BEFORE service time when the part type changes",
                "No setup time if processing the same part type consecutively",
                "Each part type can have different setup times at each queue",
                "Set Param1 = 0 (with Constant distribution) for no setup time"
            });
            
            AddSubHeader("Example Scenario");
            AddParagraph("A CNC machine takes 500ms to change tools when switching from TypeA to TypeB parts. " +
                "Configure TypeB's setup time at that queue as Normal(500, 50) to model this with some variation.");
            
            AddSubHeader("Modeling Tips");
            AddBulletList(new[]
            {
                "Use Constant for fixed setup times (automated processes)",
                "Use Normal for setup times with natural variation",
                "Use Triangular when you know min/max/typical values",
                "Consider sequence-dependent setups in your routing design"
            });
        }

        private void ShowRouting()
        {
            AddHeader("Transition Matrix (Routing)");
            AddParagraph("The transition matrix defines where parts go after being processed at each queue.");
            
            AddSubHeader("Matrix Structure");
            AddBulletList(new[]
            {
                "Rows: 'From' queue (where the part currently is)",
                "Columns: 'To' queue (where the part might go next)",
                "Exit column: Probability of leaving the system",
                "Diagonal: Always '-' (parts can't stay at the same queue)",
                "Sum column: Shows row total (should equal 1.0)"
            });
            
            AddSubHeader("Example");
            AddParagraph("If a part at Queue 1 has:\n" +
                "• 0.30 probability to Queue 2\n" +
                "• 0.20 probability to Queue 3\n" +
                "• 0.50 probability to Exit\n" +
                "Then 30% go to Q2, 20% to Q3, and 50% leave the system.");
            
            AddSubHeader("Validation");
            AddParagraph("Each row must sum to 1.0. The editor shows a green checkmark (✓) for valid rows " +
                "and a warning (⚠) for invalid rows.");
            
            AddSubHeader("Common Patterns");
            AddBulletList(new[]
            {
                "Serial flow: Each queue routes 100% to the next queue",
                "Parallel paths: Split probability between alternative routes",
                "Rework loops: Some probability routes back to earlier queues",
                "Probabilistic exit: Parts may exit from multiple points"
            });
        }

        private void ShowLayout()
        {
            AddHeader("Layout Editor");
            AddParagraph("The Layout Editor allows you to position queues on a custom canvas with paths between them.");
            
            AddSubHeader("Using the Layout Editor");
            AddBulletList(new[]
            {
                "Launch via Tools → Layout Editor (standalone application)",
                "Or edit view_config.json directly",
                "Use 'Load Layout' button to load layout JSON files"
            });
            
            AddSubHeader("Layout Configuration");
            AddParagraph("The layout defines:\n" +
                "• Queue positions (X, Y coordinates)\n" +
                "• Queue sizes (Width, Height)\n" +
                "• Input buffer position and size\n" +
                "• Exit area position\n" +
                "• Paths between elements with optional waypoints");
            
            AddSubHeader("Paths and Waypoints");
            AddParagraph("Paths define how animations travel between elements. Add waypoints to create " +
                "curved or complex routes. Format: [[x1,y1], [x2,y2], ...]");
        }

        private void ShowConfig()
        {
            AddHeader("Configuration Files");
            AddParagraph("Configuration is stored in JSON files in the Inputs folder.");
            
            AddSubHeader("simulation_config.json");
            AddParagraph("Main simulation parameters:\n" +
                "• System: Buffer size, generation delays\n" +
                "• Queues: ID, name, capacity, default service times\n" +
                "• JobCategories: Part types with all their settings\n" +
                "• Dashboard: Server and metrics settings");
            
            AddSubHeader("view_config.json");
            AddParagraph("Visual and layout settings:\n" +
                "• AnimationSpeed: Default speed multiplier\n" +
                "• CircleRadius: Size of part circles\n" +
                "• Spacing: Queue spacing\n" +
                "• Layout: Custom canvas layout (optional)");
            
            AddSubHeader("Editing");
            AddParagraph("Use Tools → JSON Editor to edit configuration files directly, or use the " +
                "Parts Editor for a guided interface. Changes require clicking 'Reload Config' or restarting.");
        }

        private void ShowDashboard()
        {
            AddHeader("Dashboard Settings");
            AddParagraph("Configure real-time metrics display and future server integration.");
            
            AddSubHeader("Available Metrics");
            AddBulletList(new[]
            {
                "Wait Time: Average time parts spend waiting in queue",
                "Utilization: Percentage of time the queue is busy",
                "Throughput: Parts processed per hour",
                "Queue Length: Current number of parts waiting"
            });
            
            AddSubHeader("Server Integration (Future)");
            AddParagraph("When enabled, the simulation will expose metrics via HTTP for external " +
                "dashboard tools like Grafana or custom web dashboards.");
            
            AddSubHeader("Current Statistics");
            AddParagraph("Real-time statistics are displayed in the main window's statistics panel " +
                "below the animation canvas.");
        }

        private void ShowShortcuts()
        {
            AddHeader("Keyboard Shortcuts");
            
            AddShortcut("F5", "Reload configuration");
            AddShortcut("Space", "Start/Pause simulation");
            AddShortcut("Ctrl+R", "Reset simulation");
            
            AddSubHeader("Menu Shortcuts");
            AddShortcut("Alt+F", "File menu");
            AddShortcut("Alt+T", "Tools menu");
            AddShortcut("Alt+H", "Help menu");
        }

        #endregion

        #region Helper Methods

        private void AddHeader(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 15)
            };
            ContentPanel.Children.Add(tb);
        }

        private void AddSubHeader(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 15, 0, 8),
                Foreground = new SolidColorBrush(Color.FromRgb(0, 100, 150))
            };
            ContentPanel.Children.Add(tb);
        }

        private void AddParagraph(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10),
                LineHeight = 22
            };
            ContentPanel.Children.Add(tb);
        }

        private void AddBulletList(string[] items)
        {
            var panel = new StackPanel { Margin = new Thickness(15, 0, 0, 10) };
            foreach (var item in items)
            {
                var tb = new TextBlock
                {
                    Text = "• " + item,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 2)
                };
                panel.Children.Add(tb);
            }
            ContentPanel.Children.Add(panel);
        }

        private void AddDistributionInfo(string name, string description, string parameters, string example)
        {
            var border = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 10, 0, 5),
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 250))
            };

            var panel = new StackPanel();
            
            panel.Children.Add(new TextBlock
            {
                Text = name,
                FontWeight = FontWeights.Bold,
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(0, 80, 120))
            });
            
            panel.Children.Add(new TextBlock
            {
                Text = description,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 8)
            });
            
            panel.Children.Add(new TextBlock
            {
                Text = "Parameters: " + parameters,
                TextWrapping = TextWrapping.Wrap,
                FontStyle = FontStyles.Italic,
                Foreground = new SolidColorBrush(Color.FromRgb(80, 80, 80))
            });
            
            panel.Children.Add(new TextBlock
            {
                Text = example,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 0),
                Foreground = new SolidColorBrush(Color.FromRgb(0, 120, 0))
            });

            border.Child = panel;
            ContentPanel.Children.Add(border);
        }

        private void AddShortcut(string key, string description)
        {
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var keyBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 4, 8, 4),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            keyBorder.Child = new TextBlock
            {
                Text = key,
                FontFamily = new FontFamily("Consolas"),
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetColumn(keyBorder, 0);
            grid.Children.Add(keyBorder);

            var descTb = new TextBlock
            {
                Text = description,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(descTb, 1);
            grid.Children.Add(descTb);

            ContentPanel.Children.Add(grid);
        }

        #endregion
    }
}
