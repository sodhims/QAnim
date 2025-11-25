using System.Collections.Generic;

namespace QueueAnimation.Configuration
{
    public class SimulationConfig
    {
        public SystemConfig System { get; set; } = new();
        public List<QueueConfig> Queues { get; set; } = new();
        public List<JobCategoryConfig> JobCategories { get; set; } = new();
        public DashboardConfig Dashboard { get; set; } = new();
        public TransporterSystemConfig Transporters { get; set; } = new();
    }

    public class SystemConfig
    {
        public int InputBufferSize { get; set; } = 100;
        public int MinJobGenerationDelay { get; set; } = 200;
        public int MaxJobGenerationDelay { get; set; } = 600;
        public int MinEntryDelay { get; set; } = 300;
        public int MaxEntryDelay { get; set; } = 800;
    }

    public class QueueConfig
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Capacity { get; set; } = 10;
        
        /// <summary>
        /// Number of parallel servers for this queue (default: 1)
        /// Multiple servers can process jobs concurrently
        /// </summary>
        public int NumberOfServers { get; set; } = 1;
        
        /// <summary>
        /// Queue discipline: FCFS, LCFS, SIRO, Priority, CriticalRatio, SPT, EDD
        /// </summary>
        public string Discipline { get; set; } = "FCFS";
        
        // Default service time (used if no part-specific config)
        public int MinServiceTime { get; set; } = 1500;
        public int MaxServiceTime { get; set; } = 3500;
    }

    /// <summary>
    /// Distribution configuration for service/setup times
    /// Supports all continuous distributions
    /// </summary>
    public class DistributionConfig
    {
        /// <summary>
        /// Distribution type: Constant, Uniform, Normal, Exponential, Erlang, Gamma, Weibull, LogNormal, Triangular, Beta
        /// </summary>
        public string Type { get; set; } = "Uniform";
        
        /// <summary>
        /// Primary parameter (meaning depends on distribution type)
        /// </summary>
        public double Param1 { get; set; } = 2000;
        
        /// <summary>
        /// Secondary parameter (meaning depends on distribution type)
        /// </summary>
        public double Param2 { get; set; } = 4000;
        
        /// <summary>
        /// Tertiary parameter (used by Triangular for mode)
        /// </summary>
        public double Param3 { get; set; } = 0;
    }

    /// <summary>
    /// Per-part, per-queue service time configuration
    /// Maps to relational: PartQueueServiceTime(PartType, QueueId, DistributionType, Param1, Param2)
    /// </summary>
    public class QueueServiceConfig
    {
        public int QueueId { get; set; }
        public DistributionConfig ServiceTime { get; set; } = new();
    }

    public class JobCategoryConfig
    {
        public string Name { get; set; } = "";
        public string Color { get; set; } = "#FF0000";
        public double SpawnProbability { get; set; } = 1.0;
        
        /// <summary>
        /// Priority level (higher = more important). Used for Priority discipline.
        /// Default: 1
        /// </summary>
        public int Priority { get; set; } = 1;
        
        /// <summary>
        /// Due date offset (ms from creation). Used for EDD (Earliest Due Date) discipline.
        /// Default: 0 (no due date)
        /// </summary>
        public double DueDate { get; set; } = 0;
        
        /// <summary>
        /// Expected total processing time (ms). Used for Critical Ratio discipline.
        /// Critical Ratio = (Due Date - Current Time) / Remaining Processing Time
        /// Default: 0 (calculated from service times if not set)
        /// </summary>
        public double ExpectedProcessingTime { get; set; } = 0;
        
        public Dictionary<int, double> InitialQueueProbabilities { get; set; } = new();
        public Dictionary<string, Dictionary<int, double>> RoutingProbabilities { get; set; } = new();
        
        /// <summary>
        /// Per-queue service time distributions for this part type
        /// Key: Queue ID, Value: Distribution config
        /// If not specified, uses queue's default service time
        /// </summary>
        public Dictionary<int, DistributionConfig> QueueServiceTimes { get; set; } = new();
        
        /// <summary>
        /// Per-queue setup time distributions for this part type
        /// Setup time is added before service when switching to this part type
        /// Key: Queue ID, Value: Distribution config
        /// </summary>
        public Dictionary<int, DistributionConfig> QueueSetupTimes { get; set; } = new();
        
        /// <summary>
        /// Whether this part type requires a transporter for movement between nodes.
        /// If false, jobs move directly (instant animation).
        /// If true, jobs wait for transporter pickup.
        /// </summary>
        public bool RequiresTransporter { get; set; } = false;
        
        /// <summary>
        /// Optional: Specific transporter IDs that can carry this part type.
        /// Empty list = any transporter can carry it.
        /// </summary>
        public List<int> AllowedTransporterIds { get; set; } = new();
    }

    /// <summary>
    /// Dashboard configuration for queue monitoring
    /// </summary>
    public class DashboardConfig
    {
        public bool Enabled { get; set; } = false;
        public string ServerUrl { get; set; } = "http://localhost:5000";
        public int RefreshIntervalMs { get; set; } = 1000;
        public bool ShowWaitTime { get; set; } = true;
        public bool ShowUtilization { get; set; } = true;
        public bool ShowThroughput { get; set; } = true;
        public bool ShowQueueLength { get; set; } = true;
    }

    public class ViewConfig
    {
        public double AnimationSpeed { get; set; } = 1.0;
        public double CircleRadius { get; set; } = 8;
        public double Spacing { get; set; } = 20;
        public Dictionary<string, string> CategoryColors { get; set; } = new();
        public LayoutConfig? Layout { get; set; }
        
        /// <summary>
        /// Saved path to LayoutEditor.exe for quick launch
        /// </summary>
        public string? LayoutEditorPath { get; set; }
    }

    /// <summary>
    /// Configuration for custom canvas layout of queues
    /// </summary>
    public class LayoutConfig
    {
        /// <summary>
        /// Whether to use custom layout (true) or automatic vertical layout (false)
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// Scale factor for entity/queue sizes (0.5 = half size, 1.0 = normal)
        /// </summary>
        public double Scale { get; set; } = 1.0;

        /// <summary>
        /// Position and size of the input buffer
        /// </summary>
        public NodePosition InputBuffer { get; set; } = new() { X = 50, Y = 20, Width = 300, Height = 50 };

        /// <summary>
        /// Position of the exit point where completed jobs go
        /// </summary>
        public NodePosition? ExitPoint { get; set; }

        /// <summary>
        /// Positions for each queue, keyed by queue ID
        /// </summary>
        public Dictionary<int, NodePosition> QueuePositions { get; set; } = new();

        /// <summary>
        /// Defined paths for entity movement between nodes
        /// </summary>
        public List<PathConfig> Paths { get; set; } = new();

        /// <summary>
        /// Whether to draw path lines on canvas
        /// </summary>
        public bool ShowPaths { get; set; } = true;

        /// <summary>
        /// Color for path lines (hex format)
        /// </summary>
        public string PathColor { get; set; } = "#CCCCCC";

        /// <summary>
        /// Path line thickness
        /// </summary>
        public double PathThickness { get; set; } = 2.0;
    }

    /// <summary>
    /// Position and optional size for a node (queue, buffer, exit point)
    /// </summary>
    public class NodePosition
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double? Width { get; set; }
        public double? Height { get; set; }
        
        /// <summary>
        /// Optional label offset from node position
        /// </summary>
        public double LabelOffsetX { get; set; } = -90;
        public double LabelOffsetY { get; set; } = 0;
    }

    /// <summary>
    /// Defines a path between two nodes with optional waypoints
    /// </summary>
    public class PathConfig
    {
        /// <summary>
        /// Source node: "input" or queue ID as string (e.g., "0", "1")
        /// </summary>
        public string From { get; set; } = "";

        /// <summary>
        /// Destination node: "exit" or queue ID as string
        /// </summary>
        public string To { get; set; } = "";

        /// <summary>
        /// Optional intermediate waypoints for curved/complex paths
        /// </summary>
        public List<Waypoint> Waypoints { get; set; } = new();

        /// <summary>
        /// Override color for this specific path
        /// </summary>
        public string? Color { get; set; }
    }

    /// <summary>
    /// A waypoint along a path
    /// </summary>
    public class Waypoint
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// <summary>
    /// Configuration for the transporter system
    /// </summary>
    public class TransporterSystemConfig
    {
        /// <summary>
        /// Whether the transporter system is enabled
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// List of transporter configurations
        /// </summary>
        public List<TransporterConfig> Transporters { get; set; } = new();

        /// <summary>
        /// Default speed in pixels per second for all transporters
        /// </summary>
        public double DefaultSpeed { get; set; } = 100.0;

        /// <summary>
        /// Time in ms for loading/unloading a job
        /// </summary>
        public int LoadUnloadTimeMs { get; set; } = 500;

        /// <summary>
        /// Whether to show transporter paths on canvas
        /// </summary>
        public bool ShowTransporterPaths { get; set; } = true;

        /// <summary>
        /// Color for transporter path lines
        /// </summary>
        public string TransporterPathColor { get; set; } = "#FFD700";
    }

    /// <summary>
    /// Configuration for an individual transporter/AGV
    /// </summary>
    public class TransporterConfig
    {
        /// <summary>
        /// Unique identifier for this transporter
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// Display name for this transporter
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Home X position (where transporter starts and returns to)
        /// </summary>
        public double HomeX { get; set; } = 50;

        /// <summary>
        /// Home Y position
        /// </summary>
        public double HomeY { get; set; } = 50;

        /// <summary>
        /// Movement speed in pixels per second
        /// </summary>
        public double Speed { get; set; } = 100.0;

        /// <summary>
        /// Maximum number of jobs this transporter can carry at once
        /// </summary>
        public int Capacity { get; set; } = 1;

        /// <summary>
        /// Movement mode: OnDemand, Homing, or Roving
        /// </summary>
        public string Mode { get; set; } = "OnDemand";

        /// <summary>
        /// Visual color for this transporter (hex format)
        /// </summary>
        public string Color { get; set; } = "#808080";

        /// <summary>
        /// Width of transporter visual in pixels
        /// </summary>
        public double Width { get; set; } = 32;

        /// <summary>
        /// Height of transporter visual in pixels
        /// </summary>
        public double Height { get; set; } = 32;

        /// <summary>
        /// Waypoints for Roving mode - transporter follows this loop continuously
        /// </summary>
        public List<TransporterWaypoint> RovingPath { get; set; } = new();

        /// <summary>
        /// Nodes this transporter can service (empty = all nodes)
        /// Format: "input", "exit", or queue ID as string
        /// </summary>
        public List<string> ServiceableNodes { get; set; } = new();

        /// <summary>
        /// Whether this transporter is currently enabled
        /// </summary>
        public bool Enabled { get; set; } = true;
    }

    /// <summary>
    /// A waypoint in a transporter's roving path
    /// </summary>
    public class TransporterWaypoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        
        /// <summary>
        /// Optional dwell time at this waypoint in ms
        /// </summary>
        public int DwellTimeMs { get; set; } = 0;

        /// <summary>
        /// Optional node ID to check for pickups/dropoffs at this waypoint
        /// </summary>
        public string? NodeId { get; set; }
    }
}
