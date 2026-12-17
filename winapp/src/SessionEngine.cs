using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FreefallWindows
{
    public enum InputMode { DryRun, Background, Drive, Guide }
    public enum CaptureMode { Screen, App }
    public enum BuddyState { Idle, Listening, Thinking, Working, Waiting, Paused, Error, Done }
    public enum ConnectionState { Off, Connecting, Connected, Unreachable }

    public static class ModeExt
    {
        public static string ToWire(this InputMode m)
        {
            switch (m)
            {
                case InputMode.Background: return "background";
                case InputMode.Drive: return "drive";
                case InputMode.Guide: return "guide";
                default: return "dry-run";
            }
        }

        public static InputMode ParseMode(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "background": return InputMode.Background;
                case "drive": return InputMode.Drive;
                case "guide": return InputMode.Guide;
                default: return InputMode.DryRun;
            }
        }

        public static string Title(this InputMode m)
        {
            switch (m)
            {
                case InputMode.Background: return "Background";
                case InputMode.Drive: return "Drive";
                case InputMode.Guide: return "Guide";
                default: return "Dry-run";
            }
        }

        public static string Note(this InputMode m)
        {
            switch (m)
            {
                case InputMode.Background: return "Acts in your apps while you keep working. Your pointer stays put.";
                case InputMode.Drive: return "Uses your real mouse and keyboard. Move to take over.";
                case InputMode.Guide: return "Explains, points and draws. You do the clicking; it never acts.";
                default: return "Shows what it would do. Nothing is clicked.";
            }
        }
    }

    public sealed class ProviderDef
    {
        public string Name;
        public string Vendor;
        public string KeyAccount;
        public string DefaultModel;
        public string KeyHint;
        public bool Scripted { get { return Vendor == "fake"; } }
    }

    public sealed class StepRecord
    {
        public string Id;
        public string Line;
        public string Text;
        public string Status; // done, active, waiting, todo, failed
        public bool Ok = true;
        public string Via = "";
        public double? See, Send, Think, Act, App, Check, WaitedMs;
        public double TotalMs
        {
            get { return (See ?? 0) + (Send ?? 0) + (Think ?? 0) + (Act ?? 0) + (App ?? 0) + (Check ?? 0); }
        }
    }

    public sealed class TaskRecord
    {
        public string Id;
        public string Run;
        public string Title;
        public string State; // active, queued, done, stopped
        public DateTime Started;
        public DateTime? Ended;
        public string Mode;
        public List<string> Notes = new List<string>();
        public List<StepRecord> Steps = new List<StepRecord>();

        public double DurationSeconds
        {
            get { return ((Ended ?? DateTime.UtcNow) - Started).TotalSeconds; }
        }
        public bool Landed { get { return State == "done"; } }
    }

    public sealed class MemoryEntry
    {
        public string Kind; // task | preference
        public string Text;
        public string At;
    }

    /// Pure rules matching FreefallCore BrainLaunch + Disclosure.
    public static class FreefallRules
    {
        public const string Version = "0.3.0";
        public const string ClientName = "Freefall.app/0.3";
        public const string DefaultBrainUrl = "ws://127.0.0.1:8765/v1/session";

        public static readonly ProviderDef[] Providers = new[]
        {
            new ProviderDef { Name = "OpenRouter", Vendor = "openrouter", KeyAccount = "OPENROUTER_API_KEY", DefaultModel = "anthropic/claude-haiku-5.5", KeyHint = "One key for many models: openrouter.ai/keys" },
            new ProviderDef { Name = "OpenAI", Vendor = "openai", KeyAccount = "OPENAI_API_KEY", DefaultModel = "gpt-6-luna", KeyHint = "platform.openai.com/api-keys" },
            new ProviderDef { Name = "Anthropic", Vendor = "anthropic", KeyAccount = "ANTHROPIC_API_KEY", DefaultModel = "claude-haiku-5-5", KeyHint = "console.anthropic.com/settings/keys" },
            new ProviderDef { Name = "Gemini", Vendor = "gemini", KeyAccount = "GEMINI_API_KEY", DefaultModel = "gemini-3.1-flash-lite", KeyHint = "aistudio.google.com/apikey" },
            new ProviderDef { Name = "DeepSeek", Vendor = "deepseek", KeyAccount = "DEEPSEEK_API_KEY", DefaultModel = "deepseek-flash", KeyHint = "platform.deepseek.com/api_keys" },
            new ProviderDef { Name = "Local", Vendor = "ollama", KeyAccount = null, DefaultModel = "qwen3-vl:4b-instruct", KeyHint = "Runs on this PC with Ollama, no key needed" },
            new ProviderDef { Name = "ChatGPT plan", Vendor = "chatgpt", KeyAccount = null, DefaultModel = "default", KeyHint = "Uses your Codex CLI (codex login), no API key" },
            new ProviderDef { Name = "Demo", Vendor = "fake", KeyAccount = null, DefaultModel = "demo", KeyHint = "A scripted model for a first look: no key, no network" }
        };

        public static readonly Tuple<string, string>[] VoiceLanguages = new[]
        {
            Tuple.Create("", "Detect automatically"),
            Tuple.Create("en", "English"),
            Tuple.Create("fa", "Persian (Farsi)"),
            Tuple.Create("es", "Spanish"),
            Tuple.Create("fr", "French"),
            Tuple.Create("de", "German"),
            Tuple.Create("pt", "Portuguese (Brazil)"),
            Tuple.Create("ar", "Arabic"),
            Tuple.Create("hi", "Hindi"),
            Tuple.Create("zh", "Chinese"),
            Tuple.Create("ja", "Japanese"),
            Tuple.Create("ko", "Korean"),
            Tuple.Create("ru", "Russian")
        };

        public static readonly Tuple<string, string, string, string>[] LocalSpeechModels = new[]
        {
            Tuple.Create("parakeet:v3", "Parakeet v3", "670 MB", "Recommended. Accurate and quick, 25 European languages."),
            Tuple.Create("canary:180m-flash", "Canary 180M Flash", "580 MB", "Fastest, English, French, German or Spanish."),
            Tuple.Create("whisper:small", "Whisper Small", "250 MB", "Smallest, 99 languages (including Persian)."),
            Tuple.Create("whisper:turbo", "Whisper Turbo", "1.1 GB", "Accurate, 99 languages.")
        };

        public static ProviderDef GetProvider(string name)
        {
            return Providers.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) ?? Providers[0];
        }

        public static string BuildSpec(string providerName, string model)
        {
            var p = GetProvider(providerName);
            string m = (model ?? "").Trim();
            return p.Vendor + ":" + (string.IsNullOrEmpty(m) ? p.DefaultModel : m);
        }

        public static InputMode EffectiveMode(InputMode requested, string providerName, bool driveConsent)
        {
            if (GetProvider(providerName).Scripted)
                return requested == InputMode.Guide ? InputMode.Guide : InputMode.DryRun;
            if (requested == InputMode.Drive && !driveConsent)
                return InputMode.Background;
            return requested;
        }

        public static string NewRandomHex(int bytes = 32)
        {
            byte[] buf = new byte[bytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buf);
            var sb = new StringBuilder(bytes * 2);
            foreach (byte b in buf) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        public static string ComputeOwnerProof(string token, bool isBrainRole, string nonce)
        {
            string role = isBrainRole ? "freefall owner brain\n" : "freefall owner app\n";
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(token)))
            {
                byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(role + nonce));
                var sb = new StringBuilder(64);
                foreach (byte b in mac) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static string CompanyForVendor(string vendor)
        {
            switch ((vendor ?? "").ToLowerInvariant())
            {
                case "openrouter": return "OpenRouter";
                case "openai":
                case "openai-responses":
                case "openai-realtime":
                case "realtime":
                case "openai-decisions":
                case "decisions":
                case "chatgpt":
                case "codex": return "OpenAI";
                case "anthropic":
                case "claude": return "Anthropic";
                case "gemini":
                case "google":
                case "gemini-live":
                case "gemini-duplex":
                case "gemini-computer-use":
                case "gemini-decision": return "Google";
                case "deepseek": return "DeepSeek";
                case "vercel": return "Vercel";
                case "groq": return "Groq";
                case "jev":
                case "typesafe": return "TypeSafe";
                default: return null;
            }
        }

        public static string ModelCompany(string model)
        {
            if (string.IsNullOrEmpty(model) || !model.Contains("/")) return null;
            string prefix = model.Split('/')[0].ToLowerInvariant();
            switch (prefix)
            {
                case "google": return "Google";
                case "openai": return "OpenAI";
                case "anthropic": return "Anthropic";
                case "meta-llama":
                case "meta": return "Meta";
                case "mistralai":
                case "mistral": return "Mistral";
                case "qwen": return "Alibaba Cloud";
                case "x-ai":
                case "xai": return "xAI";
                case "deepseek": return "DeepSeek";
                default: return null;
            }
        }

        public static List<string> ComputeRecipients(string providerName, string model, string liveProvider, bool includeLive, bool hasOpenAiKey, bool voiceLocal, IEnumerable<string> brainSpecs)
        {
            var list = new List<string>();
            Action<string> add = s => { if (!string.IsNullOrEmpty(s) && !list.Contains(s)) list.Add(s); };

            var p = GetProvider(providerName);
            string comp = CompanyForVendor(p.Vendor);
            if (comp != null)
            {
                string routed = ModelCompany(model);
                add((routed != null && routed != comp) ? string.Format("{0} ({1} model)", comp, routed) : comp);
            }
            if (!voiceLocal && includeLive && !string.IsNullOrEmpty(liveProvider))
            {
                string lv = liveProvider.Split(':')[0];
                add(CompanyForVendor(lv));
            }
            if (hasOpenAiKey && !p.Scripted && p.Vendor != "ollama") add("OpenAI");
            if (brainSpecs != null)
            {
                foreach (var sp in brainSpecs)
                {
                    if (string.IsNullOrWhiteSpace(sp)) continue;
                    string v = sp.Split(':')[0].Trim().ToLowerInvariant();
                    if (v == "local" || v == "fake" || v == "off" || v == "whisper-local" || v == "parakeet" || v == "canary" || v == "whisper" || v == "ollama")
                        continue;
                    add(CompanyForVendor(v));
                }
            }
            return list;
        }

        public static string JoinNames(IList<string> names)
        {
            if (names == null || names.Count == 0) return "";
            if (names.Count == 1) return names[0];
            return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }

        public static string FirstRunDisclosure(IList<string> recipients, bool voiceLocal, bool memoryOn)
        {
            string memLocal = "Memory is on: your recent tasks and stated preferences stay on this PC in ~/.freefall.";
            string memSent = "Memory is on: your requests also carry a short list of your recent tasks and stated preferences, kept only on this PC in ~/.freefall.";
            if (recipients == null || recipients.Count == 0)
            {
                string b = "Freefall reads your screen, your voice and the text of the app you are using on this PC only, while it is running.";
                return memoryOn ? b + " " + memLocal : b;
            }
            string baseText = voiceLocal
                ? string.Format("Freefall sends your screen and the text of the app you are using to {0}, while it is running. Your voice stays on this PC.", JoinNames(recipients))
                : string.Format("Freefall sends your screen, your voice and the text of the app you are using to {0}, while it is running.", JoinNames(recipients));
            return memoryOn ? baseText + " " + memSent : baseText;
        }

        public static string IndicatorText(CaptureMode cap, string targetApp, IList<string> recipients, bool active, bool voiceLocal)
        {
            string stays = voiceLocal ? "; your voice stays on this PC" : "";
            if (cap == CaptureMode.Screen)
            {
                if (recipients.Count == 0) return "Your screen, voice and app text stay on this PC";
                if (voiceLocal)
                    return active
                        ? string.Format("Sending your screen and app text to {0}{1}", JoinNames(recipients), stays)
                        : string.Format("Shared with {0} when you ask: your screen and app text{1}", JoinNames(recipients), stays);
                return active
                    ? string.Format("Sending your screen, voice and app text to {0}", JoinNames(recipients))
                    : string.Format("Shared with {0} when you ask: your screen, voice and app text", JoinNames(recipients));
            }
            else
            {
                if (string.IsNullOrWhiteSpace(targetApp)) return "Private mode: pick an app to share in Settings";
                if (recipients.Count == 0) return string.Format("Private: only {0}, and it stays on this PC", targetApp);
                return active
                    ? string.Format("Private: sending only {0} to {1}{2}", targetApp, JoinNames(recipients), stays)
                    : string.Format("Private: {0} only, shared with {1} when you ask{2}", targetApp, JoinNames(recipients), stays);
            }
        }

        public static string TrayTitle(CaptureMode cap, string targetApp, IList<string> recipients, bool active)
        {
            if (cap == CaptureMode.App && string.IsNullOrWhiteSpace(targetApp)) return "Private: no app picked";
            if (recipients.Count == 0) return "Stays on this PC";
            if (!active) return string.Format("Shared with {0} when you ask", JoinNames(recipients));
            return string.Format("{0} -> {1}", cap == CaptureMode.Screen ? "Screen" : targetApp, string.Join(", ", recipients));
        }

        public static string HumanizeCommandLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return "Step";
            string s = line.Trim();
            string verb = s.Split(new[] { ' ', '\t' }, 2)[0].ToLowerInvariant();
            string rest = s.Length > verb.Length ? s.Substring(verb.Length).Trim() : "";
            switch (verb)
            {
                case "click": return "Clicked " + rest;
                case "double": return "Double-clicked " + rest;
                case "move": return "Moved to " + rest;
                case "drag": return "Dragged " + rest;
                case "scroll": return "Scrolled " + rest;
                case "type": return "Typed " + rest;
                case "press": return "Pressed " + rest;
                case "focus": return "Focused " + rest;
                case "open": return "Opened " + rest;
                case "wait": return "Waited " + rest + " ms";
                case "point": return "Pointed at " + rest;
                case "say": return "Said " + rest;
                case "done": return "Finished " + rest;
                case "highlight":
                case "box": return "Highlighted " + rest;
                case "circle":
                case "ellipse": return "Circled " + rest;
                case "arrow": return "Drew arrow " + rest;
                case "answer": return "Wrote answer";
                default: return char.ToUpperInvariant(s[0]) + s.Substring(1);
            }
        }
    }

    /// Manages starting and stopping the bundled or local `.venv` Python brain process with owner token security.
    public sealed class BrainProcessManager : IDisposable
    {
        private Process _proc;
        private readonly object _lock = new object();
        private readonly List<string> _logTail = new List<string>();

        public string OwnerToken { get; private set; }
        public int Port { get; private set; }
        public bool IsRunning
        {
            get
            {
                lock (_lock)
                {
                    return _proc != null && !_proc.HasExited;
                }
            }
        }

        public static string BrainLogPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Freefall", "Logs");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "brain.log");
            }
        }

        public static string FindPythonExecutable(out string repoRoot)
        {
            repoRoot = null;
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new List<Tuple<string, string>>();

            // 1. Bundled brain next to binary (MSI style: ..\brain\python\python.exe)
            string bundled = Path.GetFullPath(Path.Combine(exeDir, "..", "brain", "python", "python.exe"));
            candidates.Add(Tuple.Create(bundled, (string)null));

            // 2. Walk up from exeDir or current directory to find repo root `.venv\Scripts\python.exe`
            string[] bases = { exeDir, Environment.CurrentDirectory };
            foreach (var b in bases)
            {
                DirectoryInfo d = new DirectoryInfo(b);
                for (int i = 0; i < 5 && d != null; i++)
                {
                    string pyproj = Path.Combine(d.FullName, "pyproject.toml");
                    string venvPy = Path.Combine(d.FullName, ".venv", "Scripts", "python.exe");
                    if (File.Exists(venvPy))
                    {
                        candidates.Add(Tuple.Create(venvPy, File.Exists(pyproj) ? d.FullName : null));
                    }
                    d = d.Parent;
                }
            }

            foreach (var c in candidates)
            {
                if (File.Exists(c.Item1))
                {
                    repoRoot = c.Item2;
                    return c.Item1;
                }
            }
            return null;
        }

        private static bool IsPortOpen(string host, int port)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    var ar = tcp.BeginConnect(host, port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(250);
                    if (ok && tcp.Connected) { tcp.EndConnect(ar); return true; }
                }
            }
            catch { }
            return false;
        }

        public bool EnsureStarted(string host, int requestedPort, string providerSpec, List<string> extraArgs, Dictionary<string, string> keys, out int actualPort, out string error)
        {
            actualPort = requestedPort;
            error = null;

            lock (_lock)
            {
                if (_proc != null && !_proc.HasExited && IsPortOpen(host, Port))
                {
                    actualPort = Port;
                    return true;
                }
                StopInternal();
            }

            // Pick a free port starting at requestedPort (up to +10)
            int chosenPort = -1;
            for (int p = requestedPort; p <= requestedPort + 10; p++)
            {
                if (!IsPortOpen(host, p)) { chosenPort = p; break; }
            }
            if (chosenPort < 0)
            {
                error = string.Format("Port {0} and the next 10 ports are already in use by other programs.", requestedPort);
                return false;
            }

            string repoRoot;
            string pythonExe = FindPythonExecutable(out repoRoot);
            if (pythonExe == null)
            {
                error = "Freefall could not find its Python brain (.venv\\Scripts\\python.exe).";
                return false;
            }

            string token = FreefallRules.NewRandomHex(32);
            var args = new List<string>
            {
                "-u", "-m", "freefall.cli", "serve",
                "--host", host,
                "--port", chosenPort.ToString(CultureInfo.InvariantCulture),
                "--app-provider", providerSpec
            };
            if (extraArgs != null) args.AddRange(extraArgs);

            var psi = new ProcessStartInfo
            {
                FileName = pythonExe,
                Arguments = string.Join(" ", args.Select(QuoteArg)),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = repoRoot ?? Path.GetDirectoryName(pythonExe)
            };

            // Scrub inherited *_API_KEY variables so only keys explicitly saved in Freefall reach the brain
            var toRemove = new List<string>();
            foreach (string k in psi.EnvironmentVariables.Keys)
            {
                if (k.EndsWith("_API_KEY", StringComparison.OrdinalIgnoreCase)) toRemove.Add(k);
            }
            foreach (var k in toRemove) psi.EnvironmentVariables.Remove(k);

            var givenKeys = new List<string>();
            if (keys != null)
            {
                foreach (var kv in keys)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value))
                    {
                        psi.EnvironmentVariables[kv.Key] = kv.Value;
                        givenKeys.Add(kv.Key);
                    }
                }
            }
            givenKeys.Sort(StringComparer.Ordinal);
            psi.EnvironmentVariables["FREEFALL_OWNER_TOKEN"] = token;
            psi.EnvironmentVariables["FREEFALL_APP_KEYS"] = string.Join(",", givenKeys);
            psi.EnvironmentVariables["FREEFALL_EXIT_WITH_APP"] = "1";
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";

            try
            {
                var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
                lock (_logTail) { _logTail.Clear(); }
                DataReceivedEventHandler logHandler = (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        lock (_logTail)
                        {
                            _logTail.Add(e.Data);
                            if (_logTail.Count > 40) _logTail.RemoveAt(0);
                        }
                        try { File.AppendAllText(BrainLogPath, e.Data + Environment.NewLine); } catch { }
                    }
                };
                p.OutputDataReceived += logHandler;
                p.ErrorDataReceived += logHandler;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                lock (_lock)
                {
                    _proc = p;
                    OwnerToken = token;
                    Port = chosenPort;
                }

                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 15000)
                {
                    if (p.HasExited)
                    {
                        error = "Brain exited early: " + LastLogLine();
                        return false;
                    }
                    if (IsPortOpen(host, chosenPort))
                    {
                        actualPort = chosenPort;
                        return true;
                    }
                    Thread.Sleep(120);
                }

                error = "Timed out waiting for Freefall brain to listen on port " + chosenPort + ". " + LastLogLine();
                Stop();
                return false;
            }
            catch (Exception ex)
            {
                error = "Could not start Freefall brain: " + ex.Message;
                return false;
            }
        }

        public string LastLogLine()
        {
            lock (_logTail)
            {
                return _logTail.LastOrDefault() ?? "See " + BrainLogPath;
            }
        }

        private static string QuoteArg(string a)
        {
            if (string.IsNullOrEmpty(a)) return "\"\"";
            if (!a.Any(ch => char.IsWhiteSpace(ch) || ch == '"')) return a;
            return "\"" + a.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        public void Stop()
        {
            lock (_lock) { StopInternal(); }
        }

        private void StopInternal()
        {
            if (_proc != null)
            {
                try
                {
                    if (!_proc.HasExited)
                    {
                        try { _proc.StandardInput.Close(); } catch { }
                        if (!_proc.WaitForExit(800)) _proc.Kill();
                    }
                }
                catch { }
                try { _proc.Dispose(); } catch { }
                _proc = null;
            }
            OwnerToken = null;
        }

        public void Dispose() { Stop(); }
    }

    /// Full WebSocket v1 ClientSession speaking JSON envelopes + 13-byte big-endian binary media frames.
    public sealed class WindowsClientSession : IDisposable
    {
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private readonly ScreenCaptureEngine _capturer = new ScreenCaptureEngine();
        private readonly UiaBridge _uia = new UiaBridge();
        public readonly WindowsInputExecutor Executor = new WindowsInputExecutor();

        private Timer _captureTimer;
        private Timer _stateTimer;
        private int _capturingFlag;

        public Uri BrainUri;
        public InputMode Mode = InputMode.Background;
        public bool DriveConsent;
        public string OwnerToken;
        public CaptureMode CaptureScopeMode = CaptureMode.Screen;
        public string TargetAppName;
        public bool Confirmations = true;
        public double ConfirmCountdown = 3.0;
        public bool BlankFramesOnly = false;
        public bool DrawingsVisible = true;
        public bool SpeakLive = false;

        private TargetBinding? _boundTarget;
        private string _expectedBrainProof;
        private volatile bool _brainVerified;
        private volatile bool _stopped;
        private volatile bool _planning;
        private volatile bool _busy;
        private uint _frameSeq;

        // Frame mapping cache: seq -> (region, shotW, shotH, displayId)
        private readonly ConcurrentDictionary<uint, Tuple<Rectangle, int, int, uint>> _frameMaps =
            new ConcurrentDictionary<uint, Tuple<Rectangle, int, int, uint>>();
        private Tuple<Rectangle, int, int, uint> _latestMap;

        // Element tables: tableId -> list of AxItem
        private readonly ConcurrentDictionary<string, List<AxItem>> _tables =
            new ConcurrentDictionary<string, List<AxItem>>();
        private int _tableSerial;
        private string _lastTableSig;
        private string _lastTableId;

        private readonly MemoryStream _talkAudioBuffer = new MemoryStream();
        private bool _keepingTalkAudio;

        public string SessionId { get; private set; }
        public bool IsAgentBusy
        {
            get { return (_planning || _busy || Executor.HeldItems.Count > 0) && !_stopped; }
        }

        // Events marshaled back to AppState
        public Action<Dictionary<string, object>> OnSessionCreated;
        public Action<string> OnDisconnected;
        public Action<string, string> OnLabelUpdated;
        public Action<Dictionary<string, object>> OnTaskUpdated;
        public Action<Dictionary<string, object>> OnClockReport;
        public Action<string> OnSay;
        public Action<string, string, bool> OnError;
        public Action<string, string, bool, string> OnCommandDone; // cmdId, line, ok, via
        public Action<string, Point?, bool> OnSafetyPreview;       // cmdId, screenPoint, withdrawn
        public Action<string, string, double> OnConfirmRequest;    // confirmId, summary, countdown
        public Action<Dictionary<string, object>> OnInkDraw;
        public Action<DrawCommandSpec, Rectangle?> OnDrawCommand;  // draw overlay items
        public Action OnClearDrawings;
        public Action<Point, string> OnGuidePoint;
        public Action<Point> OnActionTargetFlight;
        public Action<byte[]> OnLiveVoiceAudio;
        public Action<bool, string, string> OnLiveState;
        public Action<string, string> OnLiveTranscript;

        public double Now() { return _clock.Elapsed.TotalSeconds; }

        public async Task ConnectAsync()
        {
            _cts = new CancellationTokenSource();
            _ws = new ClientWebSocket();

            if (CaptureScopeMode == CaptureMode.App && !string.IsNullOrWhiteSpace(TargetAppName))
            {
                string err;
                _boundTarget = Win32Native.FindTargetApp(TargetAppName, out err);
                if (!_boundTarget.HasValue)
                {
                    if (OnError != null) OnError("target_app", err, false);
                }
            }

            try
            {
                await _ws.ConnectAsync(BrainUri, _cts.Token);
            }
            catch (Exception ex)
            {
                if (OnDisconnected != null) OnDisconnected("Cannot reach the brain: " + ex.Message);
                return;
            }

            await SendSessionCreateAsync();
            Task.Run(() => ReceiveLoopAsync(_cts.Token));

            // 10s handshake timeout
            Task.Delay(10000).ContinueWith(t =>
            {
                if (!_brainVerified && !_stopped && _cts != null && !_cts.IsCancellationRequested)
                {
                    if (OnDisconnected != null) OnDisconnected("The brain did not answer session.created in time.");
                    Close();
                }
            });
        }

        private async Task SendSessionCreateAsync()
        {
            var displays = Win32Native.GetDisplays().Select(d => new Dictionary<string, object>
            {
                { "id", d.Id },
                { "width_pt", d.Width },
                { "height_pt", d.Height },
                { "scale", 1.0 },
                { "origin", new[] { d.X, d.Y } }
            }).ToList();

            var modes = new List<string> { "dry-run" };
            if (Mode != InputMode.DryRun) modes.Add(Mode.ToWire());

            var caps = new List<string> { "ax.query", "ax.elements", "live", "voice.out", "draw" };
            if (DrawingsVisible && CaptureScopeMode == CaptureMode.Screen) caps.Add("draw.visible");

            var data = new Dictionary<string, object>
            {
                { "client", FreefallRules.ClientName },
                { "platform", "windows" },
                { "displays", displays },
                { "modes", modes },
                { "mode", Mode.ToWire() },
                { "input_backend", Mode == InputMode.DryRun || Mode == InputMode.Guide ? "dry-run" : (Mode == InputMode.Drive ? "sendinput" : "uia-win32") },
                { "capture", CaptureScopeMode == CaptureMode.App ? "app" : "screen" },
                { "capabilities", caps },
                { "drive_consent", DriveConsent }
            };
            if (!string.IsNullOrWhiteSpace(TargetAppName) && CaptureScopeMode == CaptureMode.App)
                data["target_app"] = TargetAppName;
            if (!Confirmations)
                data["confirmations"] = false;

            if (!string.IsNullOrEmpty(OwnerToken))
            {
                string nonce = FreefallRules.NewRandomHex(32);
                data["owner_nonce"] = nonce;
                data["owner_proof"] = FreefallRules.ComputeOwnerProof(OwnerToken, false, nonce);
                _expectedBrainProof = FreefallRules.ComputeOwnerProof(OwnerToken, true, nonce);
            }

            await SendEnvelopeAsync("session.create", data, forceBeforeVerify: true);
        }

        private async Task SendEnvelopeAsync(string type, object data, bool forceBeforeVerify = false)
        {
            if (!forceBeforeVerify && !_brainVerified && !string.IsNullOrEmpty(OwnerToken)) return;
            if (_ws == null || _ws.State != WebSocketState.Open) return;

            var env = new Dictionary<string, object>
            {
                { "type", type },
                { "id", "evt_" + Guid.NewGuid().ToString("N").Substring(0, 20) },
                { "ts", Now() },
                { "data", data ?? new Dictionary<string, object>() }
            };
            if (SessionId != null) env["session"] = SessionId;

            string text = _json.Serialize(env);
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            await _sendLock.WaitAsync();
            try
            {
                if (_ws != null && _ws.State == WebSocketState.Open)
                {
                    await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
                }
            }
            catch { }
            finally { _sendLock.Release(); }
        }

        /// Media binary frame: `>BdI` (1 byte kind, 8 bytes big-endian float64 ts, 4 bytes big-endian uint32 seq) + payload.
        private async Task SendMediaFrameAsync(byte kind, double ts, uint seq, byte[] payload)
        {
            if (!_brainVerified && !string.IsNullOrEmpty(OwnerToken)) return;
            if (_ws == null || _ws.State != WebSocketState.Open || payload == null) return;

            byte[] frame = new byte[13 + payload.Length];
            frame[0] = kind;

            byte[] tsBytes = BitConverter.GetBytes(ts);
            if (BitConverter.IsLittleEndian) Array.Reverse(tsBytes);
            Buffer.BlockCopy(tsBytes, 0, frame, 1, 8);

            byte[] seqBytes = BitConverter.GetBytes(seq);
            if (BitConverter.IsLittleEndian) Array.Reverse(seqBytes);
            Buffer.BlockCopy(seqBytes, 0, frame, 9, 4);

            Buffer.BlockCopy(payload, 0, frame, 13, payload.Length);

            await _sendLock.WaitAsync();
            try
            {
                if (_ws != null && _ws.State == WebSocketState.Open)
                {
                    await _ws.SendAsync(new ArraySegment<byte>(frame), WebSocketMessageType.Binary, true, _cts.Token);
                }
            }
            catch { }
            finally { _sendLock.Release(); }
        }

        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            var buf = new byte[64 * 1024];
            try
            {
                while (!token.IsCancellationRequested && _ws != null && _ws.State == WebSocketState.Open)
                {
                    using (var ms = new MemoryStream())
                    {
                        WebSocketReceiveResult res;
                        do
                        {
                            res = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), token);
                            if (res.MessageType == WebSocketMessageType.Close)
                            {
                                string reason = _ws.CloseStatusDescription ?? "closed";
                                if (OnDisconnected != null) OnDisconnected(reason);
                                return;
                            }
                            ms.Write(buf, 0, res.Count);
                        } while (!res.EndOfMessage);

                        byte[] msgBytes = ms.ToArray();
                        if (res.MessageType == WebSocketMessageType.Binary)
                        {
                            HandleBinaryMedia(msgBytes);
                        }
                        else if (res.MessageType == WebSocketMessageType.Text)
                        {
                            string jsonText = Encoding.UTF8.GetString(msgBytes);
                            await HandleEnvelopeAsync(jsonText);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested && OnDisconnected != null)
                    OnDisconnected(ex.Message);
            }
        }

        private void HandleBinaryMedia(byte[] msg)
        {
            if (msg == null || msg.Length <= 13) return;
            if (!_brainVerified && !string.IsNullOrEmpty(OwnerToken)) return;
            byte kind = msg[0];
            if (kind == 3 && SpeakLive && !_stopped) // voice_out PCM16 24kHz mono
            {
                byte[] pcm = new byte[msg.Length - 13];
                Buffer.BlockCopy(msg, 13, pcm, 0, pcm.Length);
                if (OnLiveVoiceAudio != null) OnLiveVoiceAudio(pcm);
            }
        }

        private async Task HandleEnvelopeAsync(string jsonText)
        {
            Dictionary<string, object> env;
            try { env = _json.Deserialize<Dictionary<string, object>>(jsonText); }
            catch { return; }
            if (env == null || !env.ContainsKey("type")) return;

            string type = Convert.ToString(env["type"]);
            var data = env.ContainsKey("data") ? env["data"] as Dictionary<string, object> : new Dictionary<string, object>();
            if (data == null) data = new Dictionary<string, object>();

            if (type == "session.created")
            {
                if (_expectedBrainProof != null)
                {
                    string proof = data.ContainsKey("owner_proof") ? Convert.ToString(data["owner_proof"]) : null;
                    if (!FreefallRules.ConstantTimeEquals(proof, _expectedBrainProof))
                    {
                        if (OnDisconnected != null) OnDisconnected("Another program answered on the brain port and failed owner verification.");
                        Close();
                        return;
                    }
                }
                SessionId = data.ContainsKey("session") ? Convert.ToString(data["session"]) : null;
                _brainVerified = true;
                StartLoops();
                if (OnSessionCreated != null) OnSessionCreated(data);
                return;
            }

            if (!_brainVerified && !string.IsNullOrEmpty(OwnerToken)) return;

            switch (type)
            {
                case "computer.label.updated":
                    string lbl = data.ContainsKey("label") ? Convert.ToString(data["label"]) : "Idle";
                    string detail = data.ContainsKey("detail") ? Convert.ToString(data["detail"]) : null;
                    _planning = lbl == "Thinking";
                    if (lbl == "Paused" || lbl == "Listening")
                    {
                        _planning = false;
                        Executor.ReleaseAll();
                    }
                    if (OnLabelUpdated != null) OnLabelUpdated(lbl, detail);
                    break;

                case "task.updated":
                    if (OnTaskUpdated != null) OnTaskUpdated(data);
                    break;

                case "clock.report":
                    if (OnClockReport != null) OnClockReport(data);
                    break;

                case "say":
                    string sayText = data.ContainsKey("text") ? Convert.ToString(data["text"]) : "";
                    if (OnSay != null) OnSay(sayText);
                    break;

                case "error":
                    string code = data.ContainsKey("code") ? Convert.ToString(data["code"]) : "error";
                    string msg = data.ContainsKey("message") ? Convert.ToString(data["message"]) : "Error";
                    bool fallback = data.ContainsKey("speech_fallback") && Convert.ToBoolean(data["speech_fallback"]);
                    if (fallback)
                    {
                        byte[] recorded;
                        lock (_talkAudioBuffer) { recorded = _talkAudioBuffer.ToArray(); _talkAudioBuffer.SetLength(0); }
                        if (recorded.Length > 1000)
                        {
                            string localHeard = await Task.Run(() => WindowsAudioEngine.TranscribePcmOnDevice(recorded));
                            if (!string.IsNullOrWhiteSpace(localHeard))
                            {
                                await SendTextAsync(localHeard.Trim(), replay: false, spoken: true);
                                break;
                            }
                        }
                    }
                    if (OnError != null) OnError(code, msg, fallback);
                    break;

                case "computer.safety.started":
                case "computer.safety.finished":
                    string scmd = data.ContainsKey("cmd_id") ? Convert.ToString(data["cmd_id"]) : "";
                    bool withdrawn = data.ContainsKey("withdrawn") && Convert.ToBoolean(data["withdrawn"]);
                    Point? targetPt = null;
                    if (data.ContainsKey("target") && data["target"] is Dictionary<string, object>)
                    {
                        var td = (Dictionary<string, object>)data["target"];
                        uint fseq = data.ContainsKey("frame_seq") ? Convert.ToUInt32(data["frame_seq"]) : _frameSeq;
                        targetPt = FrameToScreen(Convert.ToDouble(td["x"]), Convert.ToDouble(td["y"]), fseq);
                    }
                    if (OnSafetyPreview != null) OnSafetyPreview(scmd, targetPt, withdrawn);
                    break;

                case "confirm.request":
                    string cid = data.ContainsKey("confirm_id") ? Convert.ToString(data["confirm_id"]) : "";
                    string summary = data.ContainsKey("summary") ? Convert.ToString(data["summary"]) : "Confirm action";
                    double cd = data.ContainsKey("countdown_s") ? Math.Min(ConfirmCountdown, Convert.ToDouble(data["countdown_s"])) : ConfirmCountdown;
                    if (OnConfirmRequest != null) OnConfirmRequest(cid, summary, cd);
                    break;

                case "ink.draw":
                    if (OnInkDraw != null) OnInkDraw(data);
                    break;

                case "ax.query":
                    string qid = data.ContainsKey("query_id") ? Convert.ToString(data["query_id"]) : "";
                    Task.Run(() => AnswerAxQueryAsync(qid));
                    break;

                case "live.state":
                    bool lon = data.ContainsKey("on") && Convert.ToBoolean(data["on"]);
                    string lprov = data.ContainsKey("provider") ? Convert.ToString(data["provider"]) : null;
                    string lerr = data.ContainsKey("error") ? Convert.ToString(data["error"]) : null;
                    if (OnLiveState != null) OnLiveState(lon, lprov, lerr);
                    break;

                case "live.transcript":
                    string role = data.ContainsKey("role") ? Convert.ToString(data["role"]) : "agent";
                    string ltxt = data.ContainsKey("text") ? Convert.ToString(data["text"]) : "";
                    if (OnLiveTranscript != null) OnLiveTranscript(role, ltxt);
                    break;

                case "computer.commands":
                    var cmdsRaw = data.ContainsKey("cmds") ? data["cmds"] as System.Collections.ArrayList : null;
                    if (cmdsRaw != null)
                    {
                        Task.Run(() => ExecuteCommandsBatchAsync(cmdsRaw));
                    }
                    break;
            }
        }

        private void StartLoops()
        {
            _captureTimer = new Timer(_ => CaptureTick(), null, 50, 450);
            _stateTimer = new Timer(_ => StateTick(), null, 200, 500);
        }

        private async void CaptureTick()
        {
            if (_stopped || _ws == null || _ws.State != WebSocketState.Open) return;
            if (Interlocked.Exchange(ref _capturingFlag, 1) == 1) return;
            try
            {
                double capturedAt = Now();
                if (BlankFramesOnly)
                {
                    uint seq = ++_frameSeq;
                    byte[] gray = ScreenCaptureEngine.BlankGrayJpeg(1280, 720);
                    var rect = new Rectangle(0, 0, 1280, 720);
                    var map = Tuple.Create(rect, 1280, 720, 1u);
                    _frameMaps[seq] = map;
                    _latestMap = map;
                    await SendMediaFrameAsync(1, Now(), seq, gray);
                    await SendEnvelopeAsync("media.frame.meta", new Dictionary<string, object>
                    {
                        { "seq", seq }, { "width", 1280 }, { "height", 720 },
                        { "display", 1 }, { "scale", 1.0 }, { "captured", capturedAt }
                    });
                    return;
                }

                bool isPriv = CaptureScopeMode == CaptureMode.App;
                if (isPriv && !_boundTarget.HasValue && !string.IsNullOrWhiteSpace(TargetAppName))
                {
                    string err;
                    _boundTarget = Win32Native.FindTargetApp(TargetAppName, out err);
                }

                var shot = _capturer.Capture(isPriv, _boundTarget, 0, forceHeartbeat: _frameSeq == 0);
                if (!shot.HasValue) return;

                var s = shot.Value;
                uint fseq = ++_frameSeq;
                var mapping = Tuple.Create(s.Region, s.Width, s.Height, s.DisplayId);
                _frameMaps[fseq] = mapping;
                _latestMap = mapping;
                if (_frameMaps.Count > 48)
                {
                    uint oldest = _frameMaps.Keys.Min();
                    Tuple<Rectangle, int, int, uint> dummy;
                    _frameMaps.TryRemove(oldest, out dummy);
                }

                await SendMediaFrameAsync(1, Now(), fseq, s.Jpeg);
                var meta = new Dictionary<string, object>
                {
                    { "seq", fseq },
                    { "width", s.Width },
                    { "height", s.Height },
                    { "display", s.DisplayId },
                    { "scale", (double)s.Width / Math.Max(1, s.Region.Width) },
                    { "changed_rect", s.ChangedRect },
                    { "captured", capturedAt }
                };
                if (isPriv)
                {
                    meta["region"] = new[] { (double)s.Region.Left, s.Region.Top, s.Region.Width, s.Region.Height };
                    meta["windows"] = s.WindowCount;
                }
                await SendEnvelopeAsync("media.frame.meta", meta);

                if (isPriv && _boundTarget.HasValue)
                {
                    await PublishElementTableAsync(_boundTarget.Value, fseq, s.Region, s.Width, s.Height);
                }
            }
            catch { }
            finally
            {
                Interlocked.Exchange(ref _capturingFlag, 0);
            }
        }

        private async Task PublishElementTableAsync(TargetBinding target, uint frameSeq, Rectangle region, int frameW, int frameH)
        {
            bool trunc;
            var items = _uia.ReadElements(target, region, frameW, frameH, out trunc);
            string sig = frameW + "x" + frameH + ":" + string.Join("|", items.Select(i => i.Role + ":" + i.Title + ":" + i.X + "," + i.Y + "," + i.W + "," + i.H + ":" + i.Value));
            if (sig == _lastTableSig && _lastTableId != null)
            {
                await SendEnvelopeAsync("ax.elements", new Dictionary<string, object>
                {
                    { "table", _lastTableId },
                    { "frame_seq", frameSeq },
                    { "frame", new[] { frameW, frameH } },
                    { "unchanged", true }
                });
                return;
            }

            string tid = "t" + (++_tableSerial);
            _tables[tid] = items;
            if (_tables.Count > 12)
            {
                string firstKey = _tables.Keys.OrderBy(k => k.Length).ThenBy(k => k).FirstOrDefault();
                List<AxItem> rem;
                if (firstKey != null) _tables.TryRemove(firstKey, out rem);
            }
            _lastTableSig = sig;
            _lastTableId = tid;

            var wireEls = items.Select(ToWireElement).ToList();
            var payload = new Dictionary<string, object>
            {
                { "table", tid },
                { "frame_seq", frameSeq },
                { "frame", new[] { frameW, frameH } },
                { "elements", wireEls }
            };
            if (trunc) payload["truncated"] = true;
            await SendEnvelopeAsync("ax.elements", payload);
        }

        private async Task AnswerAxQueryAsync(string queryId)
        {
            var map = _latestMap;
            if (map == null)
            {
                await SendEnvelopeAsync("ax.result", new Dictionary<string, object>
                {
                    { "query_id", queryId }, { "elements", new object[0] }
                });
                return;
            }
            bool trunc;
            TargetBinding? target = CaptureScopeMode == CaptureMode.App ? _boundTarget : null;
            var items = _uia.ReadElements(target, map.Item1, map.Item2, map.Item3, out trunc);
            string appName = Win32Native.FrontmostAppName(target);
            await SendEnvelopeAsync("ax.result", new Dictionary<string, object>
            {
                { "query_id", queryId },
                { "app", appName },
                { "elements", items.Select(ToWireElement).ToList() },
                { "frame", new[] { map.Item2, map.Item3 } }
            });
        }

        private static Dictionary<string, object> ToWireElement(AxItem i)
        {
            var d = new Dictionary<string, object>
            {
                { "role", i.Role }, { "x", i.X }, { "y", i.Y }, { "w", i.W }, { "h", i.H }
            };
            if (i.N > 0) d["n"] = i.N;
            if (!string.IsNullOrEmpty(i.Title)) d["title"] = i.Title;
            if (!string.IsNullOrEmpty(i.Label)) d["label"] = i.Label;
            if (!string.IsNullOrEmpty(i.Id)) d["id"] = i.Id;
            if (i.Value != null) d["value"] = i.Value;
            if (!i.Enabled) d["enabled"] = false;
            if (!string.IsNullOrEmpty(i.Help)) d["help"] = i.Help;
            if (!string.IsNullOrEmpty(i.Ancestor)) d["ancestor"] = i.Ancestor;
            if (!string.IsNullOrEmpty(i.Dialog)) d["dialog"] = i.Dialog;
            return d;
        }

        private async void StateTick()
        {
            if (_stopped || _ws == null || _ws.State != WebSocketState.Open || BlankFramesOnly) return;
            try
            {
                Point pt = Win32Native.SafeCursorPosition();
                TargetBinding? target = CaptureScopeMode == CaptureMode.App ? _boundTarget : null;
                string front = Win32Native.FrontmostAppName(target);

                var state = new Dictionary<string, object>
                {
                    { "held", Executor.HeldItems },
                    { "frontmost_app", front },
                    { "pointer", new Dictionary<string, object> { { "x", pt.X }, { "y", pt.Y } } },
                    { "drive_consent", DriveConsent }
                };

                string fRole, fTitle, fDialog;
                if (_uia.ReadFocusedElement(target, out fRole, out fTitle, out fDialog))
                {
                    var focus = new Dictionary<string, object> { { "role", fRole }, { "title", fTitle ?? "" } };
                    if (!string.IsNullOrEmpty(fDialog)) focus["context"] = fDialog;
                    state["ax_focus"] = focus;
                }
                await SendEnvelopeAsync("client.state", state);
            }
            catch { }
        }

        public Point FrameToScreen(double fx, double fy, uint frameSeq)
        {
            Tuple<Rectangle, int, int, uint> map;
            if (!_frameMaps.TryGetValue(frameSeq, out map)) map = _latestMap;
            if (map == null) return new Point((int)Math.Round(fx), (int)Math.Round(fy));
            Rectangle reg = map.Item1;
            int fw = Math.Max(1, map.Item2);
            int fh = Math.Max(1, map.Item3);
            int sx = reg.Left + (int)Math.Round((fx + 0.5) * reg.Width / fw);
            int sy = reg.Top + (int)Math.Round((fy + 0.5) * reg.Height / fh);
            return new Point(sx, sy);
        }

        public Rectangle FrameRectToScreen(double fx, double fy, double fw, double fh, uint frameSeq)
        {
            Tuple<Rectangle, int, int, uint> map;
            if (!_frameMaps.TryGetValue(frameSeq, out map)) map = _latestMap;
            if (map == null) return new Rectangle((int)fx, (int)fy, (int)fw, (int)fh);
            Rectangle reg = map.Item1;
            double scaleX = (double)reg.Width / Math.Max(1, map.Item2);
            double scaleY = (double)reg.Height / Math.Max(1, map.Item3);
            return new Rectangle(
                reg.Left + (int)Math.Round(fx * scaleX),
                reg.Top + (int)Math.Round(fy * scaleY),
                Math.Max(1, (int)Math.Round(fw * scaleX)),
                Math.Max(1, (int)Math.Round(fh * scaleY)));
        }

        private async Task ExecuteCommandsBatchAsync(System.Collections.ArrayList cmdsRaw)
        {
            _busy = true;
            var results = new List<Dictionary<string, object>>();
            try
            {
                foreach (object item in cmdsRaw)
                {
                    var cmd = item as Dictionary<string, object>;
                    if (cmd == null) continue;
                    string cmdId = cmd.ContainsKey("cmd_id") ? Convert.ToString(cmd["cmd_id"]) : "";
                    string line = cmd.ContainsKey("line") ? Convert.ToString(cmd["line"]) : "";
                    string cmdModeStr = cmd.ContainsKey("mode") ? Convert.ToString(cmd["mode"]) : Mode.ToWire();
                    InputMode cmdMode = ModeExt.ParseMode(cmdModeStr);
                    uint fseq = cmd.ContainsKey("frame_seq") ? Convert.ToUInt32(cmd["frame_seq"]) : _frameSeq;

                    if (_stopped)
                    {
                        results.Add(MakeCmdResult(cmdId, false, "bad_command: stopped by the user", null));
                        if (OnCommandDone != null) OnCommandDone(cmdId, line, false, "stopped");
                        continue;
                    }

                    string via, err;
                    var observed = ExecuteSingleLine(cmd, line, cmdMode, fseq, out via, out err);
                    bool ok = err == null;
                    results.Add(MakeCmdResult(cmdId, ok, err, observed));
                    if (OnCommandDone != null) OnCommandDone(cmdId, line, ok, via ?? "");
                }
            }
            finally
            {
                _busy = false;
            }

            if (results.Count > 0)
            {
                await SendEnvelopeAsync("computer.command.results", new Dictionary<string, object> { { "results", results } });
            }
        }

        private Dictionary<string, object> MakeCmdResult(string cmdId, bool ok, string error, Dictionary<string, object> observed)
        {
            var r = new Dictionary<string, object>
            {
                { "cmd_id", cmdId },
                { "ok", ok },
                { "at", Now() }
            };
            if (!string.IsNullOrEmpty(error)) r["error"] = error;
            if (observed != null) r["observed"] = observed;
            return r;
        }

        private Dictionary<string, object> ExecuteSingleLine(Dictionary<string, object> wireCmd, string rawLine, InputMode execMode, uint frameSeq, out string via, out string error)
        {
            via = "noop";
            error = null;
            string clean = (rawLine ?? "").Trim();
            if (string.IsNullOrEmpty(clean)) return new Dictionary<string, object> { { "via", "noop" } };

            string verb = clean.Split(new[] { ' ', '\t' }, 2)[0].ToLowerInvariant();
            string rest = clean.Length > verb.Length ? clean.Substring(verb.Length).Trim() : "";
            if (verb == "ink" && !string.IsNullOrEmpty(rest))
            {
                verb = rest.Split(new[] { ' ', '\t' }, 2)[0].ToLowerInvariant();
                rest = rest.Length > verb.Length ? rest.Substring(verb.Length).Trim() : "";
            }

            // Non-acting / overlay / draw commands
            if (verb == "say" || verb == "done" || verb == "note" || verb == "task" || verb == "inspect")
            {
                return new Dictionary<string, object> { { "via", "noop" } };
            }
            if (verb == "wait")
            {
                int ms;
                if (int.TryParse(rest, out ms) && ms > 0) Thread.Sleep(Math.Min(10000, ms));
                return new Dictionary<string, object> { { "via", "noop" } };
            }
            if (verb == "clear")
            {
                via = "overlay";
                if (OnClearDrawings != null) OnClearDrawings();
                return new Dictionary<string, object> { { "via", "overlay" } };
            }
            if (verb == "point")
            {
                via = "overlay";
                Point pt = ResolvePointOrElement(wireCmd, rest, frameSeq, out error);
                if (error != null) return null;
                string label = ExtractQuoted(rest) ?? "";
                if (OnGuidePoint != null) OnGuidePoint(pt, label);
                return new Dictionary<string, object> { { "via", "overlay" } };
            }
            if (DrawCommandSpec.IsDrawVerb(verb))
            {
                via = "overlay";
                Rectangle? elRect = ResolveElementScreenRect(wireCmd);
                var spec = DrawCommandSpec.Parse(verb, rest, frameSeq, this, elRect);
                if (spec != null && OnDrawCommand != null) OnDrawCommand(spec, elRect);
                return new Dictionary<string, object> { { "via", "overlay" } };
            }

            // Guide mode strictly refuses every acting command!
            if (Mode == InputMode.Guide || execMode == InputMode.Guide)
            {
                error = "bad_command: Guide mode explains, points and draws; it never clicks or types";
                return null;
            }

            bool isDry = Mode == InputMode.DryRun || execMode == InputMode.DryRun;

            // `open "target"`
            if (verb == "open")
            {
                string target = Unquote(rest);
                if (isDry)
                {
                    via = "dry-run";
                    return new Dictionary<string, object> { { "via", "dry-run" }, { "planned", new[] { "open " + target } } };
                }
                if (OpenTargetOnWindows(target, out error))
                {
                    via = "pid-events";
                    return new Dictionary<string, object> { { "via", "pid-events" } };
                }
                return null;
            }

            // Element commands: `press #N`, `click #N`, `type #N "text"`, `focus #N`
            if (rest.StartsWith("#") || verb == "focus")
            {
                AxItem axEl;
                if (!LookupElement(wireCmd, out axEl, out error)) return null;
                Point elCenter = new Point(axEl.ScreenRect.Left + axEl.ScreenRect.Width / 2, axEl.ScreenRect.Top + axEl.ScreenRect.Height / 2);
                if (!BlankFramesOnly && OnActionTargetFlight != null) OnActionTargetFlight(elCenter);

                if (isDry)
                {
                    via = "dry-run";
                    return new Dictionary<string, object> { { "via", "dry-run" }, { "planned", new[] { "ax " + verb + " #" + axEl.N } } };
                }
                string normVerb = verb == "click" ? "press" : verb;
                string txt = normVerb == "type" ? ExtractQuoted(rest) : null;
                via = _uia.ActOnElement(axEl, normVerb, txt, Mode == InputMode.Background, out error);
                if (error != null) return null;
                return new Dictionary<string, object> { { "via", via } };
            }

            // Coordinate / Keyboard commands
            var nums = ParseLeadingNumbers(rest);
            if ((verb == "move" || verb == "click" || verb == "double" || verb == "scroll" || verb == "drag") && nums.Count >= 2)
            {
                Point screenPt = FrameToScreen(nums[0], nums[1], frameSeq);
                if (!BlankFramesOnly && OnActionTargetFlight != null) OnActionTargetFlight(screenPt);

                if (isDry)
                {
                    via = "dry-run";
                    return new Dictionary<string, object> { { "via", "dry-run" }, { "planned", new[] { verb + " " + screenPt.X + " " + screenPt.Y } } };
                }

                if (Mode == InputMode.Background)
                {
                    TargetBinding? priv = CaptureScopeMode == CaptureMode.App ? _boundTarget : null;
                    if (verb == "move") { via = "pid-events"; return new Dictionary<string, object> { { "via", via } }; }
                    if (verb == "click" || verb == "double")
                    {
                        string btn = rest.Contains("right") ? "right" : rest.Contains("middle") ? "middle" : "left";
                        int count = verb == "double" ? 2 : rest.Contains("x3") ? 3 : rest.Contains("x2") ? 2 : 1;
                        if (!Executor.BackgroundClick(screenPt.X, screenPt.Y, btn, count, priv, out error)) return null;
                        via = "pid-events";
                        return new Dictionary<string, object> { { "via", via } };
                    }
                    if (verb == "scroll" && nums.Count >= 4)
                    {
                        if (!Executor.BackgroundScroll(screenPt.X, screenPt.Y, (int)nums[2], (int)nums[3], priv, out error)) return null;
                        via = "pid-events";
                        return new Dictionary<string, object> { { "via", via } };
                    }
                    error = "bad_command: drag requires Drive mode on Windows";
                    return null;
                }
                else if (Mode == InputMode.Drive)
                {
                    if (!DriveConsent) { error = "Drive mode requires Allow Drive mode in Settings"; return null; }
                    if (verb == "move")
                    {
                        if (!Executor.DriveMove(screenPt.X, screenPt.Y, out error)) return null;
                    }
                    else if (verb == "click" || verb == "double")
                    {
                        string btn = rest.Contains("right") ? "right" : rest.Contains("middle") ? "middle" : "left";
                        int count = verb == "double" ? 2 : rest.Contains("x3") ? 3 : rest.Contains("x2") ? 2 : 1;
                        if (!Executor.DriveClick(screenPt.X, screenPt.Y, btn, count, out error)) return null;
                    }
                    else if (verb == "drag" && nums.Count >= 4)
                    {
                        Point endPt = FrameToScreen(nums[2], nums[3], frameSeq);
                        if (!Executor.DriveDrag(screenPt.X, screenPt.Y, endPt.X, endPt.Y, out error)) return null;
                    }
                    else if (verb == "scroll" && nums.Count >= 4)
                    {
                        if (!Executor.DriveScroll(screenPt.X, screenPt.Y, (int)nums[2], (int)nums[3], out error)) return null;
                    }
                    via = "hid-events";
                    return new Dictionary<string, object> { { "via", via } };
                }
            }

            if (verb == "type")
            {
                string text = Unquote(rest);
                if (isDry)
                {
                    via = "dry-run";
                    return new Dictionary<string, object> { { "via", "dry-run" }, { "planned", new[] { "type" } } };
                }
                if (Mode == InputMode.Background)
                {
                    TargetBinding? priv = CaptureScopeMode == CaptureMode.App ? _boundTarget : null;
                    if (!Executor.BackgroundType(text, priv, out error)) return null;
                    via = "pid-events";
                    return new Dictionary<string, object> { { "via", via } };
                }
                if (Mode == InputMode.Drive)
                {
                    if (!DriveConsent) { error = "Drive mode requires consent"; return null; }
                    if (!Executor.DriveType(text, () => _stopped, out error)) return null;
                    via = "hid-events";
                    return new Dictionary<string, object> { { "via", via } };
                }
            }

            if (verb == "press")
            {
                string[] keys = rest.Replace(" ", "").Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
                if (isDry)
                {
                    via = "dry-run";
                    return new Dictionary<string, object> { { "via", "dry-run" }, { "planned", new[] { "press " + string.Join("+", keys) } } };
                }
                if (Mode == InputMode.Background)
                {
                    TargetBinding? priv = CaptureScopeMode == CaptureMode.App ? _boundTarget : null;
                    if (!Executor.BackgroundPress(keys, priv, out error)) return null;
                    via = "pid-events";
                    return new Dictionary<string, object> { { "via", via } };
                }
                if (Mode == InputMode.Drive)
                {
                    if (!DriveConsent) { error = "Drive mode requires consent"; return null; }
                    if (!Executor.DrivePress(keys, out error)) return null;
                    via = "hid-events";
                    return new Dictionary<string, object> { { "via", via } };
                }
            }

            if (verb == "hold" || verb == "release")
            {
                if (isDry)
                {
                    via = "dry-run";
                    return new Dictionary<string, object> { { "via", "dry-run" }, { "planned", new[] { clean } } };
                }
                if (Mode != InputMode.Drive || !DriveConsent)
                {
                    if (verb == "release" && rest.Equals("all", StringComparison.OrdinalIgnoreCase))
                    {
                        var rel = Executor.ReleaseAll();
                        via = "hid-events";
                        return new Dictionary<string, object> { { "via", via }, { "released", rel } };
                    }
                    error = "hold/release requires Drive mode";
                    return null;
                }
                var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                bool isMouse = parts.Length > 0 && parts[0].Equals("mouse", StringComparison.OrdinalIgnoreCase);
                string btn = parts.Length > 1 ? parts[1].ToLowerInvariant() : "left";
                string key = parts.Length > 0 ? parts[0] : "";
                bool ok = verb == "hold"
                    ? Executor.DriveHold(key, isMouse, btn, out error)
                    : Executor.DriveRelease(key, isMouse, out error);
                if (!ok) return null;
                via = "hid-events";
                return new Dictionary<string, object> { { "via", via } };
            }

            return new Dictionary<string, object> { { "via", "noop" } };
        }

        private bool OpenTargetOnWindows(string rawTarget, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(rawTarget)) { error = "bad_command: empty open target"; return false; }
            string t = rawTarget.Trim();

            if (CaptureScopeMode == CaptureMode.App && !string.IsNullOrWhiteSpace(TargetAppName))
            {
                string want = Path.GetFileNameWithoutExtension(t);
                string bound = Path.GetFileNameWithoutExtension(TargetAppName);
                if (!string.Equals(want, bound, StringComparison.OrdinalIgnoreCase))
                {
                    error = "off_target_app";
                    return false;
                }
            }

            try
            {
                // Known folders
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "home", home },
                    { "downloads", Path.Combine(home, "Downloads") },
                    { "the downloads folder", Path.Combine(home, "Downloads") },
                    { "desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) },
                    { "documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) },
                    { "pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) },
                    { "music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) },
                    { "videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) }
                };
                string folderPath;
                if (folders.TryGetValue(t, out folderPath) && Directory.Exists(folderPath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folderPath + "\"") { UseShellExecute = true });
                    return true;
                }

                // URL or mailto
                if (t.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    t.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo(t) { UseShellExecute = true });
                    return true;
                }
                if (Regex.IsMatch(t, @"^[a-zA-Z0-9.-]+\.(com|org|net|io|ai|dev|edu|gov)(/.*)?$", RegexOptions.IgnoreCase))
                {
                    Process.Start(new ProcessStartInfo("https://" + t) { UseShellExecute = true });
                    return true;
                }

                // Common app aliases on Windows (including macOS names users might say like Safari/Finder/Notes)
                var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "notepad", "notepad.exe" },
                    { "notes", "notepad.exe" },
                    { "calculator", "calc.exe" },
                    { "finder", "explorer.exe" },
                    { "explorer", "explorer.exe" },
                    { "file explorer", "explorer.exe" },
                    { "safari", "msedge.exe" },
                    { "edge", "msedge.exe" },
                    { "microsoft edge", "msedge.exe" },
                    { "chrome", "chrome.exe" },
                    { "paint", "mspaint.exe" },
                    { "cmd", "cmd.exe" },
                    { "powershell", "powershell.exe" },
                    { "settings", "ms-settings:" }
                };
                string mapped;
                if (aliases.TryGetValue(t.TrimEnd('.'), out mapped))
                {
                    Process.Start(new ProcessStartInfo(mapped) { UseShellExecute = true });
                    return true;
                }

                Process.Start(new ProcessStartInfo(t) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                error = "bad_command: could not open \"" + t + "\" (" + ex.Message + ")";
                return false;
            }
        }

        private bool LookupElement(Dictionary<string, object> wireCmd, out AxItem found, out string error)
        {
            found = default(AxItem);
            error = "stale_target";
            if (!wireCmd.ContainsKey("element") || !(wireCmd["element"] is Dictionary<string, object>)) return false;
            var er = (Dictionary<string, object>)wireCmd["element"];
            string tbl = er.ContainsKey("table") ? Convert.ToString(er["table"]) : "";
            int n = er.ContainsKey("n") ? Convert.ToInt32(er["n"]) : 0;
            List<AxItem> list;
            if (!_tables.TryGetValue(tbl, out list)) return false;
            int idx = list.FindIndex(x => x.N == n);
            if (idx < 0) return false;
            found = list[idx];
            error = null;
            return true;
        }

        private Rectangle? ResolveElementScreenRect(Dictionary<string, object> wireCmd)
        {
            AxItem it; string err;
            if (LookupElement(wireCmd, out it, out err)) return it.ScreenRect;
            return null;
        }

        private Point ResolvePointOrElement(Dictionary<string, object> wireCmd, string rest, uint frameSeq, out string error)
        {
            error = null;
            if (rest.StartsWith("#"))
            {
                AxItem it;
                if (!LookupElement(wireCmd, out it, out error)) return Point.Empty;
                return new Point(it.ScreenRect.Left + it.ScreenRect.Width / 2, it.ScreenRect.Top + it.ScreenRect.Height / 2);
            }
            var nums = ParseLeadingNumbers(rest);
            if (nums.Count < 2) { error = "point needs X Y"; return Point.Empty; }
            return FrameToScreen(nums[0], nums[1], frameSeq);
        }

        private static List<double> ParseLeadingNumbers(string rest)
        {
            var outNums = new List<double>();
            foreach (Match m in Regex.Matches(rest ?? "", @"^-?\d+(?:\.\d+)?|(?<=[\s,])(-?\d+(?:\.\d+)?)"))
            {
                double v;
                if (double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    outNums.Add(v);
                else break;
            }
            return outNums;
        }

        private static string Unquote(string s)
        {
            string t = (s ?? "").Trim();
            if (t.StartsWith(":")) t = t.Substring(1).Trim();
            if (t.Length >= 2 && ((t[0] == '"' && t[t.Length - 1] == '"') || (t[0] == '\'' && t[t.Length - 1] == '\'')))
            {
                return t.Substring(1, t.Length - 2).Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\"", "\"").Replace("\\\\", "\\");
            }
            return t;
        }

        private static string ExtractQuoted(string s)
        {
            var m = Regex.Match(s ?? "", "\"((?:\\\\.|[^\"])*)\"|'((?:\\\\.|[^'])*)'");
            if (!m.Success) return null;
            return Unquote(m.Value);
        }

        // Outgoing actions from UI
        public async Task SendTextAsync(string text, bool replay = false, bool spoken = false)
        {
            _stopped = false;
            var d = new Dictionary<string, object> { { "text", text } };
            if (replay) d["replay"] = true;
            if (spoken) d["spoken"] = true;
            await SendEnvelopeAsync("input.text.append", d);
        }

        public void BeginTalk()
        {
            _stopped = false;
            lock (_talkAudioBuffer)
            {
                _talkAudioBuffer.SetLength(0);
                _keepingTalkAudio = true;
            }
        }

        public async Task SendAudioChunkAsync(byte[] pcm, uint seq)
        {
            lock (_talkAudioBuffer)
            {
                if (_keepingTalkAudio && _talkAudioBuffer.Length + pcm.Length <= 24000 * 2 * 120)
                    _talkAudioBuffer.Write(pcm, 0, pcm.Length);
            }
            await SendMediaFrameAsync(2, Now(), seq, pcm);
        }

        public async Task EndTalkAsync()
        {
            lock (_talkAudioBuffer) { _keepingTalkAudio = false; }
            Point pt = Win32Native.SafeCursorPosition();
            await SendEnvelopeAsync("input.audio.end", new Dictionary<string, object>
            {
                { "pointer", new Dictionary<string, object> { { "x", pt.X }, { "y", pt.Y } } }
            });
        }

        public async Task ReplyConfirmAsync(string confirmId, bool approved)
        {
            await SendEnvelopeAsync("confirm.reply", new Dictionary<string, object>
            {
                { "confirm_id", confirmId },
                { "approved", approved }
            });
        }

        public async Task SetMemoryAsync(string text)
        {
            string clipped = (text ?? "");
            if (clipped.Length > 2000) clipped = clipped.Substring(0, 2000);
            await SendEnvelopeAsync("memory.set", new Dictionary<string, object> { { "text", clipped } });
        }

        public async Task InsertAnswerAsync(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            _stopped = false;
            string clean = Regex.Replace(text.Trim(), @"\s+", " ");
            if (clean.Length > 2000) clean = clean.Substring(0, 2000);
            await SendEnvelopeAsync("answer.insert", new Dictionary<string, object> { { "text", clean } });
        }

        public async Task StartLiveAsync(string providerSpec, bool speak)
        {
            _stopped = false;
            SpeakLive = speak;
            await SendEnvelopeAsync("live.start", new Dictionary<string, object>
            {
                { "provider", providerSpec },
                { "speak", speak }
            });
        }

        public async Task StopLiveAsync()
        {
            await SendEnvelopeAsync("live.stop", new Dictionary<string, object>());
        }

        public async Task SendDrawEventAsync(string kind, List<string> ids, bool byUser)
        {
            var d = new Dictionary<string, object>
            {
                { "kind", kind },
                { "by", byUser ? "user" : "client" }
            };
            if (ids != null && ids.Count > 0) d["ids"] = ids.Take(32).ToList();
            await SendEnvelopeAsync("draw.event", d);
        }

        public async Task TriggerNackAsync(string scope)
        {
            if (scope == "escape") _stopped = true;
            _planning = false;
            var released = Executor.ReleaseAll();
            await SendEnvelopeAsync("computer.input.nack", new Dictionary<string, object>
            {
                { "scope", scope },
                { "cmd_ids", new string[0] },
                { "released", released }
            });
        }

        public void Close()
        {
            _stopped = true;
            if (_captureTimer != null) { _captureTimer.Dispose(); _captureTimer = null; }
            if (_stateTimer != null) { _stateTimer.Dispose(); _stateTimer = null; }
            Executor.ReleaseAll();
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { if (_ws != null) _ws.Dispose(); } catch { }
            _ws = null;
        }

        public void Dispose() { Close(); }
    }

    ///Parsed drawing specification for the DrawOverlay layer (box, highlight, circle, ellipse, arrow, line, step, label, card, text, answer).
    public sealed class DrawCommandSpec
    {
        public string Id;
        public string Shape;
        public Rectangle ScreenRect;
        public Point StartPoint;
        public Point EndPoint;
        public Point Anchor;
        public int StepNumber = 1;
        public string Text;
        public string ColorSpec;
        public bool Keep;
        public int Width = 3;
        public double CreatedAt;
        public double Duration = 6.0;

        private static readonly HashSet<string> Verbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "box", "rect", "rectangle", "highlight", "circle", "ellipse", "oval",
            "line", "arrow", "stroke", "pen", "marker", "highlighter",
            "step", "badge", "label", "card", "callout", "text", "erase", "eraser", "answer"
        };

        public static bool IsDrawVerb(string v) { return Verbs.Contains(v ?? ""); }

        public static DrawCommandSpec Parse(string rawVerb, string rest, uint frameSeq, WindowsClientSession session, Rectangle? elRect)
        {
            string verb = rawVerb.ToLowerInvariant();
            if (verb == "rect" || verb == "rectangle") verb = "box";
            if (verb == "oval") verb = "ellipse";
            if (verb == "badge") verb = "step";
            if (verb == "callout") verb = "card";
            if (verb == "highlighter") verb = "marker";
            if (verb == "eraser") verb = "erase";

            var spec = new DrawCommandSpec
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 10),
                Shape = verb,
                CreatedAt = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency
            };

            // Extract @id, keep, color=...
            var idMatch = Regex.Match(rest ?? "", @"@([A-Za-z0-9_-]{1,24})");
            if (idMatch.Success) spec.Id = idMatch.Groups[1].Value;
            if (Regex.IsMatch(rest ?? "", @"\bkeep\b", RegexOptions.IgnoreCase) || verb == "answer") spec.Keep = true;
            var colMatch = Regex.Match(rest ?? "", @"\bcolou?r=([#A-Za-z0-9]+)", RegexOptions.IgnoreCase);
            if (colMatch.Success) spec.ColorSpec = colMatch.Groups[1].Value;

            // Quoted text
            var qMatch = Regex.Match(rest ?? "", "\"((?:\\\\.|[^\"])*)\"|'((?:\\\\.|[^'])*)'");
            if (qMatch.Success)
            {
                string rawQ = qMatch.Value;
                spec.Text = rawQ.Substring(1, rawQ.Length - 2).Replace("\\n", "\n").Replace("\\\"", "\"");
            }
            else if (verb == "answer" && !string.IsNullOrWhiteSpace(rest))
            {
                spec.Text = rest.Trim().TrimStart(':').Trim();
            }

            var nums = new List<double>();
            string withoutQuotes = qMatch.Success ? rest.Remove(qMatch.Index, qMatch.Length) : (rest ?? "");
            foreach (Match nm in Regex.Matches(withoutQuotes, @"(?<![#@A-Za-z0-9_])-?\d+(?:\.\d+)?"))
            {
                double v;
                if (double.TryParse(nm.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    nums.Add(v);
            }

            if (elRect.HasValue)
            {
                var er = elRect.Value;
                spec.ScreenRect = Rectangle.Inflate(er, 4, 4);
                spec.Anchor = new Point(er.Right + 12, er.Top);
                spec.StartPoint = new Point(er.Left - 72, er.Top - 42);
                spec.EndPoint = new Point(er.Left - 4, er.Top + er.Height / 2);
                if (verb == "step" && nums.Count >= 1) spec.StepNumber = Math.Max(1, Math.Min(99, (int)nums[0]));
                return spec;
            }

            if ((verb == "box" || verb == "highlight" || verb == "ellipse" || verb == "erase") && nums.Count >= 4)
            {
                spec.ScreenRect = session.FrameRectToScreen(nums[0], nums[1], nums[2], nums[3], frameSeq);
                spec.Anchor = new Point(spec.ScreenRect.Right + 10, spec.ScreenRect.Top);
            }
            else if (verb == "circle" && nums.Count >= 3)
            {
                Point c = session.FrameToScreen(nums[0], nums[1], frameSeq);
                int r = Math.Max(6, (int)Math.Round(nums[2]));
                spec.ScreenRect = new Rectangle(c.X - r, c.Y - r, r * 2, r * 2);
                spec.Anchor = new Point(c.X + r + 10, c.Y);
            }
            else if ((verb == "arrow" || verb == "line" || verb == "stroke" || verb == "pen" || verb == "marker") && nums.Count >= 4)
            {
                spec.StartPoint = session.FrameToScreen(nums[0], nums[1], frameSeq);
                spec.EndPoint = verb == "pen" || verb == "marker"
                    ? session.FrameToScreen(nums[0] + nums[2], nums[1] + nums[3], frameSeq)
                    : session.FrameToScreen(nums[2], nums[3], frameSeq);
                int minX = Math.Min(spec.StartPoint.X, spec.EndPoint.X);
                int minY = Math.Min(spec.StartPoint.Y, spec.EndPoint.Y);
                spec.ScreenRect = new Rectangle(minX, minY, Math.Abs(spec.EndPoint.X - spec.StartPoint.X) + 4, Math.Abs(spec.EndPoint.Y - spec.StartPoint.Y) + 4);
                spec.Anchor = spec.StartPoint;
            }
            else if (verb == "step" && nums.Count >= 3)
            {
                spec.StepNumber = Math.Max(1, Math.Min(99, (int)nums[0]));
                spec.Anchor = session.FrameToScreen(nums[1], nums[2], frameSeq);
                spec.ScreenRect = new Rectangle(spec.Anchor.X - 14, spec.Anchor.Y - 14, 28, 28);
            }
            else if (nums.Count >= 2)
            {
                spec.Anchor = session.FrameToScreen(nums[0], nums[1], frameSeq);
                spec.ScreenRect = new Rectangle(spec.Anchor.X - 14, spec.Anchor.Y - 14, 28, 28);
            }
            else
            {
                Point cur = Win32Native.SafeCursorPosition();
                var primary = Win32Native.GetDisplays()[0];
                spec.Anchor = new Point(primary.X + primary.Width - 410, primary.Y + 48);
                spec.ScreenRect = new Rectangle(spec.Anchor.X, spec.Anchor.Y, 380, 140);
            }
            return spec;
        }
    }

    /// Central AppState persisted to `%LOCALAPPDATA%\Freefall\settings.json`, history in `history.json`,
    /// memory in `%USERPROFILE%\.freefall\memory.json`, app notes in `%USERPROFILE%\.freefall\app-notes.json`,
    /// readiness in `%LOCALAPPDATA%\Freefall\readiness.json`.
    public sealed class FreefallAppState : INotifyPropertyChanged, IDisposable
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(string prop)
        {
            var h = PropertyChanged;
            if (h != null) DispatchUi(() => h(this, new PropertyChangedEventArgs(prop)));
        }

        public readonly Dispatcher UiDispatcher;
        public readonly BrainProcessManager Brain = new BrainProcessManager();
        public readonly WindowsAudioEngine Audio = new WindowsAudioEngine();
        public readonly GlobalInputMonitor Hooks = new GlobalInputMonitor();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

        public WindowsClientSession Session { get; private set; }
        public OverlayModel Buddy { get; private set; }

        // Persisted settings
        private InputMode _mode = InputMode.Background;
        private string _brainUrl = FreefallRules.DefaultBrainUrl;
        private string _provider = "Demo";
        private string _model = "demo";
        private bool _driveConsent = false;
        private bool _confirmRisky = true;
        private int _countdown = 3;
        private bool _showBuddy = true;
        private bool _followCursor = true;
        private double _speed = 0.5;
        private bool _letModelSeeFreefall = false;
        private bool _drawingOn = true;
        private bool _drawingsVisible = true;
        private string _cursorSpeed = "normal";
        private bool _onboarded = false;
        private CaptureMode _captureMode = CaptureMode.Screen;
        private string _privateApp = "";
        private HashSet<string> _acceptedRecipients = null;
        private bool _autoStartBrain = true;
        private bool _updateDaily = false;
        private bool _voiceLocal = false;
        private string _voiceLanguage = "";
        private string _speechModel = "";
        private string _liveProvider = "gemini-live:gemini-live-1";
        private bool _voiceOn = false;
        private string _voiceEngine = "system";
        private string _voiceName = "";
        private double _voiceRate = 0.5;
        private string _pointerTolerance = "standard";
        private bool _memoryEnabled = true;
        private string _microphoneUid = "";
        private string _talkShortcutDisplay = "Ctrl+Space";
        private string _openShortcutDisplay = "Ctrl+Shift+Space";

        // Live runtime fields
        private ConnectionState _status = ConnectionState.Off;
        private string _brainNote;
        private BuddyState _label = BuddyState.Idle;
        private string _draft = "";
        private bool _listening;
        private bool _live;
        private string _liveDetail;
        private string _answer;
        private string _answerNote;
        private bool _answerIsProblem;
        private uint _audioSeq;
        private bool _brainReportsVoiceLocal;
        private List<string> _brainReportsSpecs = new List<string>();

        public List<TaskRecord> Tasks = new List<TaskRecord>();
        public List<MemoryEntry> MemoryEntries = new List<MemoryEntry>();

        public Action ShowDisclosureWindow;
        public Action RerunOnboardingWindow;

        public string SettingsDir { get; private set; }
        public string HomeFreefallDir { get; private set; }

        public FreefallAppState(Dispatcher dispatcher, string isolatedDir = null)
        {
            UiDispatcher = dispatcher ?? Dispatcher.CurrentDispatcher;
            SettingsDir = isolatedDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Freefall");
            HomeFreefallDir = isolatedDir != null
                ? Path.Combine(isolatedDir, "dot-freefall")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".freefall");
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory(HomeFreefallDir);

            Buddy = new OverlayModel(this);
            LoadSettings();
            LoadHistory();
            LoadMemory();
            AutoPickFirstWorkingModelIfFresh();

            Audio.OnPcmChunk += (pcm, level) =>
            {
                Buddy.SetMicLevel(level);
                var s = Session;
                if (s != null && (_listening || _live))
                {
                    uint seq = ++_audioSeq;
                    s.SendAudioChunkAsync(pcm, seq);
                }
            };

            Hooks.IsAgentBusyForTakeover = () =>
            {
                var eff = EffectiveMode;
                if (eff == InputMode.Background || eff == InputMode.Guide) return false;
                var s = Session;
                return s != null && s.IsAgentBusy;
            };
            Hooks.OnKillSwitch += () => DispatchUi(StopEverything);
            Hooks.OnSingleEscape += () => DispatchUi(() =>
            {
                Audio.StopSpeaking();
                Buddy.ClearAllDrawings(byUser: true);
            });
            Hooks.OnUserTakeover += () => DispatchUi(() =>
            {
                var s = Session;
                if (s != null) s.TriggerNackAsync("user-input");
                Buddy.SetState(BuddyState.Paused, "Paused (you took over)");
            });
            Hooks.OnTalkDown += () => DispatchUi(StartListening);
            Hooks.OnTalkUp += () => DispatchUi(StopListening);
        }

        public void DispatchUi(Action a)
        {
            if (UiDispatcher.CheckAccess()) a();
            else UiDispatcher.BeginInvoke(a);
        }

        #region Properties

        public InputMode Mode
        {
            get { return _mode; }
            set
            {
                if (_mode == value) return;
                _mode = value;
                SaveSettings();
                Notify("Mode"); Notify("EffectiveModeNote");
                if (Session != null) Connect();
            }
        }

        public InputMode EffectiveMode
        {
            get { return FreefallRules.EffectiveMode(_mode, _provider, _driveConsent); }
        }

        public string EffectiveModeNote
        {
            get
            {
                if (FreefallRules.GetProvider(_provider).Scripted && _mode != InputMode.Guide)
                    return "The Demo model always runs as a dry run (or Guide): it plans and clicks nothing.";
                return _mode.Note();
            }
        }

        public string BrainUrl
        {
            get { return _brainUrl; }
            set { _brainUrl = value ?? FreefallRules.DefaultBrainUrl; SaveSettings(); Notify("BrainUrl"); }
        }

        public string Provider
        {
            get { return _provider; }
            set
            {
                if (_provider == value) return;
                _provider = value;
                _model = FreefallRules.GetProvider(value).DefaultModel;
                SaveSettings();
                Notify("Provider"); Notify("Model"); Notify("EffectiveModeNote"); Notify("SendingText"); Notify("DisclosureText");
            }
        }

        public string Model
        {
            get { return _model; }
            set { _model = value ?? ""; SaveSettings(); Notify("Model"); Notify("SendingText"); Notify("DisclosureText"); }
        }

        public bool DriveConsent
        {
            get { return _driveConsent; }
            set
            {
                _driveConsent = value;
                if (!value && _mode == InputMode.Drive) _mode = InputMode.Background;
                SaveSettings();
                Notify("DriveConsent"); Notify("Mode");
                if (Session != null) Connect();
            }
        }

        public bool ConfirmRisky
        {
            get { return _confirmRisky; }
            set { _confirmRisky = value; SaveSettings(); Notify("ConfirmRisky"); if (Session != null) Connect(); }
        }

        public int Countdown
        {
            get { return _countdown; }
            set
            {
                _countdown = Math.Max(1, Math.Min(10, value));
                if (Session != null) Session.ConfirmCountdown = _countdown;
                SaveSettings();
                Notify("Countdown");
            }
        }

        public bool ShowBuddy
        {
            get { return _showBuddy; }
            set { _showBuddy = value; Buddy.Visible = value; SaveSettings(); Notify("ShowBuddy"); }
        }

        public bool FollowCursor
        {
            get { return _followCursor; }
            set { _followCursor = value; Buddy.FollowPointer = value; SaveSettings(); Notify("FollowCursor"); }
        }

        public double Speed
        {
            get { return _speed; }
            set { _speed = value; SaveSettings(); Notify("Speed"); }
        }

        public bool LetModelSeeFreefall
        {
            get { return _letModelSeeFreefall; }
            set { _letModelSeeFreefall = value; SaveSettings(); Notify("LetModelSeeFreefall"); if (OnCaptureAffinityChanged != null) OnCaptureAffinityChanged(); }
        }

        public Action OnCaptureAffinityChanged;

        public bool DrawingOn
        {
            get { return _drawingOn; }
            set { _drawingOn = value; if (!value) Buddy.ClearAllDrawings(false); SaveSettings(); Notify("DrawingOn"); }
        }

        public bool DrawingsVisible
        {
            get { return _drawingsVisible; }
            set { _drawingsVisible = value; SaveSettings(); Notify("DrawingsVisible"); if (OnCaptureAffinityChanged != null) OnCaptureAffinityChanged(); }
        }

        public string CursorSpeed
        {
            get { return _cursorSpeed; }
            set { _cursorSpeed = value ?? "normal"; Buddy.SpeedFactor = _cursorSpeed == "slow" ? 0.65 : _cursorSpeed == "fast" ? 1.6 : 1.0; SaveSettings(); Notify("CursorSpeed"); }
        }

        public bool Onboarded
        {
            get { return _onboarded; }
            set { _onboarded = value; SaveSettings(); Notify("Onboarded"); }
        }

        public CaptureMode CaptureScope
        {
            get { return _captureMode; }
            set { _captureMode = value; SaveSettings(); Notify("CaptureScope"); Notify("SendingText"); if (Session != null) Connect(); }
        }

        public string PrivateApp
        {
            get { return _privateApp; }
            set { _privateApp = value ?? ""; SaveSettings(); Notify("PrivateApp"); Notify("SendingText"); if (Session != null && _captureMode == CaptureMode.App) Connect(); }
        }

        public bool AutoStartBrain
        {
            get { return _autoStartBrain; }
            set { _autoStartBrain = value; SaveSettings(); Notify("AutoStartBrain"); }
        }

        public bool UpdateDaily
        {
            get { return _updateDaily; }
            set { _updateDaily = value; SaveSettings(); Notify("UpdateDaily"); }
        }

        public bool VoiceLocal
        {
            get { return _voiceLocal; }
            set
            {
                _voiceLocal = value;
                if (value && _live) SetLive(false);
                SaveSettings();
                Notify("VoiceLocal"); Notify("SendingText"); Notify("DisclosureText");
                ApplyBrainSettingsChanged();
            }
        }

        public string VoiceLanguage
        {
            get { return _voiceLanguage; }
            set { _voiceLanguage = value ?? ""; SaveSettings(); Notify("VoiceLanguage"); ApplyBrainSettingsChanged(); }
        }

        public string SpeechModel
        {
            get { return _speechModel; }
            set
            {
                _speechModel = value ?? "";
                if (!string.IsNullOrEmpty(_speechModel) && _live) SetLive(false);
                SaveSettings();
                Notify("SpeechModel"); Notify("SendingText"); Notify("DisclosureText");
                ApplyBrainSettingsChanged();
            }
        }

        public bool VoiceOn
        {
            get { return _voiceOn; }
            set { _voiceOn = value; if (!value) Audio.StopSpeaking(); if (Session != null) Session.SpeakLive = value; SaveSettings(); Notify("VoiceOn"); }
        }

        public string VoiceEngine
        {
            get { return _voiceEngine; }
            set { _voiceEngine = value ?? "system"; SaveSettings(); Notify("VoiceEngine"); }
        }

        public string VoiceName
        {
            get { return _voiceName; }
            set { _voiceName = value ?? ""; SaveSettings(); Notify("VoiceName"); }
        }

        public double VoiceRate
        {
            get { return _voiceRate; }
            set { _voiceRate = value; SaveSettings(); Notify("VoiceRate"); }
        }

        public string PointerTolerance
        {
            get { return _pointerTolerance; }
            set { _pointerTolerance = value ?? "standard"; Hooks.AssistiveTolerance = _pointerTolerance == "assistive"; SaveSettings(); Notify("PointerTolerance"); }
        }

        public bool MemoryEnabled
        {
            get { return _memoryEnabled; }
            set { _memoryEnabled = value; SaveSettings(); Notify("MemoryEnabled"); SendMemoryToSession(); }
        }

        public string MicrophoneUid
        {
            get { return _microphoneUid; }
            set { _microphoneUid = value ?? ""; SaveSettings(); Notify("MicrophoneUid"); }
        }

        public string TalkShortcutDisplay { get { return _talkShortcutDisplay; } }
        public string OpenShortcutDisplay { get { return _openShortcutDisplay; } }

        public ConnectionState Status
        {
            get { return _status; }
            set { _status = value; Notify("Status"); Notify("StatusWord"); Notify("SendingText"); Notify("TrayTitleText"); }
        }

        public string BrainNote
        {
            get { return _brainNote; }
            set { _brainNote = value; Notify("BrainNote"); }
        }

        public BuddyState Label
        {
            get { return _label; }
            set { _label = value; Notify("Label"); Notify("StatusWord"); Notify("SendingText"); Notify("TrayTitleText"); }
        }

        public string Draft
        {
            get { return _draft; }
            set { _draft = value ?? ""; Notify("Draft"); }
        }

        public bool Listening
        {
            get { return _listening; }
            set { _listening = value; Notify("Listening"); Notify("StatusWord"); Notify("TrayTitleText"); }
        }

        public bool Live
        {
            get { return _live; }
        }

        public string LiveDetail
        {
            get { return _liveDetail; }
            set { _liveDetail = value; Notify("LiveDetail"); }
        }

        public string Answer
        {
            get { return _answer; }
            set { _answer = value; Notify("Answer"); }
        }

        public string AnswerNote
        {
            get { return _answerNote; }
            set { _answerNote = value; Notify("AnswerNote"); }
        }

        public bool AnswerIsProblem
        {
            get { return _answerIsProblem; }
            set { _answerIsProblem = value; Notify("AnswerIsProblem"); }
        }

        public bool IsActiveWork
        {
            get { return _listening || _live || _label == BuddyState.Thinking || _label == BuddyState.Working || _label == BuddyState.Waiting; }
        }

        public string StatusWord
        {
            get
            {
                if (_status == ConnectionState.Off) return "Not connected";
                if (_status == ConnectionState.Connecting) return "Connecting";
                if (_status == ConnectionState.Unreachable) return "Not reachable";
                if (_listening) return "Listening";
                switch (_label)
                {
                    case BuddyState.Thinking: return "Thinking";
                    case BuddyState.Working: return "Working";
                    case BuddyState.Waiting: return "Waiting for you";
                    case BuddyState.Paused: return "Paused";
                    default: return "Ready";
                }
            }
        }

        public List<string> CurrentRecipients
        {
            get
            {
                bool voiceKept = _brainReportsVoiceLocal || _voiceLocal || !string.IsNullOrEmpty(_speechModel);
                return FreefallRules.ComputeRecipients(_provider, _model, _liveProvider, _live, CredentialVault.Has("OPENAI_API_KEY"), voiceKept, _brainReportsSpecs);
            }
        }

        public bool DisclosureAccepted
        {
            get
            {
                if (_acceptedRecipients == null) return false;
                return CurrentRecipients.All(r => _acceptedRecipients.Contains(r));
            }
        }

        public string DisclosureText
        {
            get
            {
                bool voiceKept = _brainReportsVoiceLocal || _voiceLocal || !string.IsNullOrEmpty(_speechModel);
                return FreefallRules.FirstRunDisclosure(CurrentRecipients, voiceKept, _memoryEnabled);
            }
        }

        public string SendingText
        {
            get
            {
                bool voiceKept = _brainReportsVoiceLocal || _voiceLocal || !string.IsNullOrEmpty(_speechModel);
                return FreefallRules.IndicatorText(_captureMode, _privateApp, CurrentRecipients, IsActiveWork, voiceKept);
            }
        }

        public string TrayTitleText
        {
            get { return FreefallRules.TrayTitle(_captureMode, _privateApp, CurrentRecipients, IsActiveWork); }
        }

        public TaskRecord ActiveTask
        {
            get { return Tasks.FirstOrDefault(t => t.State == "active"); }
        }

        public List<TaskRecord> RecentTasks
        {
            get { return Tasks.Where(t => t.State != "active").Take(3).ToList(); }
        }

        #endregion

        #region Persistence

        private string SettingsFilePath { get { return Path.Combine(SettingsDir, "settings.json"); } }
        private string HistoryFilePath { get { return Path.Combine(SettingsDir, "history.json"); } }
        private string ReadinessFilePath { get { return Path.Combine(SettingsDir, "readiness.json"); } }
        private string MemoryFilePath { get { return Path.Combine(HomeFreefallDir, "memory.json"); } }
        public string AppNotesFilePath { get { return Path.Combine(HomeFreefallDir, "app-notes.json"); } }

        private void AutoPickFirstWorkingModelIfFresh()
        {
            if (File.Exists(SettingsFilePath)) return;
            foreach (var p in FreefallRules.Providers)
            {
                if (p.KeyAccount != null && CredentialVault.Has(p.KeyAccount))
                {
                    _provider = p.Name;
                    _model = p.DefaultModel;
                    return;
                }
            }
            _provider = "Demo";
            _model = "demo";
        }

        public void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsFilePath)) return;
                var d = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(SettingsFilePath));
                if (d == null) return;
                if (d.ContainsKey("mode")) _mode = ModeExt.ParseMode(Convert.ToString(d["mode"]));
                if (d.ContainsKey("brainURL")) _brainUrl = Convert.ToString(d["brainURL"]);
                if (d.ContainsKey("provider")) _provider = Convert.ToString(d["provider"]);
                if (d.ContainsKey("model")) _model = Convert.ToString(d["model"]);
                if (d.ContainsKey("driveConsent")) _driveConsent = Convert.ToBoolean(d["driveConsent"]);
                if (d.ContainsKey("confirmRisky")) _confirmRisky = Convert.ToBoolean(d["confirmRisky"]);
                if (d.ContainsKey("countdown")) _countdown = Math.Max(1, Math.Min(10, Convert.ToInt32(d["countdown"])));
                if (d.ContainsKey("showBuddy")) _showBuddy = Convert.ToBoolean(d["showBuddy"]);
                if (d.ContainsKey("followCursor")) _followCursor = Convert.ToBoolean(d["followCursor"]);
                if (d.ContainsKey("speed")) _speed = Convert.ToDouble(d["speed"]);
                if (d.ContainsKey("seeFreefall")) _letModelSeeFreefall = Convert.ToBoolean(d["seeFreefall"]);
                if (d.ContainsKey("drawingOn")) _drawingOn = Convert.ToBoolean(d["drawingOn"]);
                if (d.ContainsKey("drawingsVisible")) _drawingsVisible = Convert.ToBoolean(d["drawingsVisible"]);
                if (d.ContainsKey("cursorSpeed")) _cursorSpeed = Convert.ToString(d["cursorSpeed"]);
                if (d.ContainsKey("onboarded")) _onboarded = Convert.ToBoolean(d["onboarded"]);
                if (d.ContainsKey("captureMode")) _captureMode = Convert.ToString(d["captureMode"]) == "app" ? CaptureMode.App : CaptureMode.Screen;
                if (d.ContainsKey("privateApp")) _privateApp = Convert.ToString(d["privateApp"]);
                if (d.ContainsKey("autoStartBrain")) _autoStartBrain = Convert.ToBoolean(d["autoStartBrain"]);
                if (d.ContainsKey("updateDaily")) _updateDaily = Convert.ToBoolean(d["updateDaily"]);
                if (d.ContainsKey("voiceLocal")) _voiceLocal = Convert.ToBoolean(d["voiceLocal"]);
                if (d.ContainsKey("voiceLanguage")) _voiceLanguage = Convert.ToString(d["voiceLanguage"]);
                if (d.ContainsKey("speechModel")) _speechModel = Convert.ToString(d["speechModel"]);
                if (d.ContainsKey("voiceOn")) _voiceOn = Convert.ToBoolean(d["voiceOn"]);
                if (d.ContainsKey("voiceEngine")) _voiceEngine = Convert.ToString(d["voiceEngine"]);
                if (d.ContainsKey("voiceName")) _voiceName = Convert.ToString(d["voiceName"]);
                if (d.ContainsKey("voiceRate")) _voiceRate = Convert.ToDouble(d["voiceRate"]);
                if (d.ContainsKey("pointerTolerance")) _pointerTolerance = Convert.ToString(d["pointerTolerance"]);
                if (d.ContainsKey("memoryEnabled")) _memoryEnabled = Convert.ToBoolean(d["memoryEnabled"]);
                if (d.ContainsKey("microphoneUid")) _microphoneUid = Convert.ToString(d["microphoneUid"]);
                if (d.ContainsKey("disclosureRecipients") && d["disclosureRecipients"] is System.Collections.ArrayList)
                {
                    _acceptedRecipients = new HashSet<string>(StringComparer.Ordinal);
                    foreach (object r in (System.Collections.ArrayList)d["disclosureRecipients"])
                        _acceptedRecipients.Add(Convert.ToString(r));
                }
                Buddy.Visible = _showBuddy;
                Buddy.FollowPointer = _followCursor;
                Hooks.AssistiveTolerance = _pointerTolerance == "assistive";
            }
            catch { }
        }

        public void SaveSettings()
        {
            try
            {
                var d = new Dictionary<string, object>
                {
                    { "mode", _mode.ToWire() },
                    { "brainURL", _brainUrl },
                    { "provider", _provider },
                    { "model", _model },
                    { "driveConsent", _driveConsent },
                    { "confirmRisky", _confirmRisky },
                    { "countdown", _countdown },
                    { "showBuddy", _showBuddy },
                    { "followCursor", _followCursor },
                    { "speed", _speed },
                    { "seeFreefall", _letModelSeeFreefall },
                    { "drawingOn", _drawingOn },
                    { "drawingsVisible", _drawingsVisible },
                    { "cursorSpeed", _cursorSpeed },
                    { "onboarded", _onboarded },
                    { "captureMode", _captureMode == CaptureMode.App ? "app" : "screen" },
                    { "privateApp", _privateApp },
                    { "autoStartBrain", _autoStartBrain },
                    { "updateDaily", _updateDaily },
                    { "voiceLocal", _voiceLocal },
                    { "voiceLanguage", _voiceLanguage },
                    { "speechModel", _speechModel },
                    { "voiceOn", _voiceOn },
                    { "voiceEngine", _voiceEngine },
                    { "voiceName", _voiceName },
                    { "voiceRate", _voiceRate },
                    { "pointerTolerance", _pointerTolerance },
                    { "memoryEnabled", _memoryEnabled },
                    { "microphoneUid", _microphoneUid }
                };
                if (_acceptedRecipients != null) d["disclosureRecipients"] = _acceptedRecipients.OrderBy(x => x).ToList();
                File.WriteAllText(SettingsFilePath, _json.Serialize(d));
                WriteReadiness();
            }
            catch { }
        }

        public void WriteReadiness()
        {
            try
            {
                var p = FreefallRules.GetProvider(_provider);
                string keyState = p.KeyAccount == null ? "not-needed" : (CredentialVault.Has(p.KeyAccount) ? "saved" : "missing");
                var problems = new List<string>();
                if (keyState == "missing") problems.Add("Missing API key " + p.KeyAccount + " for " + p.Name);
                var status = new Dictionary<string, object>
                {
                    { "checked_at", DateTime.UtcNow.ToString("o") },
                    { "platform", "windows" },
                    { "provider", _provider },
                    { "model", _model },
                    { "model_key", keyState },
                    { "screen_capture", true },
                    { "accessibility_uia", true },
                    { "microphone_devices", WindowsAudioEngine.ListMicrophones().Count },
                    { "problems", problems }
                };
                File.WriteAllText(ReadinessFilePath, _json.Serialize(status));
            }
            catch { }
        }

        public void AcceptDisclosure()
        {
            if (_acceptedRecipients == null) _acceptedRecipients = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in CurrentRecipients) _acceptedRecipients.Add(r);
            SaveSettings();
            Notify("DisclosureAccepted");
            Connect();
        }

        public void LoadHistory()
        {
            Tasks.Clear();
            try
            {
                if (!File.Exists(HistoryFilePath)) return;
                var arr = _json.Deserialize<System.Collections.ArrayList>(File.ReadAllText(HistoryFilePath));
                if (arr == null) return;
                foreach (Dictionary<string, object> item in arr)
                {
                    var tr = new TaskRecord
                    {
                        Id = item.ContainsKey("id") ? Convert.ToString(item["id"]) : Guid.NewGuid().ToString("N"),
                        Run = item.ContainsKey("run") ? Convert.ToString(item["run"]) : "",
                        Title = item.ContainsKey("title") ? Convert.ToString(item["title"]) : "",
                        State = item.ContainsKey("state") ? Convert.ToString(item["state"]) : "done",
                        Mode = item.ContainsKey("mode") ? Convert.ToString(item["mode"]) : "dry-run",
                        Started = item.ContainsKey("started") ? DateTime.Parse(Convert.ToString(item["started"])).ToUniversalTime() : DateTime.UtcNow
                    };
                    if (item.ContainsKey("ended") && item["ended"] != null)
                        tr.Ended = DateTime.Parse(Convert.ToString(item["ended"])).ToUniversalTime();
                    if (item.ContainsKey("steps") && item["steps"] is System.Collections.ArrayList)
                    {
                        foreach (Dictionary<string, object> s in (System.Collections.ArrayList)item["steps"])
                        {
                            tr.Steps.Add(new StepRecord
                            {
                                Id = s.ContainsKey("id") ? Convert.ToString(s["id"]) : "",
                                Line = s.ContainsKey("line") ? Convert.ToString(s["line"]) : "",
                                Text = s.ContainsKey("text") ? Convert.ToString(s["text"]) : "",
                                Status = s.ContainsKey("status") ? Convert.ToString(s["status"]) : "done",
                                Ok = !s.ContainsKey("ok") || Convert.ToBoolean(s["ok"]),
                                See = s.ContainsKey("see") && s["see"] != null ? (double?)Convert.ToDouble(s["see"]) : null,
                                Send = s.ContainsKey("send") && s["send"] != null ? (double?)Convert.ToDouble(s["send"]) : null,
                                Think = s.ContainsKey("think") && s["think"] != null ? (double?)Convert.ToDouble(s["think"]) : null,
                                Act = s.ContainsKey("act") && s["act"] != null ? (double?)Convert.ToDouble(s["act"]) : null,
                                App = s.ContainsKey("app") && s["app"] != null ? (double?)Convert.ToDouble(s["app"]) : null,
                                Check = s.ContainsKey("check") && s["check"] != null ? (double?)Convert.ToDouble(s["check"]) : null
                            });
                        }
                    }
                    Tasks.Add(tr);
                }
            }
            catch { }
        }

        public void SaveHistory()
        {
            try
            {
                var list = Tasks.Take(200).Select(t => new Dictionary<string, object>
                {
                    { "id", t.Id },
                    { "run", t.Run },
                    { "title", t.Title },
                    { "state", t.State },
                    { "mode", t.Mode },
                    { "started", t.Started.ToString("o") },
                    { "ended", t.Ended.HasValue ? t.Ended.Value.ToString("o") : null },
                    { "notes", t.Notes },
                    { "steps", t.Steps.Select(s => new Dictionary<string, object>
                        {
                            { "id", s.Id }, { "line", s.Line }, { "text", s.Text }, { "status", s.Status }, { "ok", s.Ok },
                            { "see", s.See }, { "send", s.Send }, { "think", s.Think }, { "act", s.Act }, { "app", s.App }, { "check", s.Check }
                        }).ToList()
                    }
                }).ToList();
                File.WriteAllText(HistoryFilePath, _json.Serialize(list));
            }
            catch { }
        }

        public void LoadMemory()
        {
            MemoryEntries.Clear();
            try
            {
                if (!File.Exists(MemoryFilePath)) return;
                var d = _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(MemoryFilePath));
                if (d == null) return;
                foreach (var kind in new[] { "preferences", "tasks" })
                {
                    if (d.ContainsKey(kind) && d[kind] is System.Collections.ArrayList)
                    {
                        foreach (object item in (System.Collections.ArrayList)d[kind])
                        {
                            var row = item as Dictionary<string, object>;
                            if (row != null && row.ContainsKey("text"))
                            {
                                MemoryEntries.Add(new MemoryEntry
                                {
                                    Kind = kind == "preferences" ? "preference" : "task",
                                    Text = Convert.ToString(row["text"]),
                                    At = row.ContainsKey("at") ? Convert.ToString(row["at"]) : DateTime.UtcNow.ToString("o")
                                });
                            }
                        }
                    }
                }
            }
            catch { }
        }

        public void RecordMemoryTask(string title)
        {
            if (!_memoryEnabled || string.IsNullOrWhiteSpace(title)) return;
            string t = title.Trim();
            bool isPref = t.StartsWith("remember ", StringComparison.OrdinalIgnoreCase) || t.StartsWith("always ", StringComparison.OrdinalIgnoreCase);
            MemoryEntries.RemoveAll(e => string.Equals(e.Text, t, StringComparison.OrdinalIgnoreCase));
            MemoryEntries.Insert(0, new MemoryEntry { Kind = isPref ? "preference" : "task", Text = t, At = DateTime.UtcNow.ToString("o") });
            if (MemoryEntries.Count > 25) MemoryEntries.RemoveRange(25, MemoryEntries.Count - 25);
            SaveMemory();
            SendMemoryToSession();
        }

        public void ClearMemory()
        {
            MemoryEntries.Clear();
            try { if (File.Exists(MemoryFilePath)) File.Delete(MemoryFilePath); } catch { }
            SendMemoryToSession();
            Notify("MemoryEntries");
        }

        private void SaveMemory()
        {
            try
            {
                var d = new Dictionary<string, object>
                {
                    { "preferences", MemoryEntries.Where(e => e.Kind == "preference").Take(10).Select(e => new Dictionary<string, object> { { "text", e.Text }, { "at", e.At } }).ToList() },
                    { "tasks", MemoryEntries.Where(e => e.Kind == "task").Take(15).Select(e => new Dictionary<string, object> { { "text", e.Text }, { "at", e.At } }).ToList() }
                };
                File.WriteAllText(MemoryFilePath, _json.Serialize(d));
            }
            catch { }
        }

        public bool IsLaunchAtLoginEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    return key != null && key.GetValue("Freefall") != null;
                }
            }
            catch { return false; }
        }

        public void SetLaunchAtLogin(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enabled) key.SetValue("Freefall", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                    else key.DeleteValue("Freefall", false);
                }
            }
            catch { }
        }

        #endregion

        #region Session & Brain Management

        private readonly Queue<Tuple<string, bool>> _pendingRequests = new Queue<Tuple<string, bool>>();

        public void ApplyBrainSettingsChanged()
        {
            SaveSettings();
            if (Brain.IsRunning)
            {
                Brain.Stop();
                if (_onboarded) Connect();
            }
            else if (Session != null)
            {
                Connect();
            }
        }

        public void Connect(bool firstLookBlank = false)
        {
            if (Session != null)
            {
                Session.Close();
                Session = null;
            }

            if (!firstLookBlank && !DisclosureAccepted)
            {
                Status = ConnectionState.Off;
                if (ShowDisclosureWindow != null) ShowDisclosureWindow();
                return;
            }

            Uri uri;
            if (!Uri.TryCreate(_brainUrl.Trim(), UriKind.Absolute, out uri) || (uri.Scheme != "ws" && uri.Scheme != "wss"))
            {
                Status = ConnectionState.Unreachable;
                BrainNote = "Enter a valid ws:// or wss:// address in Settings > Brain.";
                return;
            }

            Status = ConnectionState.Connecting;
            BrainNote = "Starting the brain...";

            bool isLocal = uri.Host == "127.0.0.1" || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || uri.Host == "::1";
            string spec = firstLookBlank ? "fake:demo" : FreefallRules.BuildSpec(_provider, _model);

            Task.Run(async () =>
            {
                string ownerToken = null;
                Uri connectUri = uri;

                if (_autoStartBrain && isLocal)
                {
                    var extra = new List<string>();
                    if (!string.IsNullOrEmpty(_speechModel)) { extra.Add("--stt"); extra.Add(_speechModel); }
                    else if (_voiceLocal) { extra.Add("--stt"); extra.Add("whisper-local"); }
                    if (!string.IsNullOrEmpty(_voiceLanguage)) { extra.Add("--stt-language"); extra.Add(_voiceLanguage); }

                    var accounts = new List<string> { "OPENAI_API_KEY", "GEMINI_API_KEY" };
                    var prov = FreefallRules.GetProvider(_provider);
                    if (prov.KeyAccount != null && !accounts.Contains(prov.KeyAccount)) accounts.Add(prov.KeyAccount);
                    var keys = firstLookBlank ? new Dictionary<string, string>() : CredentialVault.KeysFor(accounts);

                    int actualPort;
                    string err;
                    if (!Brain.EnsureStarted("127.0.0.1", uri.Port > 0 ? uri.Port : 8765, spec, extra, keys, out actualPort, out err))
                    {
                        DispatchUi(() =>
                        {
                            Status = ConnectionState.Unreachable;
                            BrainNote = err;
                        });
                        return;
                    }
                    ownerToken = Brain.OwnerToken;
                    connectUri = new Uri(string.Format("ws://127.0.0.1:{0}/v1/session", actualPort));
                }

                var s = new WindowsClientSession
                {
                    BrainUri = connectUri,
                    Mode = firstLookBlank ? InputMode.DryRun : EffectiveMode,
                    DriveConsent = _driveConsent,
                    OwnerToken = ownerToken,
                    CaptureScopeMode = _captureMode,
                    TargetAppName = _captureMode == CaptureMode.App ? _privateApp : null,
                    Confirmations = _confirmRisky,
                    ConfirmCountdown = _countdown,
                    BlankFramesOnly = firstLookBlank,
                    DrawingsVisible = _drawingsVisible,
                    SpeakLive = _voiceOn && !firstLookBlank
                };

                WireSessionCallbacks(s);
                DispatchUi(() => { Session = s; });
                await s.ConnectAsync();
            });
        }

        private void WireSessionCallbacks(WindowsClientSession s)
        {
            s.OnSessionCreated = created => DispatchUi(() =>
            {
                if (Session != s) return;
                Status = ConnectionState.Connected;
                BrainNote = null;
                _brainReportsVoiceLocal = created.ContainsKey("voice_local") && Convert.ToBoolean(created["voice_local"]);
                var specs = new List<string>();
                if (created.ContainsKey("provider") && created["provider"] != null) specs.Add(Convert.ToString(created["provider"]));
                if (created.ContainsKey("decider") && created["decider"] != null) specs.Add(Convert.ToString(created["decider"]));
                if (!_brainReportsVoiceLocal && created.ContainsKey("stt") && created["stt"] != null) specs.Add(Convert.ToString(created["stt"]));
                _brainReportsSpecs = specs;
                Notify("SendingText"); Notify("TrayTitleText");
                SendMemoryToSession();

                while (_pendingRequests.Count > 0)
                {
                    var req = _pendingRequests.Dequeue();
                    s.SendTextAsync(req.Item1, replay: req.Item2);
                }
            });

            s.OnDisconnected = why => DispatchUi(() =>
            {
                if (Session != s) return;
                Status = ConnectionState.Unreachable;
                BrainNote = why;
                Buddy.SetState(BuddyState.Idle, "");
            });

            s.OnLabelUpdated = (lbl, detail) => DispatchUi(() =>
            {
                BuddyState bs = BuddyState.Idle;
                switch (lbl)
                {
                    case "Listening": bs = _listening || _live ? BuddyState.Listening : BuddyState.Idle; break;
                    case "Thinking": bs = BuddyState.Thinking; break;
                    case "Working": bs = BuddyState.Working; break;
                    case "Paused": bs = BuddyState.Paused; break;
                    case "Waiting for you": bs = BuddyState.Waiting; break;
                }
                Label = bs;
                Buddy.SetState(bs, detail ?? (bs == BuddyState.Idle ? "" : lbl));
            });

            s.OnTaskUpdated = d => DispatchUi(() =>
            {
                string tid = d.ContainsKey("task_id") ? Convert.ToString(d["task_id"]) : "1";
                string st = d.ContainsKey("state") ? Convert.ToString(d["state"]) : "active";
                string title = d.ContainsKey("title") ? Convert.ToString(d["title"]) : "";
                string origin = d.ContainsKey("origin") ? Convert.ToString(d["origin"]) : "user";
                string runKey = (s.SessionId ?? "s") + "/" + tid;

                var existing = Tasks.FirstOrDefault(t => t.Run == runKey);
                if (existing != null)
                {
                    existing.State = st;
                    existing.Title = title;
                    if (st == "done" || st == "stopped") existing.Ended = existing.Ended ?? DateTime.UtcNow;
                }
                else
                {
                    var tr = new TaskRecord
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Run = runKey,
                        Title = title,
                        State = st,
                        Started = DateTime.UtcNow,
                        Ended = (st == "done" || st == "stopped") ? (DateTime?)DateTime.UtcNow : null,
                        Mode = s.Mode.ToWire()
                    };
                    Tasks.Insert(0, tr);
                    if (origin == "user") RecordMemoryTask(title);
                }

                if (st == "done") Buddy.SetState(BuddyState.Done, "Done");
                SaveHistory();
                Notify("ActiveTask"); Notify("RecentTasks"); Notify("Tasks");
            });

            s.OnCommandDone = (cmdId, line, ok, via) => DispatchUi(() =>
            {
                var act = ActiveTask ?? Tasks.FirstOrDefault();
                if (act != null)
                {
                    var step = act.Steps.FirstOrDefault(st => st.Id == cmdId);
                    if (step == null)
                    {
                        step = new StepRecord { Id = cmdId };
                        act.Steps.Add(step);
                    }
                    step.Line = line;
                    step.Text = FreefallRules.HumanizeCommandLine(line);
                    step.Ok = ok;
                    step.Via = via;
                    step.Status = ok ? "done" : "failed";
                    SaveHistory();
                    Notify("ActiveTask"); Notify("Tasks");
                }
            });

            s.OnClockReport = d => DispatchUi(() =>
            {
                string cid = d.ContainsKey("cmd_id") ? Convert.ToString(d["cmd_id"]) : "";
                foreach (var t in Tasks.Take(5))
                {
                    var st = t.Steps.FirstOrDefault(x => x.Id == cid);
                    if (st != null)
                    {
                        if (d.ContainsKey("obs") && d["obs"] != null) st.See = Convert.ToDouble(d["obs"]);
                        if (d.ContainsKey("net") && d["net"] != null) st.Send = Convert.ToDouble(d["net"]);
                        if (d.ContainsKey("inf") && d["inf"] != null) st.Think = Convert.ToDouble(d["inf"]);
                        if (d.ContainsKey("disp") && d["disp"] != null) st.Act = Convert.ToDouble(d["disp"]);
                        if (d.ContainsKey("app") && d["app"] != null) st.App = Convert.ToDouble(d["app"]);
                        if (d.ContainsKey("fb") && d["fb"] != null) st.Check = Convert.ToDouble(d["fb"]);
                        SaveHistory();
                        Notify("ActiveTask"); Notify("Tasks");
                        break;
                    }
                }
            });

            s.OnSay = txt => DispatchUi(() =>
            {
                Answer = txt;
                AnswerIsProblem = false;
                AnswerNote = null;
                Buddy.ShowSpeechBubble(txt, isTranscript: false);
                if (_voiceOn && !s.BlankFramesOnly)
                    Audio.SpeakText(txt, _voiceName, _voiceRate);
            });

            s.OnError = (code, msg, _) => DispatchUi(() =>
            {
                Answer = msg;
                AnswerIsProblem = true;
                AnswerNote = code;
                Buddy.ShowError(msg);
            });

            s.OnSafetyPreview = (cmdId, pt, withdrawn) => DispatchUi(() =>
            {
                if (withdrawn) Buddy.CancelPreview();
                else if (pt.HasValue && !s.BlankFramesOnly) Buddy.PreviewTo(pt.Value);
            });

            s.OnConfirmRequest = (cid, summary, cd) => DispatchUi(() =>
            {
                Buddy.RequestConfirm(cid, summary, cd, approved =>
                {
                    s.ReplyConfirmAsync(cid, approved);
                });
            });

            s.OnActionTargetFlight = pt => DispatchUi(() =>
            {
                Buddy.FlyTo(pt);
            });

            s.OnGuidePoint = (pt, lbl) => DispatchUi(() =>
            {
                Buddy.PointAt(pt, lbl);
            });

            s.OnDrawCommand = (spec, _) => DispatchUi(() =>
            {
                if (_drawingOn) Buddy.AddDrawing(spec);
            });

            s.OnClearDrawings = () => DispatchUi(() => Buddy.ClearAllDrawings(false));

            s.OnLiveVoiceAudio = pcm => Audio.PlayLiveVoicePcm(pcm);

            s.OnLiveState = (on, prov, err) => DispatchUi(() =>
            {
                _live = on;
                if (!on) Audio.StopMicrophone();
                LiveDetail = !string.IsNullOrEmpty(err) ? err : (on ? "Listening and watching" : null);
                if (!string.IsNullOrEmpty(err)) Buddy.ShowError(err);
                Notify("Live"); Notify("SendingText"); Notify("TrayTitleText");
            });

            s.OnLiveTranscript = (role, txt) => DispatchUi(() =>
            {
                if (!string.IsNullOrWhiteSpace(txt))
                    Buddy.ShowSpeechBubble(txt, isTranscript: role == "user");
            });
        }

        public void Ask(string text, bool replay = false)
        {
            string q = (text ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return;
            Draft = "";
            Answer = null;

            if (Session != null && Status == ConnectionState.Connected)
            {
                Session.SendTextAsync(q, replay: replay);
            }
            else
            {
                _pendingRequests.Enqueue(Tuple.Create(q, replay));
                Connect();
            }
        }

        public void StartListening()
        {
            if (_listening || _live) return;
            Audio.StopSpeaking();
            if (Session == null || Status != ConnectionState.Connected)
            {
                Connect();
                return;
            }
            if (!Audio.StartMicrophone(_microphoneUid))
            {
                Buddy.ShowError("No microphone available");
                Answer = "Could not open a microphone. Check Windows Sound settings or type your request.";
                AnswerIsProblem = true;
                return;
            }
            Listening = true;
            Session.BeginTalk();
            Buddy.SetState(BuddyState.Listening, "Listening");
        }

        public void StopListening()
        {
            if (!_listening) return;
            Listening = false;
            Audio.StopMicrophone();
            Buddy.SetMicLevel(0);
            if (Session != null) Session.EndTalkAsync();
        }

        public void SetLive(bool on)
        {
            if (on && (_voiceLocal || !string.IsNullOrEmpty(_speechModel)))
            {
                Answer = "Live mode streams your voice to the Live model, so it stays off while local speech-to-text is enabled in Settings > Voice.";
                AnswerIsProblem = true;
                return;
            }
            if (on)
            {
                if (Session == null || Status != ConnectionState.Connected) Connect();
                if (Session != null)
                {
                    if (!Audio.StartMicrophone(_microphoneUid))
                    {
                        Buddy.ShowError("No microphone for Live");
                        return;
                    }
                    _live = true;
                    Notify("Live");
                    Session.StartLiveAsync(_liveProvider, _voiceOn);
                }
            }
            else
            {
                _live = false;
                Audio.StopMicrophone();
                Notify("Live");
                if (Session != null) Session.StopLiveAsync();
            }
        }

        public void StopEverything()
        {
            Audio.StopSpeaking();
            if (_listening)
            {
                _listening = false;
                Audio.StopMicrophone();
                Notify("Listening");
            }
            if (_live) SetLive(false);
            if (Session != null) Session.TriggerNackAsync("escape");
            Buddy.SetState(BuddyState.Paused, "Stopped");
        }

        public void SendMemoryToSession()
        {
            if (Session == null || Status != ConnectionState.Connected) return;
            if (!_memoryEnabled || MemoryEntries.Count == 0)
            {
                Session.SetMemoryAsync("");
                return;
            }
            var sb = new StringBuilder();
            var prefs = MemoryEntries.Where(e => e.Kind == "preference").Select(e => e.Text).ToList();
            var tasks = MemoryEntries.Where(e => e.Kind == "task").Select(e => e.Text).ToList();
            if (prefs.Count > 0) sb.AppendLine("Stated preferences: " + string.Join("; ", prefs));
            if (tasks.Count > 0) sb.AppendLine("Recent tasks: " + string.Join("; ", tasks));
            Session.SetMemoryAsync(sb.ToString().Trim());
        }

        public string BuildDiagnosticReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Freefall for Windows " + FreefallRules.Version);
            sb.AppendLine("OS: " + Environment.OSVersion);
            sb.AppendLine("Status: " + Status + " (" + StatusWord + ")");
            sb.AppendLine("Provider: " + _provider + " (" + _model + ")");
            sb.AppendLine("Mode: " + _mode.ToWire() + " (Effective: " + EffectiveMode.ToWire() + ", DriveConsent: " + _driveConsent + ")");
            sb.AppendLine("Capture: " + _captureMode + (_captureMode == CaptureMode.App ? " (" + _privateApp + ")" : ""));
            sb.AppendLine("Displays: " + string.Join(", ", Win32Native.GetDisplays().Select(d => d.Id + ":" + d.Width + "x" + d.Height)));
            if (!string.IsNullOrEmpty(BrainNote)) sb.AppendLine("Brain note: " + BrainNote);
            return sb.ToString();
        }

        #endregion

        public void Dispose()
        {
            Hooks.Dispose();
            if (Session != null) { Session.Close(); Session = null; }
            Audio.Dispose();
            Brain.Dispose();
        }
    }

    /// Pure 60 Hz animation model for the Companion Drop ("The Drop"), quadratic Bezier flights, trail,
    /// breathing, error shake, ripple, speech bubble, confirmation countdown pill, and screen drawings.
    public sealed class OverlayModel
    {
        public struct TrailDot
        {
            public PointF Point;
            public float Size;
            public double Alpha;
        }

        private readonly FreefallAppState _app;
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public bool Visible = true;
        public bool FollowPointer = true;
        public double SpeedFactor = 1.0;

        public BuddyState State = BuddyState.Idle;
        public string LabelText = "";
        public double MicLevel;
        private double _rawMicLevel;

        public PointF Tip = new PointF(400, 300);
        private PointF _velocity = PointF.Empty;
        public double TiltDegrees;
        public double Scale = 1.0;
        public double Breath;
        public float ShakeOffset;
        public List<TrailDot> Trail = new List<TrailDot>();

        // Quadratic Bezier flight
        private bool _flying;
        private PointF _flightStart, _flightCtrl, _flightEnd;
        private double _flightT0, _flightDur;
        private bool _flightRipples = true;
        public bool Previewing { get; private set; }

        private double? _holdUntil;
        private double _lastAdvance;
        private double _lastStateChange;
        private double? _errorStart;
        private double? _stateResetAt;

        public PointF? RipplePoint;
        public double RippleStart;
        public double? BurstStart;

        // Bubble
        public string BubbleText;
        public bool BubbleIsTranscript;
        public double BubbleStart;

        // Confirm Pill
        public string ConfirmId;
        public string ConfirmSummary;
        public double ConfirmTotal;
        public double ConfirmStart;
        private Action<bool> _confirmCallback;

        // Drawings & Guide Ink
        public readonly List<DrawCommandSpec> Drawings = new List<DrawCommandSpec>();

        public OverlayModel(FreefallAppState app)
        {
            _app = app;
            Point p = Win32Native.SafeCursorPosition();
            Tip = new PointF(p.X + 24, p.Y + 20);
        }

        public double Now { get { return _clock.Elapsed.TotalSeconds; } }

        public void SetMicLevel(double lv) { _rawMicLevel = Math.Max(0, Math.Min(1, lv)); }

        public void SetState(BuddyState s, string text)
        {
            double t = Now;
            if (s != State) _lastStateChange = t;
            State = s;
            LabelText = text ?? "";
            _errorStart = s == BuddyState.Error ? (double?)t : null;
            if (s == BuddyState.Done) BurstStart = t;
            _stateResetAt = (s == BuddyState.Error || s == BuddyState.Done) ? (double?)(t + 4.0) : null;

            if (s != BuddyState.Waiting && ConfirmId != null)
            {
                var cb = _confirmCallback;
                ConfirmId = null; _confirmCallback = null;
                CancelPreview();
                if (cb != null) cb(false);
            }
        }

        public void ShowError(string msg)
        {
            string shortMsg = (msg ?? "Error").Trim();
            if (shortMsg.Length > 42) shortMsg = shortMsg.Substring(0, 41) + "…";
            SetState(BuddyState.Error, shortMsg);
        }

        public void ShowSpeechBubble(string text, bool isTranscript)
        {
            BubbleText = text;
            BubbleIsTranscript = isTranscript;
            BubbleStart = Now;
        }

        public void RequestConfirm(string id, string summary, double countdown, Action<bool> callback)
        {
            ConfirmId = id;
            ConfirmSummary = summary;
            ConfirmTotal = Math.Max(1.0, countdown);
            ConfirmStart = Now;
            _confirmCallback = callback;
            SetState(BuddyState.Waiting, "Waiting for you");
        }

        public void AnswerConfirm(bool approved, bool fromUserClick)
        {
            if (ConfirmId == null) return;
            // Settle guard (0.5s): prevent accidental auto-click right as pill appears
            if (approved && fromUserClick && (Now - ConfirmStart) < 0.45) return;
            var cb = _confirmCallback;
            ConfirmId = null;
            _confirmCallback = null;
            if (!approved) CancelPreview();
            SetState(approved ? BuddyState.Working : BuddyState.Idle, approved ? "Working" : "");
            if (cb != null) cb(approved);
        }

        public double ConfirmRemaining
        {
            get { return ConfirmId == null ? 0 : Math.Max(0, ConfirmTotal - (Now - ConfirmStart)); }
        }

        public void FlyTo(Point target, bool ripple = true, bool isPreview = false)
        {
            double t = Now;
            _holdUntil = null;
            Previewing = isPreview;
            _flightRipples = ripple;

            PointF s = Tip;
            PointF e = new PointF(target.X, target.Y);
            float dx = e.X - s.X, dy = e.Y - s.Y;
            double d = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
            PointF mid = new PointF((s.X + e.X) / 2f, (s.Y + e.Y) / 2f);
            float nx = (float)(-dy / d), ny = (float)(dx / d);
            if (ny > 0 || (Math.Abs(ny) < 1e-5 && nx > 0)) { nx = -nx; ny = -ny; }
            float lift = (float)Math.Min(d * 0.22, 110.0);

            _flightStart = s;
            _flightCtrl = new PointF(mid.X + nx * lift, mid.Y + ny * lift);
            _flightEnd = e;
            _flightDur = Math.Min(Math.Max(d / 900.0, 0.50), 1.15) / Math.Max(0.3, SpeedFactor);
            _flightT0 = t;
            _flying = true;
        }

        public void PreviewTo(Point target) { FlyTo(target, ripple: false, isPreview: true); }

        public void CancelPreview()
        {
            if (!Previewing) return;
            Previewing = false;
            Point p = Win32Native.SafeCursorPosition();
            FlyTo(new Point(p.X + 24, p.Y + 20), ripple: false, isPreview: false);
        }

        public void PointAt(Point target, string label)
        {
            FlyTo(target, ripple: true, isPreview: false);
            _holdUntil = Now + 6.0 + _flightDur;
            if (!string.IsNullOrWhiteSpace(label))
            {
                AddDrawing(new DrawCommandSpec
                {
                    Id = "pt_" + Guid.NewGuid().ToString("N").Substring(0, 6),
                    Shape = "label",
                    Anchor = new Point(target.X, target.Y + 14),
                    ScreenRect = new Rectangle(target.X - 14, target.Y - 14, 28, 28),
                    Text = label,
                    CreatedAt = Now,
                    Duration = 6.0
                });
            }
        }

        public void AddDrawing(DrawCommandSpec spec)
        {
            spec.CreatedAt = Now;
            if (spec.Shape == "erase")
            {
                Drawings.RemoveAll(d => d.Id == spec.Id || d.ScreenRect.IntersectsWith(spec.ScreenRect));
                return;
            }
            Drawings.RemoveAll(d => d.Id == spec.Id);
            while (Drawings.Count >= 24)
            {
                int idx = Drawings.FindIndex(d => !d.Keep);
                if (idx >= 0) Drawings.RemoveAt(idx);
                else break;
            }
            Drawings.Add(spec);
        }

        public void DismissDrawing(string id, bool byUser = true)
        {
            int removed = Drawings.RemoveAll(d => d.Id == id);
            if (removed > 0 && byUser && _app.Session != null)
                _app.Session.SendDrawEventAsync("dismissed", new List<string> { id }, true);
        }

        public void ClearAllDrawings(bool byUser)
        {
            if (Drawings.Count == 0) return;
            var ids = Drawings.Select(d => d.Id).ToList();
            Drawings.Clear();
            _holdUntil = null;
            if (byUser && _app.Session != null)
                _app.Session.SendDrawEventAsync("cleared", ids, true);
        }

        private static PointF EvalBezier(PointF a, PointF b, PointF c, double e)
        {
            double u = 1.0 - e;
            return new PointF(
                (float)(u * u * a.X + 2 * u * e * b.X + e * e * c.X),
                (float)(u * u * a.Y + 2 * u * e * b.Y + e * e * c.Y));
        }

        private static double EaseInOutCubic(double u)
        {
            return u < 0.5 ? 4 * u * u * u : 1 - Math.Pow(-2 * u + 2, 3) / 2;
        }

        public void AdvanceFrame()
        {
            double t = Now;
            double dt = _lastAdvance == 0 ? 1.0 / 60.0 : Math.Min(0.05, t - _lastAdvance);
            _lastAdvance = t;

            double tau = _rawMicLevel > MicLevel ? 0.04 : 0.18;
            MicLevel = MicLevel + (_rawMicLevel - MicLevel) * (1.0 - Math.Exp(-dt / tau));

            Point ptr = Win32Native.SafeCursorPosition();

            if (_flying)
            {
                double u = Math.Max(0, Math.Min(1, (t - _flightT0) / Math.Max(0.05, _flightDur)));
                double e = EaseInOutCubic(u);
                Tip = EvalBezier(_flightStart, _flightCtrl, _flightEnd, e);

                double tx = 2 * (1 - e) * (_flightCtrl.X - _flightStart.X) + 2 * e * (_flightEnd.X - _flightCtrl.X);
                double ty = 2 * (1 - e) * (_flightCtrl.Y - _flightStart.Y) + 2 * e * (_flightEnd.Y - _flightCtrl.Y);
                double angle = Math.Atan2(ty, tx) * 180.0 / Math.PI + 135.0;
                while (angle > 180) angle -= 360;
                while (angle < -180) angle += 360;
                double w = Math.Sin(Math.PI * u);
                TiltDegrees = Math.Max(-40, Math.Min(40, angle * w));
                Scale = 1.0 + 0.12 * w;

                Trail.Clear();
                for (int i = 1; i <= 12; i++)
                {
                    double st = t - i * 0.022;
                    if (st <= _flightT0) break;
                    double su = Math.Max(0, Math.Min(1, (st - _flightT0) / _flightDur));
                    double k = (i - 1) / 11.0;
                    Trail.Add(new TrailDot
                    {
                        Point = EvalBezier(_flightStart, _flightCtrl, _flightEnd, EaseInOutCubic(su)),
                        Size = (float)(7.0 - 6.0 * k),
                        Alpha = 0.45 * (1.0 - k)
                    });
                }

                if (u >= 1.0)
                {
                    _flying = false;
                    Trail.Clear();
                    TiltDegrees = 0;
                    Scale = 1.0;
                    if (_flightRipples) { RipplePoint = _flightEnd; RippleStart = t; }
                }
            }
            else if (FollowPointer && State != BuddyState.Working && State != BuddyState.Waiting && !(_holdUntil.HasValue && t < _holdUntil.Value))
            {
                float targetX = ptr.X + 24f;
                float targetY = ptr.Y + 20f;
                double k = 120.0, damp = 2.0 * Math.Sqrt(k) * 0.72;
                double ax = k * (targetX - Tip.X) - damp * _velocity.X;
                double ay = k * (targetY - Tip.Y) - damp * _velocity.Y;
                _velocity = new PointF((float)(_velocity.X + ax * dt), (float)(_velocity.Y + ay * dt));
                Tip = new PointF((float)(Tip.X + _velocity.X * dt), (float)(Tip.Y + _velocity.Y * dt));
                Trail.Clear();
            }

            Breath = (!_flying && t - _lastStateChange > 2.0)
                ? (1.0 - Math.Cos(2.0 * Math.PI * (t - _lastStateChange - 2.0) / 3.6)) / 2.0
                : 0.0;

            if (_errorStart.HasValue && t - _errorStart.Value < 0.4)
            {
                double p = (t - _errorStart.Value) / 0.4;
                ShakeOffset = (float)(6.0 * Math.Sin(p * 3.0 * 2.0 * Math.PI) * (1.0 - p));
            }
            else ShakeOffset = 0f;

            if (_stateResetAt.HasValue && t > _stateResetAt.Value)
            {
                _stateResetAt = null;
                SetState(BuddyState.Idle, "");
            }

            if (BubbleText != null && !BubbleIsTranscript && (t - BubbleStart) > 5.2)
                BubbleText = null;

            if (ConfirmId != null && ConfirmRemaining <= 0)
                AnswerConfirm(false, false); // Timeout means No

            if (_holdUntil.HasValue && t >= _holdUntil.Value)
            {
                _holdUntil = null;
                _velocity = PointF.Empty;
            }

            if (RipplePoint.HasValue && (t - RippleStart) > 0.6) RipplePoint = null;
            if (BurstStart.HasValue && (t - BurstStart.Value) > 0.7) BurstStart = null;

            Drawings.RemoveAll(d => !d.Keep && (t - d.CreatedAt) > d.Duration + 0.8);
        }
    }
}
