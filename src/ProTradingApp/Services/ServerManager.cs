using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ProTradingApp.Services
{
    /// <summary>
    /// Health checking for the embedded ApexFX AI server.
    /// The server answers /api/health with JSON such as:
    /// {"ok":true,"app":"ApexFX AI","tradingMode":"DEMO",...}
    /// Property names are lower case and there is no "port" field, so the
    /// payload is parsed with a case-insensitive reader instead of a POCO.
    /// </summary>
    public static class HealthProbe
    {
        public const int FirstPort = 8000;
        public const int LastPort = 8020;

        public static bool IsHealthyJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;

                bool ok = false;
                string app = null;

                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (string.Equals(prop.Name, "ok", StringComparison.OrdinalIgnoreCase))
                    {
                        if (prop.Value.ValueKind == JsonValueKind.True) ok = true;
                        else if (prop.Value.ValueKind == JsonValueKind.String &&
                                 bool.TryParse(prop.Value.GetString(), out var parsed) && parsed) ok = true;
                    }
                    else if (string.Equals(prop.Name, "app", StringComparison.OrdinalIgnoreCase) &&
                             prop.Value.ValueKind == JsonValueKind.String)
                    {
                        app = prop.Value.GetString();
                    }
                }

                if (!ok) return false;
                // Guard against some other local app answering on the same port.
                return app == null || app.IndexOf("ApexFX", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// The server walks up from the requested port when it is taken, and it does not
        /// report the port it settled on, so the port is discovered by probing the range.
        /// </summary>
        public static async Task<int?> DiscoverPortAsync(HttpClient http, string host, CancellationToken ct = default)
        {
            for (int port = FirstPort; port <= LastPort; port++)
            {
                try
                {
                    using var resp = await http.GetAsync($"http://{host}:{port}/api/health", ct).ConfigureAwait(false);
                    if (!resp.IsSuccessStatusCode) continue;
                    var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    if (IsHealthyJson(body)) return port;
                }
                catch
                {
                    // Port not listening, or not our server: try the next one.
                }
            }
            return null;
        }
    }

    public class ServerManager : IDisposable
    {
        private Process _serverProcess;
        private readonly HttpClient _httpClient;
        private readonly string _serverExePath;
        private readonly string _dataDir;
        private bool _disposed = false;
        private const string ServerHost = "127.0.0.1";
        private const string ServerProcessName = "ProTradingServer";

        public bool IsRunning => _serverProcess != null && !_serverProcess.HasExited;
        public bool IsHealthy { get; private set; } = false;
        public int Port { get; private set; } = HealthProbe.FirstPort;
        public string BaseUrl => $"http://{ServerHost}:{Port}";

        private readonly Func<AppSettings?>? _settingsProvider;

        /// <summary>Leverage applied to the server process on its next start.</summary>
        public int Leverage => _settingsProvider?.Invoke()?.Leverage ?? 100;

        /// <summary>Starting balance for a fresh demo account.</summary>
        public double InitialBalance => _settingsProvider?.Invoke()?.InitialBalance ?? 10000;

        public ServerManager(Func<AppSettings?>? settingsProvider = null)
        {
            _settingsProvider = settingsProvider;
            _httpClient = new HttpClient
            {
                // Local health probes only: fail fast so port scanning stays quick.
                Timeout = TimeSpan.FromSeconds(2)
            };

            // Data directory in LocalAppData
            _dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ProTradingApp"
            );
            Directory.CreateDirectory(_dataDir);
            Directory.CreateDirectory(Path.Combine(_dataDir, "data"));

            // Extract embedded server EXE
            _serverExePath = Path.Combine(_dataDir, "ProTradingServer.exe");
            ExtractEmbeddedServer();
        }

        private void ExtractEmbeddedServer()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var resourceName = "ProTradingApp.Server.exe";

                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    // Fallback: copy from build output if running from IDE
                    var fallbackPath = Path.GetFullPath(Path.Combine(
                        AppDomain.CurrentDomain.BaseDirectory,
                        "..\\..\\..\\..\\..\\proj\\dist\\ApexFX-AI.exe"
                    ));
                    if (File.Exists(fallbackPath))
                    {
                        File.Copy(fallbackPath, _serverExePath, true);
                        return;
                    }
                    throw new FileNotFoundException($"Embedded resource '{resourceName}' not found and fallback not available");
                }

                // Skip the 100 MB write when the previous extraction is already the right size.
                if (File.Exists(_serverExePath) && new FileInfo(_serverExePath).Length == stream.Length)
                {
                    return;
                }

                // A leftover server process from a crashed session locks the file, which used to
                // abort startup with no message. Stop it before replacing the binary.
                StopStaleServerProcesses();

                var tempPath = _serverExePath + ".new";
                using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.CopyTo(fileStream);
                }

                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        File.Move(tempPath, _serverExePath, overwrite: true);
                        return;
                    }
                    catch (IOException) when (attempt < 4)
                    {
                        StopStaleServerProcesses();
                        Thread.Sleep(400);
                    }
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to extract embedded server: {ex.Message}", ex);
            }
        }

        private void StopStaleServerProcesses()
        {
            foreach (var proc in Process.GetProcessesByName(ServerProcessName))
            {
                try
                {
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(3000);
                }
                catch
                {
                    // Not ours, or already gone.
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }

        public async Task StartAsync(IProgress<(string Message, int Percent)> progress = null)
        {
            if (IsRunning) return;

            progress?.Report(("استخراج ملفات الخادم...", 10));

            // Ensure server EXE exists
            if (!File.Exists(_serverExePath))
            {
                ExtractEmbeddedServer();
            }

            progress?.Report(("تشغيل خادم التداول...", 30));

            var startInfo = new ProcessStartInfo
            {
                FileName = _serverExePath,
                WorkingDirectory = _dataDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                StandardErrorEncoding = System.Text.Encoding.UTF8,
                EnvironmentVariables =
                {
                    ["APEX_NO_BROWSER"] = "1",
                    ["DB_PATH"] = Path.Combine(_dataDir, "data", "trading.db"),
                    ["PORT"] = HealthProbe.FirstPort.ToString(),
                    // Leverage and starting balance come from the user's saved settings,
                    // so the control in the Accounts screen actually reaches the server.
                    ["LEVERAGE"] = Leverage.ToString(),
                    ["INITIAL_BALANCE"] = InitialBalance.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
                }
            };

            _serverProcess = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            _serverProcess.OutputDataReceived += (s, e) => LogServerOutput(e.Data);
            _serverProcess.ErrorDataReceived += (s, e) => LogServerError(e.Data);
            _serverProcess.Exited += (s, e) => OnServerExited();

            bool started = _serverProcess.Start();
            if (!started)
            {
                throw new InvalidOperationException("Failed to start server process");
            }

            _serverProcess.BeginOutputReadLine();
            _serverProcess.BeginErrorReadLine();

            progress?.Report(("انتظار جاهزية الخادم...", 60));

            // Wait for server to be ready
            await WaitForReadyAsync(progress);
        }

        private async Task WaitForReadyAsync(IProgress<(string Message, int Percent)> progress)
        {
            var deadline = DateTime.UtcNow.AddSeconds(25);

            while (DateTime.UtcNow < deadline)
            {
                // The child may exit straight away (port taken, missing dependency).
                if (_serverProcess != null && _serverProcess.HasExited && _serverProcess.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Server process exited with code {_serverProcess.ExitCode} before becoming ready.");
                }

                var port = await HealthProbe.DiscoverPortAsync(_httpClient, ServerHost).ConfigureAwait(false);
                if (port.HasValue)
                {
                    Port = port.Value;
                    IsHealthy = true;
                    progress?.Report(("الخادم جاهز!", 100));
                    return;
                }

                progress?.Report(("جاري التشغيل...", 60));
                await Task.Delay(500).ConfigureAwait(false);
            }

            throw new TimeoutException(
                $"Server did not become ready in time (probed ports {HealthProbe.FirstPort}-{HealthProbe.LastPort}).");
        }

        public async Task RestartAsync()
        {
            Stop();
            await Task.Delay(1000);
            await StartAsync();
        }

        public void Stop()
        {
            if (_serverProcess != null && !_serverProcess.HasExited)
            {
                try
                {
                    _serverProcess.Kill(true);
                    _serverProcess.WaitForExit(5000);
                }
                catch
                {
                    // Ignore
                }
            }
            IsHealthy = false;
        }

        private void OnServerExited()
        {
            IsHealthy = false;
            // Could trigger restart here if not shutting down
        }

        private void LogServerOutput(string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            // Log to file if needed
            System.Diagnostics.Debug.WriteLine($"[SERVER] {data}");
        }

        private void LogServerError(string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            System.Diagnostics.Debug.WriteLine($"[SERVER ERROR] {data}");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Stop();
            _httpClient?.Dispose();
        }
    }
}
