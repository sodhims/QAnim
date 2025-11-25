using System;
using System.IO;

namespace QueueAnimation.Core
{
    public static class Logger
    {
        private static string _simLogPath = "";
        private static string _uiLogPath = "";
        private static readonly object _lock = new();
        private static StreamWriter? _simWriter;
        private static StreamWriter? _uiWriter;

        public static void Initialize(string logFolder = "Logs")
        {
            try
            {
                if (!Directory.Exists(logFolder))
                    Directory.CreateDirectory(logFolder);

                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                _simLogPath = Path.Combine(logFolder, $"Simulation_{timestamp}.log");
                _uiLogPath = Path.Combine(logFolder, $"UI_{timestamp}.log");
                
                _simWriter = new StreamWriter(_simLogPath, append: true) { AutoFlush = true };
                _uiWriter = new StreamWriter(_uiLogPath, append: true) { AutoFlush = true };
                
                LogSim("INFO", "Simulation logger initialized");
                LogUI("INFO", "UI logger initialized");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to initialize logger: {ex.Message}");
            }
        }

        private static void LogSim(string level, string message)
        {
            try
            {
                lock (_lock)
                {
                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                    string logLine = $"[{timestamp}] [{level}] {message}";
                    _simWriter?.WriteLine(logLine);
                }
            }
            catch { }
        }

        private static void LogUI(string level, string message)
        {
            try
            {
                lock (_lock)
                {
                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                    string logLine = $"[{timestamp}] [{level}] {message}";
                    _uiWriter?.WriteLine(logLine);
                }
            }
            catch { }
        }

        // Simulation logging
        public static void Info(string message) => LogSim("INFO", message);
        public static void Debug(string message) => LogSim("DEBUG", message);
        public static void Warn(string message) => LogSim("WARN", message);
        public static void Error(string message) => LogSim("ERROR", message);

        // UI/Command logging
        public static void UIInfo(string message) => LogUI("INFO", message);
        public static void UIDebug(string message) => LogUI("DEBUG", message);
        public static void UIWarn(string message) => LogUI("WARN", message);
        public static void UIError(string message) => LogUI("ERROR", message);
        public static void UIError(string message, Exception ex) => LogUI("ERROR", $"{message}: {ex.Message}\n{ex.StackTrace}");

        public static void Close()
        {
            try
            {
                lock (_lock)
                {
                    _simWriter?.Flush();
                    _simWriter?.Close();
                    _simWriter?.Dispose();
                    _simWriter = null;

                    _uiWriter?.Flush();
                    _uiWriter?.Close();
                    _uiWriter?.Dispose();
                    _uiWriter = null;
                }
            }
            catch { }
        }
    }
}
