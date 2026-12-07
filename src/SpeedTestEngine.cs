using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;

namespace SpeedTestMax
{
    public enum SpeedPhase
    {
        Idle,
        Ping,
        Download,
        Upload,
        Completed,
        Cancelled,
        Error
    }

    public class SpeedTestConfig
    {
        public int Streams { get; set; }
        public int DownloadSeconds { get; set; }
        public int UploadSeconds { get; set; }
        public bool IncludeUpload { get; set; }
        public bool Unlimited { get; set; }
        public string ModeLabel { get; set; }
        public string DurationLabel { get; set; }
        public string ServerChoice { get; set; } // "Auto", "Cloudflare", "HetznerSG", "VultrSG", "OVH"

        public SpeedTestConfig()
        {
            Streams = 8;
            DownloadSeconds = 10;
            UploadSeconds = 8;
            IncludeUpload = true;
            Unlimited = false;
            ModeLabel = "Turbo (8x)";
            DurationLabel = "10s";
            ServerChoice = "Auto";
        }
    }

    public class SpeedTestProgress
    {
        public SpeedPhase Phase { get; set; }
        public double ProgressRatio { get; set; } // 0..1 overall
        public double CurrentMbps { get; set; }
        public double DownloadAvgMbps { get; set; }
        public double DownloadPeakMbps { get; set; }
        public double UploadAvgMbps { get; set; }
        public double UploadPeakMbps { get; set; }
        public double IdlePingMs { get; set; }
        public double LoadedDownPingMs { get; set; }
        public double LoadedUpPingMs { get; set; }
        public double JitterMs { get; set; }
        public double PacketLossPct { get; set; }
        public long TotalDownBytes { get; set; }
        public long TotalUpBytes { get; set; }
        public string ActiveServer { get; set; }
        public string StatusMessage { get; set; }
        public List<double> DownSeries { get; set; }
        public List<double> UpSeries { get; set; }
        public double DividerRatio { get; set; }

        public SpeedTestProgress()
        {
            ActiveServer = "Auto";
            DownSeries = new List<double>();
            UpSeries = new List<double>();
            DividerRatio = -1.0;
        }
    }

    public class SpeedHistoryEntry
    {
        public string Timestamp { get; set; }
        public string NetworkName { get; set; }
        public string Mode { get; set; }
        public double DownloadMbps { get; set; }
        public double DownloadPeakMbps { get; set; }
        public double UploadMbps { get; set; }
        public double UploadPeakMbps { get; set; }
        public double PingMs { get; set; }
        public double JitterMs { get; set; }
        public double LossPct { get; set; }
        public string PublicIp { get; set; }

        public string DownText { get { return string.Format("{0:F2} Mbps", DownloadMbps); } }
        public string DownMBText { get { return string.Format("{0:F2} MB/s", DownloadMbps / 8.0); } }
        public string DownPeakText { get { return string.Format("{0:F2} Mbps", DownloadPeakMbps); } }
        public string UpText { get { return UploadMbps > 0 ? string.Format("{0:F2} Mbps", UploadMbps) : "-"; } }
        public string UpMBText { get { return UploadMbps > 0 ? string.Format("{0:F2} MB/s", UploadMbps / 8.0) : "-"; } }
        public string PingText { get { return string.Format("{0:F1} ms", PingMs); } }
        public string JitterText { get { return string.Format("{0:F1} ms", JitterMs); } }
        public string LossText { get { return string.Format("{0:F0}%", LossPct); } }
    }

    public static class SpeedHistoryStore
    {
        private static string FilePath
        {
            get { return Path.Combine(NativeApi.GetAppDataDir(), "speedtest_history.tsv"); }
        }

        public static List<SpeedHistoryEntry> Load()
        {
            List<SpeedHistoryEntry> list = new List<SpeedHistoryEntry>();
            try
            {
                if (!File.Exists(FilePath)) return list;
                string[] lines = File.ReadAllLines(FilePath, Encoding.UTF8);
                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 11) continue;
                    SpeedHistoryEntry e = new SpeedHistoryEntry();
                    e.Timestamp = p[0];
                    e.NetworkName = p[1];
                    e.Mode = p[2];
                    e.DownloadMbps = ParseD(p[3]);
                    e.DownloadPeakMbps = ParseD(p[4]);
                    e.UploadMbps = ParseD(p[5]);
                    e.UploadPeakMbps = ParseD(p[6]);
                    e.PingMs = ParseD(p[7]);
                    e.JitterMs = ParseD(p[8]);
                    e.LossPct = ParseD(p[9]);
                    e.PublicIp = p[10];
                    list.Add(e);
                }
            }
            catch { }
            return list;
        }

        public static void Append(SpeedHistoryEntry e)
        {
            try
            {
                string row = string.Join("\t", new string[]
                {
                    Clean(e.Timestamp),
                    Clean(e.NetworkName),
                    Clean(e.Mode),
                    e.DownloadMbps.ToString("F3", CultureInfo.InvariantCulture),
                    e.DownloadPeakMbps.ToString("F3", CultureInfo.InvariantCulture),
                    e.UploadMbps.ToString("F3", CultureInfo.InvariantCulture),
                    e.UploadPeakMbps.ToString("F3", CultureInfo.InvariantCulture),
                    e.PingMs.ToString("F2", CultureInfo.InvariantCulture),
                    e.JitterMs.ToString("F2", CultureInfo.InvariantCulture),
                    e.LossPct.ToString("F1", CultureInfo.InvariantCulture),
                    Clean(e.PublicIp)
                });
                File.AppendAllText(FilePath, row + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        public static void Clear()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch { }
        }

        public static void ExportCsv(string destPath, IList<SpeedHistoryEntry> rows)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Timestamp,Network,Mode,Download_Mbps,Download_Peak_Mbps,Upload_Mbps,Upload_Peak_Mbps,Ping_ms,Jitter_ms,Loss_pct,Public_IP");
            foreach (SpeedHistoryEntry e in rows)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "\"{0}\",\"{1}\",\"{2}\",{3:F2},{4:F2},{5:F2},{6:F2},{7:F1},{8:F1},{9:F1},\"{10}\"",
                    CsvEsc(e.Timestamp), CsvEsc(e.NetworkName), CsvEsc(e.Mode),
                    e.DownloadMbps, e.DownloadPeakMbps, e.UploadMbps, e.UploadPeakMbps,
                    e.PingMs, e.JitterMs, e.LossPct, CsvEsc(e.PublicIp)));
            }
            File.WriteAllText(destPath, sb.ToString(), Encoding.UTF8);
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static string CsvEsc(string s)
        {
            string val = (s ?? "").Replace('\r', ' ').Replace('\n', ' ');
            // Prevent CSV/Excel formula injection (CWE-1236), e.g. malicious Wi-Fi SSID starting with =, +, -, @
            if (val.Length > 0 && (val[0] == '=' || val[0] == '+' || val[0] == '-' || val[0] == '@' || val[0] == '\t'))
                val = "'" + val;
            return val.Replace("\"", "\"\"");
        }

        private static double ParseD(string s)
        {
            double v;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return 0.0;
        }
    }

    public class SpeedTestEngine
    {
        private volatile bool _cancel = false;
        private volatile bool _isRunning = false;
        private readonly object _reqLock = new object();
        private readonly List<HttpWebRequest> _activeReqs = new List<HttpWebRequest>();
        private static readonly byte[] UploadPayload = BuildRandomPayload(2 * 1024 * 1024);

        public bool IsRunning { get { return _isRunning; } }

        private static byte[] BuildRandomPayload(int size)
        {
            byte[] data = new byte[size];
            Random rng = new Random(20261207);
            rng.NextBytes(data);
            return data;
        }

        public void Cancel()
        {
            _cancel = true;
            AbortAllRequests();
        }

        private void RegisterReq(HttpWebRequest req)
        {
            lock (_reqLock) { _activeReqs.Add(req); }
        }

        private void UnregisterReq(HttpWebRequest req)
        {
            lock (_reqLock) { _activeReqs.Remove(req); }
        }

        private void AbortAllRequests()
        {
            HttpWebRequest[] snapshot;
            lock (_reqLock)
            {
                snapshot = _activeReqs.ToArray();
                _activeReqs.Clear();
            }
            for (int i = 0; i < snapshot.Length; i++)
            {
                try { snapshot[i].Abort(); } catch { }
            }
        }

        private class DownloadMirror
        {
            public string Key;
            public string Label;
            public string BaseUrl;
            public bool AppendCacheBust;
            public DownloadMirror(string key, string label, string url, bool bust)
            {
                Key = key; Label = label; BaseUrl = url; AppendCacheBust = bust;
            }
        }

        private static readonly DownloadMirror[] Mirrors = new DownloadMirror[]
        {
            new DownloadMirror("Cloudflare", "Cloudflare Edge", "https://speed.cloudflare.com/__down?bytes=25000000", true),
            new DownloadMirror("HetznerSG", "Hetzner Singapore", "https://sin-speed.hetzner.com/100MB.bin", false),
            new DownloadMirror("VultrSG", "Vultr Singapore", "https://sgp-ping.vultr.com/vultr.com.100MB.bin", false),
            new DownloadMirror("OVH", "OVH Global", "https://proof.ovh.net/files/100Mb.dat", false),
            new DownloadMirror("HetznerUS", "Hetzner US", "https://ash-speed.hetzner.com/100MB.bin", false)
        };

        private List<DownloadMirror> SelectWorkingMirrors(string choice, out string note)
        {
            note = "";
            List<DownloadMirror> healthy = new List<DownloadMirror>();
            List<string> skipped = new List<string>();

            if (!string.IsNullOrEmpty(choice) && choice != "Auto")
            {
                DownloadMirror picked = null;
                for (int i = 0; i < Mirrors.Length; i++)
                    if (Mirrors[i].Key == choice) { picked = Mirrors[i]; break; }

                if (picked != null)
                {
                    string err;
                    if (ProbeDownloadMirror(picked, out err))
                    {
                        healthy.Add(picked);
                        return healthy;
                    }
                    skipped.Add(picked.Key + " " + err);
                }
            }

            // Probe all mirrors in parallel (< 4.5s max) so Multi-CDN spreading is fast
            bool[] okFlags = new bool[Mirrors.Length];
            string[] errs = new string[Mirrors.Length];
            Thread[] probes = new Thread[Mirrors.Length];
            for (int i = 0; i < Mirrors.Length; i++)
            {
                int idx = i;
                probes[idx] = new Thread(delegate()
                {
                    string e;
                    okFlags[idx] = ProbeDownloadMirror(Mirrors[idx], out e);
                    errs[idx] = e;
                });
                probes[idx].IsBackground = true;
                probes[idx].Start();
            }
            for (int i = 0; i < probes.Length; i++)
            {
                try { probes[i].Join(4800); } catch { }
            }

            for (int i = 0; i < Mirrors.Length; i++)
            {
                if (okFlags[i]) healthy.Add(Mirrors[i]);
                else if (!string.IsNullOrEmpty(errs[i])) skipped.Add(Mirrors[i].Key + " " + errs[i]);
            }

            if (healthy.Count > 0 && skipped.Count > 0)
                note = " (skip: " + string.Join(", ", skipped.ToArray()) + ")";
            else if (healthy.Count == 0)
                note = string.Join("; ", skipped.ToArray());

            return healthy;
        }

        private bool ProbeDownloadMirror(DownloadMirror m, out string shortErr)
        {
            shortErr = "";
            HttpWebRequest req = null;
            try
            {
                string url = m.AppendCacheBust ? (m.BaseUrl + "&probe=" + Environment.TickCount) : m.BaseUrl;
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = 4500;
                req.ReadWriteTimeout = 4500;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SpeedTestMax/1.1";
                req.Proxy = null;
                if (!m.AppendCacheBust) req.AddRange(0, 65535);
                RegisterReq(req);

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream st = resp.GetResponseStream())
                {
                    int code = (int)resp.StatusCode;
                    if (code != 200 && code != 206)
                    {
                        shortErr = "HTTP " + code;
                        return false;
                    }
                    byte[] buf = new byte[4096];
                    int n = st.Read(buf, 0, buf.Length);
                    if (n >= 512) return true;
                    shortErr = "kosong";
                    return false;
                }
            }
            catch (WebException wex)
            {
                HttpWebResponse hr = wex.Response as HttpWebResponse;
                if (hr != null) shortErr = "HTTP " + (int)hr.StatusCode;
                else shortErr = wex.Status.ToString();
                return false;
            }
            catch
            {
                shortErr = "gagal";
                return false;
            }
            finally
            {
                if (req != null)
                {
                    try { req.Abort(); } catch { }
                    UnregisterReq(req);
                }
            }
        }

        public void StartAsync(SpeedTestConfig cfg, Action<SpeedTestProgress> onProgress)
        {
            if (_isRunning) return;
            _cancel = false;
            _isRunning = true;

            Thread runner = new Thread(delegate()
            {
                SpeedTestProgress state = new SpeedTestProgress();
                List<double> combinedDown = new List<double>();
                List<double> combinedUp = new List<double>();

                try
                {
                    NativeApi.ConfigureHighSpeedHttp();
                    NativeApi.SetKeepAwake(true);

                    const int MaxGraphPoints = 240;
                    const int MaxPingWindow = 60;
                    bool isLongRun = cfg.Unlimited || cfg.DownloadSeconds >= 60;

                    // ==================== 1. IDLE PING & JITTER ====================
                    state.Phase = SpeedPhase.Ping;
                    state.StatusMessage = "Mengukur Ping, Jitter & Packet Loss (Cloudflare 1.1.1.1)...";
                    Emit(onProgress, state, combinedDown, combinedUp);

                    List<double> rtts = new List<double>();
                    int probes = 10;
                    int lost = 0;
                    for (int i = 0; i < probes; i++)
                    {
                        if (_cancel) break;
                        double ms = MeasureSinglePingMs("1.1.1.1", 1200);
                        if (ms < 0)
                        {
                            // Fallback to HTTP RTT if ICMP is blocked by firewall
                            ms = MeasureHttpRttMs(1800);
                        }
                        if (ms >= 0) rtts.Add(ms);
                        else lost++;

                        double avgP;
                        double jitP;
                        double lossP;
                        ComputePingStats(rtts, i + 1, lost, out avgP, out jitP, out lossP);
                        state.IdlePingMs = avgP;
                        state.JitterMs = jitP;
                        state.PacketLossPct = lossP;
                        state.ProgressRatio = 0.12 * ((i + 1.0) / probes);
                        state.StatusMessage = string.Format("Ping probe {0}/{1}: {2}",
                            i + 1, probes, ms >= 0 ? string.Format("{0:F1} ms", ms) : "timeout");
                        Emit(onProgress, state, combinedDown, combinedUp);
                        Thread.Sleep(60);
                    }

                    if (_cancel) { FinishCancelled(onProgress, state, combinedDown, combinedUp); return; }

                    // ==================== 2. MULTI-STREAM DOWNLOAD ====================
                    state.Phase = SpeedPhase.Download;
                    state.StatusMessage = "Memeriksa server tercepat (Cloudflare / SG / Global)...";
                    Emit(onProgress, state, combinedDown, combinedUp);

                    string mirrorNote;
                    List<DownloadMirror> workingMirrors = SelectWorkingMirrors(cfg.ServerChoice, out mirrorNote);
                    if (_cancel) { FinishCancelled(onProgress, state, combinedDown, combinedUp); return; }
                    if (workingMirrors.Count == 0)
                    {
                        state.Phase = SpeedPhase.Error;
                        state.StatusMessage = "Semua server speedtest gagal dihubungi (" + mirrorNote + "). Cek koneksi internet.";
                        Emit(onProgress, state, combinedDown, combinedUp);
                        return;
                    }

                    string serverSummary = workingMirrors.Count == 1
                        ? workingMirrors[0].Label
                        : string.Format("Multi-CDN ({0} server: {1}+)", workingMirrors.Count, workingMirrors[0].Label);
                    state.ActiveServer = serverSummary;
                    state.StatusMessage = string.Format("Download {0}x stream · {1}{2}", cfg.Streams, serverSummary, mirrorNote);
                    Emit(onProgress, state, combinedDown, combinedUp);

                    long downBytes = 0;
                    string lastDownErr = "";
                    object errLock = new object();
                    volatile_flag downStop = new volatile_flag();
                    List<Thread> workers = new List<Thread>();
                    int streams = Math.Max(1, Math.Min(16, cfg.Streams));
                    DownloadMirror[] pool = workingMirrors.ToArray();

                    for (int s = 0; s < streams; s++)
                    {
                        int sid = s;
                        Thread wt = new Thread(delegate()
                        {
                            // Gentle stagger avoids burst 429 rejections on CGNAT IPs
                            if (sid > 0) Thread.Sleep(Math.Min(600, sid * 65));
                            byte[] buf = new byte[65536];
                            int mIdx = sid % pool.Length;
                            while (!downStop.Stop && !_cancel)
                            {
                                DownloadMirror localMirror = pool[mIdx];
                                HttpWebRequest req = null;
                                try
                                {
                                    string url = localMirror.AppendCacheBust
                                        ? (localMirror.BaseUrl + "&r=" + sid + "_" + Environment.TickCount)
                                        : localMirror.BaseUrl;
                                    req = (HttpWebRequest)WebRequest.Create(url);
                                    req.Method = "GET";
                                    req.Timeout = 10000;
                                    req.ReadWriteTimeout = 10000;
                                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SpeedTestMax/1.1";
                                    req.KeepAlive = true;
                                    req.Proxy = null;
                                    req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
                                    RegisterReq(req);

                                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                                    using (Stream st = resp.GetResponseStream())
                                    {
                                        int n;
                                        while (!downStop.Stop && !_cancel && (n = st.Read(buf, 0, buf.Length)) > 0)
                                        {
                                            Interlocked.Add(ref downBytes, n);
                                        }
                                    }
                                }
                                catch (WebException wex)
                                {
                                    if (downStop.Stop || _cancel) break;
                                    HttpWebResponse hr = wex.Response as HttpWebResponse;
                                    int code = hr != null ? (int)hr.StatusCode : 0;
                                    lock (errLock) { lastDownErr = code > 0 ? (localMirror.Key + " HTTP " + code) : (localMirror.Key + " " + wex.Status); }
                                    if (pool.Length > 1)
                                        mIdx = (mIdx + 1) % pool.Length;
                                    Thread.Sleep(code == 429 || code == 503 ? 850 : 280);
                                }
                                catch (Exception ex)
                                {
                                    if (downStop.Stop || _cancel) break;
                                    lock (errLock) { lastDownErr = ex.Message; }
                                    if (pool.Length > 1)
                                        mIdx = (mIdx + 1) % pool.Length;
                                    Thread.Sleep(250);
                                }
                                finally
                                {
                                    if (req != null) UnregisterReq(req);
                                }
                            }
                        });
                        wt.IsBackground = true;
                        workers.Add(wt);
                        wt.Start();
                    }

                    // Parallel loaded-ping sampler during download
                    List<double> loadedDownPings = new List<double>();
                    Thread lpDown = new Thread(delegate()
                    {
                        while (!downStop.Stop && !_cancel)
                        {
                            double p = MeasureSinglePingMs("1.1.1.1", 1200);
                            if (p >= 0)
                            {
                                lock (loadedDownPings)
                                {
                                    loadedDownPings.Add(p);
                                    if (loadedDownPings.Count > MaxPingWindow) loadedDownPings.RemoveAt(0);
                                }
                            }
                            Thread.Sleep(isLongRun ? 1500 : 900);
                        }
                    });
                    lpDown.IsBackground = true;
                    lpDown.Start();

                    Stopwatch swDown = Stopwatch.StartNew();
                    Queue<Tuple<double, long>> winDown = new Queue<Tuple<double, long>>();
                    winDown.Enqueue(Tuple.Create(0.0, 0L));
                    double downPeak = 0.0;
                    double downDur = cfg.Unlimited ? double.MaxValue : Math.Max(4, cfg.DownloadSeconds);
                    double downWeight = (!cfg.Unlimited && cfg.IncludeUpload) ? 0.44 : 0.88;
                    int sampleDelayMs = isLongRun ? 250 : 150;

                    while ((cfg.Unlimited || swDown.Elapsed.TotalSeconds < downDur) && !_cancel)
                    {
                        Thread.Sleep(sampleDelayMs);
                        double t = swDown.Elapsed.TotalSeconds;
                        long curB = Interlocked.Read(ref downBytes);
                        winDown.Enqueue(Tuple.Create(t, curB));
                        while (winDown.Count > 2 && (t - winDown.Peek().Item1) > 0.90)
                            winDown.Dequeue();

                        Tuple<double, long> old = winDown.Peek();
                        double dt = Math.Max(0.05, t - old.Item1);
                        double instMbps = ((curB - old.Item2) * 8.0) / (dt * 1000000.0);
                        double avgMbps = t > 0.25 ? (curB * 8.0) / (t * 1000000.0) : instMbps;

                        if (t > 0.35 && instMbps > downPeak) downPeak = instMbps;

                        combinedDown.Add(instMbps);
                        combinedUp.Add(0.0);
                        if (isLongRun && combinedDown.Count > MaxGraphPoints)
                        {
                            combinedDown.RemoveAt(0);
                            combinedUp.RemoveAt(0);
                        }

                        state.CurrentMbps = instMbps;
                        state.DownloadAvgMbps = avgMbps;
                        state.DownloadPeakMbps = Math.Max(downPeak, avgMbps);
                        state.TotalDownBytes = curB;
                        if (cfg.Unlimited)
                            state.ProgressRatio = ((t % 12.0) / 12.0);
                        else
                            state.ProgressRatio = 0.12 + downWeight * Math.Min(1.0, t / downDur);

                        lock (loadedDownPings)
                        {
                            if (loadedDownPings.Count > 0)
                                state.LoadedDownPingMs = AverageOf(loadedDownPings);
                        }

                        string timeLabel = cfg.Unlimited
                            ? (FormatTimeSpan(t) + " / ∞ (klik STOP untuk berhenti)")
                            : (FormatTimeSpan(Math.Min(t, downDur)) + " / " + FormatTimeSpan(downDur));
                        state.StatusMessage = string.Format("Download ({0}x · {1}) · {2} · Terunduh {3}{4}",
                            streams, serverSummary, timeLabel, Theme.FormatBytes(curB), mirrorNote);
                        Emit(onProgress, state, combinedDown, combinedUp);
                    }

                    downStop.Stop = true;
                    AbortAllRequests();
                    foreach (Thread wt in workers) { try { wt.Join(400); } catch { } }
                    swDown.Stop();

                    long finalDown = Interlocked.Read(ref downBytes);
                    if (finalDown == 0 && !_cancel)
                    {
                        state.Phase = SpeedPhase.Error;
                        string errDetail = string.IsNullOrEmpty(lastDownErr) ? "tidak ada respons" : lastDownErr;
                        state.StatusMessage = "Download gagal dari " + serverSummary + " (" + errDetail + "). Coba pilih server lain.";
                        Emit(onProgress, state, combinedDown, combinedUp);
                        return;
                    }
                    state.TotalDownBytes = finalDown;
                    state.DownloadAvgMbps = (finalDown * 8.0) / (Math.Max(0.5, swDown.Elapsed.TotalSeconds) * 1000000.0);
                    state.DownloadPeakMbps = Math.Max(downPeak, state.DownloadAvgMbps);

                    if (_cancel) { FinishCancelled(onProgress, state, combinedDown, combinedUp); return; }

                    // ==================== 3. MULTI-STREAM UPLOAD ====================
                    if (cfg.IncludeUpload)
                    {
                        int downSampleCount = combinedDown.Count;
                        state.Phase = SpeedPhase.Upload;
                        state.CurrentMbps = 0.0;
                        state.StatusMessage = string.Format("Menyiapkan Upload {0} stream paralel...", streams);
                        Emit(onProgress, state, combinedDown, combinedUp);
                        Thread.Sleep(250);

                        // Choose adaptive chunk size based on measured download bandwidth
                        int chunkTotal = 512 * 1024;
                        if (state.DownloadAvgMbps > 25) chunkTotal = 1024 * 1024;
                        if (state.DownloadAvgMbps > 80) chunkTotal = 2 * 1024 * 1024;
                        int upStreams = state.DownloadAvgMbps < 5 ? Math.Min(streams, 4) : streams;

                        long upBytes = 0;
                        volatile_flag upStop = new volatile_flag();
                        List<Thread> upWorkers = new List<Thread>();

                        for (int s = 0; s < upStreams; s++)
                        {
                            int sid = s;
                            Thread wt = new Thread(delegate()
                            {
                                while (!upStop.Stop && !_cancel)
                                {
                                    HttpWebRequest req = null;
                                    try
                                    {
                                        string url = "https://speed.cloudflare.com/__up?r=" + sid + "_" + Environment.TickCount;
                                        req = (HttpWebRequest)WebRequest.Create(url);
                                        req.Method = "POST";
                                        req.ContentType = "application/octet-stream";
                                        req.ContentLength = chunkTotal;
                                        req.AllowWriteStreamBuffering = false;
                                        req.SendChunked = false;
                                        req.Timeout = 12000;
                                        req.ReadWriteTimeout = 12000;
                                        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SpeedTestMax/1.1";
                                        req.KeepAlive = true;
                                        req.Proxy = null;
                                        RegisterReq(req);

                                        using (Stream reqStream = req.GetRequestStream())
                                        {
                                            int offset = 0;
                                            int step = 32768;
                                            while (offset < chunkTotal && !upStop.Stop && !_cancel)
                                            {
                                                int toWrite = Math.Min(step, chunkTotal - offset);
                                                reqStream.Write(UploadPayload, offset, toWrite);
                                                offset += toWrite;
                                                Interlocked.Add(ref upBytes, toWrite);
                                            }
                                            if (!upStop.Stop && !_cancel) reqStream.Flush();
                                        }

                                        if (!upStop.Stop && !_cancel)
                                        {
                                            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                                            {
                                                // Consume response cleanly
                                            }
                                        }
                                    }
                                    catch
                                    {
                                        if (upStop.Stop || _cancel) break;
                                        Thread.Sleep(150);
                                    }
                                    finally
                                    {
                                        if (req != null) UnregisterReq(req);
                                    }
                                }
                            });
                            wt.IsBackground = true;
                            upWorkers.Add(wt);
                            wt.Start();
                        }

                        List<double> loadedUpPings = new List<double>();
                        Thread lpUp = new Thread(delegate()
                        {
                            while (!upStop.Stop && !_cancel)
                            {
                                double p = MeasureSinglePingMs("1.1.1.1", 1200);
                                if (p >= 0)
                                {
                                    lock (loadedUpPings)
                                    {
                                        loadedUpPings.Add(p);
                                        if (loadedUpPings.Count > MaxPingWindow) loadedUpPings.RemoveAt(0);
                                    }
                                }
                                Thread.Sleep(isLongRun ? 1500 : 900);
                            }
                        });
                        lpUp.IsBackground = true;
                        lpUp.Start();

                        Stopwatch swUp = Stopwatch.StartNew();
                        Queue<Tuple<double, long>> winUp = new Queue<Tuple<double, long>>();
                        winUp.Enqueue(Tuple.Create(0.0, 0L));
                        double upPeak = 0.0;
                        double upDur = Math.Max(4, cfg.UploadSeconds);
                        int upShift = 0;

                        while (swUp.Elapsed.TotalSeconds < upDur && !_cancel)
                        {
                            Thread.Sleep(sampleDelayMs);
                            double t = swUp.Elapsed.TotalSeconds;
                            long curB = Interlocked.Read(ref upBytes);
                            winUp.Enqueue(Tuple.Create(t, curB));
                            while (winUp.Count > 2 && (t - winUp.Peek().Item1) > 0.90)
                                winUp.Dequeue();

                            Tuple<double, long> old = winUp.Peek();
                            double dt = Math.Max(0.05, t - old.Item1);
                            double instMbps = ((curB - old.Item2) * 8.0) / (dt * 1000000.0);
                            double avgMbps = t > 0.35 ? (curB * 8.0) / (t * 1000000.0) : instMbps;

                            if (t > 0.65 && instMbps > upPeak) upPeak = instMbps;

                            combinedDown.Add(0.0);
                            combinedUp.Add(instMbps);
                            if (isLongRun && combinedDown.Count > MaxGraphPoints)
                            {
                                combinedDown.RemoveAt(0);
                                combinedUp.RemoveAt(0);
                                upShift++;
                            }

                            state.CurrentMbps = instMbps;
                            state.UploadAvgMbps = avgMbps;
                            state.UploadPeakMbps = Math.Max(upPeak, avgMbps);
                            state.TotalUpBytes = curB;
                            int divPos = downSampleCount - upShift;
                            state.DividerRatio = (divPos > 1 && combinedDown.Count > 1) ? ((double)divPos / (combinedDown.Count - 1)) : -1.0;
                            state.ProgressRatio = 0.56 + 0.44 * Math.Min(1.0, t / upDur);
                            lock (loadedUpPings)
                            {
                                if (loadedUpPings.Count > 0)
                                    state.LoadedUpPingMs = AverageOf(loadedUpPings);
                            }
                            string upTime = FormatTimeSpan(Math.Min(t, upDur)) + " / " + FormatTimeSpan(upDur);
                            state.StatusMessage = string.Format("Upload ({0}x stream) · {1} · Terunggah {2}",
                                upStreams, upTime, Theme.FormatBytes(curB));
                            Emit(onProgress, state, combinedDown, combinedUp);
                        }

                        upStop.Stop = true;
                        AbortAllRequests();
                        foreach (Thread wt in upWorkers) { try { wt.Join(400); } catch { } }
                        swUp.Stop();

                        long finalUp = Interlocked.Read(ref upBytes);
                        state.TotalUpBytes = finalUp;
                        state.UploadAvgMbps = (finalUp * 8.0) / (Math.Max(0.5, swUp.Elapsed.TotalSeconds) * 1000000.0);
                        state.UploadPeakMbps = Math.Max(upPeak, state.UploadAvgMbps);
                    }

                    if (_cancel) { FinishCancelled(onProgress, state, combinedDown, combinedUp); return; }

                    state.Phase = SpeedPhase.Completed;
                    state.ProgressRatio = 1.0;
                    state.CurrentMbps = state.DownloadAvgMbps;
                    state.StatusMessage = string.Format("Selesai! Down {0:F2} Mbps (Peak {1:F2}) · Up {2:F2} Mbps · Ping {3:F1} ms",
                        state.DownloadAvgMbps, state.DownloadPeakMbps, state.UploadAvgMbps, state.IdlePingMs);
                    Emit(onProgress, state, combinedDown, combinedUp);
                }
                catch (Exception ex)
                {
                    state.Phase = SpeedPhase.Error;
                    state.StatusMessage = "Error: " + ex.Message;
                    Emit(onProgress, state, combinedDown, combinedUp);
                }
                finally
                {
                    NativeApi.SetKeepAwake(false);
                    AbortAllRequests();
                    _isRunning = false;
                }
            });
            runner.IsBackground = true;
            runner.Start();
        }

        private void FinishCancelled(Action<SpeedTestProgress> cb, SpeedTestProgress s, List<double> d, List<double> u)
        {
            s.Phase = SpeedPhase.Cancelled;
            s.StatusMessage = "Pengujian dihentikan oleh pengguna.";
            Emit(cb, s, d, u);
        }

        private void Emit(Action<SpeedTestProgress> cb, SpeedTestProgress src, List<double> d, List<double> u)
        {
            if (cb == null) return;
            SpeedTestProgress copy = new SpeedTestProgress();
            copy.Phase = src.Phase;
            copy.ProgressRatio = src.ProgressRatio;
            copy.CurrentMbps = src.CurrentMbps;
            copy.DownloadAvgMbps = src.DownloadAvgMbps;
            copy.DownloadPeakMbps = src.DownloadPeakMbps;
            copy.UploadAvgMbps = src.UploadAvgMbps;
            copy.UploadPeakMbps = src.UploadPeakMbps;
            copy.IdlePingMs = src.IdlePingMs;
            copy.LoadedDownPingMs = src.LoadedDownPingMs;
            copy.LoadedUpPingMs = src.LoadedUpPingMs;
            copy.JitterMs = src.JitterMs;
            copy.PacketLossPct = src.PacketLossPct;
            copy.TotalDownBytes = src.TotalDownBytes;
            copy.TotalUpBytes = src.TotalUpBytes;
            copy.ActiveServer = src.ActiveServer;
            copy.StatusMessage = src.StatusMessage;
            copy.DividerRatio = src.DividerRatio;
            copy.DownSeries = new List<double>(d);
            copy.UpSeries = new List<double>(u);
            cb(copy);
        }

        public static double MeasureSinglePingMs(string host, int timeoutMs)
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    PingReply reply = ping.Send(host, timeoutMs);
                    sw.Stop();
                    if (reply != null && reply.Status == IPStatus.Success)
                        return reply.RoundtripTime > 0 ? (double)reply.RoundtripTime : sw.Elapsed.TotalMilliseconds;
                }
            }
            catch { }
            return -1.0;
        }

        private static double MeasureHttpRttMs(int timeoutMs)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://speed.cloudflare.com/__down?bytes=0&t=" + Environment.TickCount);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.KeepAlive = true;
                Stopwatch sw = Stopwatch.StartNew();
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    sw.Stop();
                    return sw.Elapsed.TotalMilliseconds;
                }
            }
            catch { return -1.0; }
        }

        private static void ComputePingStats(List<double> rtts, int sent, int lost, out double avg, out double jitter, out double lossPct)
        {
            lossPct = sent > 0 ? (lost * 100.0) / sent : 0.0;
            if (rtts.Count == 0) { avg = 0; jitter = 0; return; }

            avg = AverageOf(rtts);
            if (rtts.Count < 2) { jitter = 0; return; }
            double diffSum = 0.0;
            for (int i = 1; i < rtts.Count; i++)
                diffSum += Math.Abs(rtts[i] - rtts[i - 1]);
            jitter = diffSum / (rtts.Count - 1);
        }

        public static string FormatTimeSpan(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return "00:00";
            if (seconds < 60.0) return string.Format("{0:F1}s", seconds);
            int total = (int)Math.Floor(seconds);
            int hrs = total / 3600;
            int mins = (total % 3600) / 60;
            int secs = total % 60;
            if (hrs > 0) return string.Format("{0:D2}:{1:D2}:{2:D2}", hrs, mins, secs);
            return string.Format("{0:D2}:{1:D2}", mins, secs);
        }

        private static double AverageOf(List<double> vals)
        {
            if (vals.Count == 0) return 0;
            double s = 0;
            for (int i = 0; i < vals.Count; i++) s += vals[i];
            return s / vals.Count;
        }

        private class volatile_flag
        {
            public volatile bool Stop = false;
        }
    }
}
