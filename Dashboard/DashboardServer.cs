using System;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using QueueAnimation.Configuration;
using QueueAnimation.Core;

namespace QueueAnimation.Dashboard
{
    /// <summary>
    /// Simple HTTP server that provides real-time simulation metrics
    /// Accessible via web browser at http://localhost:5000
    /// </summary>
    public class DashboardServer : IDisposable
    {
        private HttpListener? _listener;
        private CancellationTokenSource? _cts;
        private Task? _serverTask;
        private readonly DashboardConfig _config;
        private readonly Func<string> _getMetricsJson;

        public bool IsRunning { get; private set; }

        public DashboardServer(DashboardConfig config, Func<string> getMetricsJson)
        {
            _config = config;
            _getMetricsJson = getMetricsJson;
        }

        public void Start()
        {
            if (IsRunning || !_config.Enabled) return;

            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"{_config.ServerUrl}/");
                _listener.Start();

                _cts = new CancellationTokenSource();
                _serverTask = Task.Run(() => RunServer(_cts.Token));
                IsRunning = true;

                Logger.Info($"Dashboard server started at {_config.ServerUrl}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to start dashboard server: {ex.Message}");
                IsRunning = false;
            }
        }

        public void Stop()
        {
            if (!IsRunning) return;

            try
            {
                _cts?.Cancel();
                _listener?.Stop();
                _serverTask?.Wait(1000);
                IsRunning = false;

                Logger.Info("Dashboard server stopped");
            }
            catch (Exception ex)
            {
                Logger.Error($"Error stopping dashboard server: {ex.Message}");
            }
        }

        private async Task RunServer(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _listener != null)
            {
                try
                {
                    var context = await _listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequest(context), ct);
                }
                catch (HttpListenerException)
                {
                    // Expected when stopping
                    break;
                }
                catch (Exception ex)
                {
                    Logger.Error($"Dashboard server error: {ex.Message}");
                }
            }
        }

        private void HandleRequest(HttpListenerContext context)
        {
            try
            {
                var request = context.Request;
                var response = context.Response;

                // Enable CORS
                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "GET, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                if (request.HttpMethod == "OPTIONS")
                {
                    response.StatusCode = 200;
                    response.Close();
                    return;
                }

                string responseContent;
                string contentType;

                if (request.Url?.AbsolutePath == "/")
                {
                    // Serve HTML dashboard
                    responseContent = GetDashboardHtml();
                    contentType = "text/html";
                }
                else if (request.Url?.AbsolutePath == "/metrics")
                {
                    // Serve JSON metrics
                    responseContent = _getMetricsJson();
                    contentType = "application/json";
                }
                else
                {
                    response.StatusCode = 404;
                    responseContent = "Not Found";
                    contentType = "text/plain";
                }

                response.ContentType = contentType;
                byte[] buffer = Encoding.UTF8.GetBytes(responseContent);
                response.ContentLength64 = buffer.Length;
                response.OutputStream.Write(buffer, 0, buffer.Length);
                response.Close();
            }
            catch (Exception ex)
            {
                Logger.Error($"Error handling dashboard request: {ex.Message}");
            }
        }

        private string GetDashboardHtml()
        {
            return @"
<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <title>Queue Simulation Dashboard</title>
    <style>
        * { margin: 0; padding: 0; box-sizing: border-box; }
        body { 
            font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            color: #333;
            padding: 20px;
        }
        .container {
            max-width: 1400px;
            margin: 0 auto;
        }
        h1 {
            color: white;
            text-align: center;
            margin-bottom: 30px;
            font-size: 2.5em;
            text-shadow: 2px 2px 4px rgba(0,0,0,0.3);
        }
        .metrics-grid {
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(300px, 1fr));
            gap: 20px;
            margin-bottom: 30px;
        }
        .card {
            background: white;
            border-radius: 10px;
            padding: 20px;
            box-shadow: 0 4px 6px rgba(0,0,0,0.1);
            transition: transform 0.2s;
        }
        .card:hover {
            transform: translateY(-5px);
            box-shadow: 0 6px 12px rgba(0,0,0,0.15);
        }
        .card h2 {
            color: #667eea;
            font-size: 1.2em;
            margin-bottom: 15px;
            border-bottom: 2px solid #667eea;
            padding-bottom: 10px;
        }
        .metric {
            display: flex;
            justify-content: space-between;
            padding: 8px 0;
            border-bottom: 1px solid #f0f0f0;
        }
        .metric:last-child { border-bottom: none; }
        .metric-label {
            color: #666;
            font-weight: 500;
        }
        .metric-value {
            color: #333;
            font-weight: bold;
            font-size: 1.1em;
        }
        .status {
            text-align: center;
            padding: 10px;
            background: #4CAF50;
            color: white;
            border-radius: 5px;
            margin-bottom: 20px;
            font-weight: bold;
        }
        .queue-list {
            margin-top: 10px;
        }
        .queue-item {
            background: #f8f9fa;
            padding: 10px;
            margin: 5px 0;
            border-radius: 5px;
            border-left: 4px solid #667eea;
        }
        .timestamp {
            text-align: center;
            color: white;
            margin-top: 20px;
            font-size: 0.9em;
        }
        .error {
            background: #f44336;
            color: white;
            padding: 20px;
            border-radius: 10px;
            text-align: center;
        }
    </style>
</head>
<body>
    <div class='container'>
        <h1>📊 Queue Simulation Dashboard</h1>
        <div class='status' id='status'>Loading...</div>
        <div id='dashboard'></div>
        <div class='timestamp' id='timestamp'></div>
    </div>

    <script>
        const refreshInterval = " + _config.RefreshIntervalMs + @";
        
        async function fetchMetrics() {
            try {
                const response = await fetch('/metrics');
                const data = await response.json();
                renderDashboard(data);
                document.getElementById('status').textContent = '✓ Live - Refreshing every ' + (refreshInterval/1000) + 's';
                document.getElementById('status').style.background = '#4CAF50';
            } catch (error) {
                document.getElementById('dashboard').innerHTML = 
                    `<div class='error'>Failed to fetch metrics: ${error.message}</div>`;
                document.getElementById('status').textContent = '✗ Connection Error';
                document.getElementById('status').style.background = '#f44336';
            }
        }

        function renderDashboard(data) {
            const html = `
                <div class='metrics-grid'>
                    <div class='card'>
                        <h2>System Metrics</h2>
                        <div class='metric'>
                            <span class='metric-label'>Total Jobs Created</span>
                            <span class='metric-value'>${data.system.totalJobsCreated}</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Jobs Completed</span>
                            <span class='metric-value'>${data.system.totalJobsCompleted}</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Jobs In System</span>
                            <span class='metric-value'>${data.system.jobsInSystem}</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Simulation Time</span>
                            <span class='metric-value'>${(data.system.simulationTime / 1000).toFixed(1)}s</span>
                        </div>
                    </div>

                    <div class='card'>
                        <h2>Queue Summary</h2>
                        <div class='queue-list'>
                            ${data.queues.map(q => `
                                <div class='queue-item'>
                                    <strong>${q.name}</strong>
                                    <div style='display: flex; justify-content: space-between; margin-top: 5px;'>
                                        <span>Length: ${q.currentLength}/${q.capacity}</span>
                                        <span>Processed: ${q.jobsProcessed}</span>
                                    </div>
                                    <div style='margin-top: 5px; color: #666; font-size: 0.85em;'>
                                        <div>⏱️ Wait: ${q.avgWaitTime.toFixed(0)}ms | Service: ${q.avgServiceTime.toFixed(0)}ms</div>
                                        <div style='margin-top: 2px;'>📊 Total Time: ${q.avgTimeInSystem.toFixed(0)}ms | Max Length: ${q.maxLength}</div>
                                    </div>
                                </div>
                            `).join('')}
                        </div>
                    </div>

                    <div class='card'>
                        <h2>Performance</h2>
                        <div class='metric'>
                            <span class='metric-label'>Throughput</span>
                            <span class='metric-value'>${data.performance.throughput.toFixed(2)} jobs/sec</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Utilization</span>
                            <span class='metric-value'>${data.performance.utilization.toFixed(1)}%</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Avg Queue Wait</span>
                            <span class='metric-value'>${data.performance.avgWaitTime.toFixed(0)}ms</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Avg Total Time</span>
                            <span class='metric-value'>${data.performance.avgTimeInSystem.toFixed(0)}ms</span>
                        </div>
                        <div class='metric'>
                            <span class='metric-label'>Active Queues</span>
                            <span class='metric-value'>${data.queues.filter(q => q.currentLength > 0).length}/${data.queues.length}</span>
                        </div>
                    </div>
                </div>
            `;
            document.getElementById('dashboard').innerHTML = html;
            document.getElementById('timestamp').textContent = 
                'Last updated: ' + new Date().toLocaleTimeString();
        }

        // Initial fetch and periodic refresh
        fetchMetrics();
        setInterval(fetchMetrics, refreshInterval);
    </script>
</body>
</html>";
        }

        public void Dispose()
        {
            Stop();
            _listener?.Close();
            _cts?.Dispose();
        }
    }
}
