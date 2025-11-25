using System;
using System.IO;
using System.Text.Json;
using QueueAnimation.Core;

namespace QueueAnimation.Configuration
{
    public static class ConfigManager
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        public static string InputsFolder { get; set; } = "Inputs";

        public static SimulationConfig LoadSimulationConfig(string filename = "simulation_config.json")
        {
            try
            {
                string path = Path.Combine(InputsFolder, filename);
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var config = JsonSerializer.Deserialize<SimulationConfig>(json, _jsonOptions);
                    Logger.Info($"Loaded simulation config from {path}");
                    return config ?? new SimulationConfig();
                }
                else
                {
                    Logger.Warn($"Simulation config not found at {path}, using defaults");
                    return CreateDefaultSimulationConfig();
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to load simulation config: {ex.Message}");
                return CreateDefaultSimulationConfig();
            }
        }

        public static ViewConfig LoadViewConfig(string filename = "view_config.json")
        {
            try
            {
                string path = Path.Combine(InputsFolder, filename);
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var config = JsonSerializer.Deserialize<ViewConfig>(json, _jsonOptions);
                    Logger.Info($"Loaded view config from {path}");
                    return config ?? new ViewConfig();
                }
                else
                {
                    Logger.Warn($"View config not found at {path}, using defaults");
                    return new ViewConfig();
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to load view config: {ex.Message}");
                return new ViewConfig();
            }
        }

        public static void SaveViewConfig(ViewConfig config, string filename = "view_config.json")
        {
            try
            {
                if (!Directory.Exists(InputsFolder))
                    Directory.CreateDirectory(InputsFolder);

                string path = Path.Combine(InputsFolder, filename);
                string json = JsonSerializer.Serialize(config, _jsonOptions);
                File.WriteAllText(path, json);
                Logger.Info($"Saved view config to {path}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to save view config: {ex.Message}");
            }
        }

        public static void SaveSimulationConfig(SimulationConfig config, string filename = "simulation_config.json")
        {
            try
            {
                if (!Directory.Exists(InputsFolder))
                    Directory.CreateDirectory(InputsFolder);

                string path = Path.Combine(InputsFolder, filename);
                string json = JsonSerializer.Serialize(config, _jsonOptions);
                File.WriteAllText(path, json);
                Logger.Info($"Saved simulation config to {path}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to save simulation config: {ex.Message}");
            }
        }

        /// <summary>
        /// Load layout configuration from a standalone layout JSON file
        /// </summary>
        public static LayoutConfig? LoadLayoutConfig(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    string json = File.ReadAllText(filePath);
                    var config = JsonSerializer.Deserialize<LayoutConfig>(json, _jsonOptions);
                    Logger.Info($"Loaded layout config from {filePath}");
                    return config;
                }
                else
                {
                    Logger.Warn($"Layout config not found at {filePath}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to load layout config: {ex.Message}");
                return null;
            }
        }

        private static SimulationConfig CreateDefaultSimulationConfig()
        {
            return new SimulationConfig
            {
                System = new SystemConfig(),
                Queues = new()
                {
                    new QueueConfig { Id = 0, Name = "Queue 1", Capacity = 10, MinServiceTime = 1500, MaxServiceTime = 3500 },
                    new QueueConfig { Id = 1, Name = "Queue 2", Capacity = 10, MinServiceTime = 2000, MaxServiceTime = 4000 },
                    new QueueConfig { Id = 2, Name = "Queue 3", Capacity = 10, MinServiceTime = 1000, MaxServiceTime = 3000 }
                },
                JobCategories = new()
                {
                    new JobCategoryConfig
                    {
                        Name = "TypeA",
                        Color = "#FF4444",
                        SpawnProbability = 0.5,
                        InitialQueueProbabilities = new() { { 0, 0.5 }, { 1, 0.3 }, { 2, 0.2 } },
                        RoutingProbabilities = new()
                        {
                            { "0", new() { { 1, 0.2 }, { -1, 0.8 } } },
                            { "1", new() { { 2, 0.15 }, { -1, 0.85 } } },
                            { "2", new() { { -1, 1.0 } } }
                        }
                    },
                    new JobCategoryConfig
                    {
                        Name = "TypeB",
                        Color = "#44FF44",
                        SpawnProbability = 0.5,
                        InitialQueueProbabilities = new() { { 0, 0.33 }, { 1, 0.33 }, { 2, 0.34 } },
                        RoutingProbabilities = new()
                        {
                            { "0", new() { { -1, 1.0 } } },
                            { "1", new() { { -1, 1.0 } } },
                            { "2", new() { { -1, 1.0 } } }
                        }
                    }
                }
            };
        }
    }
}
