using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace SpeedTestMax
{
    public class WifiDetails
    {
        public string InterfaceName { get; set; }
        public string Description { get; set; }
        public string State { get; set; }
        public string Ssid { get; set; }
        public string Bssid { get; set; }
        public string RadioType { get; set; }
        public string Band { get; set; }
        public string Channel { get; set; }
        public string Authentication { get; set; }
        public double RxRateMbps { get; set; }
        public double TxRateMbps { get; set; }
        public int SignalPercent { get; set; }
        public bool IsConnected { get; set; }

        public WifiDetails()
        {
            InterfaceName = "Wi-Fi";
            Description = "-";
            State = "Disconnected";
            Ssid = "-";
            Bssid = "-";
            RadioType = "-";
            Band = "-";
            Channel = "-";
            Authentication = "-";
            SignalPercent = 0;
            IsConnected = false;
        }
    }

    public class NearbyWifiItem
    {
        public string Ssid { get; set; }
        public string Bssid { get; set; }
        public int SignalPct { get; set; }
        public string SignalText { get { return SignalPct + "% (" + Quality + ")"; } }
        public string Quality
        {
            get
            {
                if (SignalPct >= 80) return "Sangat Kuat";
                if (SignalPct >= 60) return "Baik";
                if (SignalPct >= 40) return "Cukup";
                return "Lemah";
            }
        }
        public string Channel { get; set; }
        public string Band { get; set; }
        public string Radio { get; set; }
        public string Auth { get; set; }
    }

    public class AdapterTelemetry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Category { get; set; } // "Wi-Fi", "Ethernet", "Virtual"
        public bool IsWifi { get; set; }
        public bool IsVirtual { get; set; }
        public bool IsUp { get; set; }
        public double LinkSpeedMbps { get; set; }
        public double RecvBytesPerSec { get; set; }
        public double SendBytesPerSec { get; set; }
        public double RecvMbps { get { return (RecvBytesPerSec * 8.0) / 1000000.0; } }
        public double SendMbps { get { return (SendBytesPerSec * 8.0) / 1000000.0; } }
        public long SessionRecvBytes { get; set; }
        public long SessionSendBytes { get; set; }
        public string IPv4 { get; set; }
        public string IPv6 { get; set; }
        public string Gateway { get; set; }
        public string Dns { get; set; }
        public string MacAddress { get; set; }
        public List<double> RecvHistoryMbps { get; set; }
        public List<double> SendHistoryMbps { get; set; }

        public AdapterTelemetry()
        {
            IPv4 = "-";
            IPv6 = "-";
            Gateway = "-";
            Dns = "-";
            MacAddress = "-";
            RecvHistoryMbps = new List<double>();
            SendHistoryMbps = new List<double>();
            for (int i = 0; i < 60; i++)
            {
                RecvHistoryMbps.Add(0.0);
                SendHistoryMbps.Add(0.0);
            }
        }
    }

    public class PublicIpInfo
    {
        public string PublicIp { get; set; }
        public string Isp { get; set; }
        public string Location { get; set; }
        public bool Loaded { get; set; }

        public PublicIpInfo()
        {
            PublicIp = "Mendeteksi...";
            Isp = "Cloudflare Edge";
            Location = "-";
            Loaded = false;
        }
    }

    public class NetworkEngine
    {
        private class PrevCounter
        {
            public long LastRecv;
            public long LastSend;
            public long StartRecv;
            public long StartSend;
            public double LastTimeSec;
            public List<double> RecvHist = new List<double>();
            public List<double> SendHist = new List<double>();

            public PrevCounter(long r, long s, double t)
            {
                LastRecv = r;
                LastSend = s;
                StartRecv = r;
                StartSend = s;
                LastTimeSec = t;
                for (int i = 0; i < 60; i++)
                {
                    RecvHist.Add(0.0);
                    SendHist.Add(0.0);
                }
            }
        }

        private readonly Dictionary<string, PrevCounter> _prev = new Dictionary<string, PrevCounter>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public List<AdapterTelemetry> SampleAdapters()
        {
            List<AdapterTelemetry> list = new List<AdapterTelemetry>();
            double now = _clock.Elapsed.TotalSeconds;

            NetworkInterface[] nics;
            try { nics = NetworkInterface.GetAllNetworkInterfaces(); }
            catch { return list; }

            foreach (NetworkInterface nic in nics)
            {
                try
                {
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;

                    string descLow = (nic.Description ?? "").ToLowerInvariant();
                    string nameLow = (nic.Name ?? "").ToLowerInvariant();

                    // Skip low-level Windows filter/miniport noise
                    if (descLow.Contains("wan miniport") || descLow.Contains("kernel debug") ||
                        descLow.Contains("wi-fi direct virtual") || descLow.Contains("teredo") ||
                        descLow.Contains("isatap") || descLow.Contains("npcap") ||
                        descLow.Contains("qos packet"))
                        continue;

                    bool isWifi = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                                  nameLow.Contains("wi-fi") || descLow.Contains("wireless") || descLow.Contains("wi-fi");
                    bool isVirt = descLow.Contains("vmware") || descLow.Contains("virtualbox") ||
                                  descLow.Contains("hyper-v") || descLow.Contains("vethernet") ||
                                  descLow.Contains("loopback") || descLow.Contains("bluetooth") ||
                                  descLow.Contains("tap-windows") || descLow.Contains("wireguard") ||
                                  descLow.Contains("zerotier") || descLow.Contains("tailscale");

                    bool isUp = nic.OperationalStatus == OperationalStatus.Up;

                    // Keep Wi-Fi and physical Ethernet even if disconnected; only keep virtual if Up
                    if (isVirt && !isUp) continue;

                    IPv4InterfaceStatistics stats = nic.GetIPv4Statistics();
                    long rx = stats.BytesReceived;
                    long tx = stats.BytesSent;

                    PrevCounter pc;
                    double rxRate = 0.0;
                    double txRate = 0.0;
                    if (_prev.TryGetValue(nic.Id, out pc))
                    {
                        double dt = now - pc.LastTimeSec;
                        if (dt > 0.05)
                        {
                            long dr = rx - pc.LastRecv;
                            long ds = tx - pc.LastSend;
                            if (dr < 0) dr = 0;
                            if (ds < 0) ds = 0;
                            rxRate = dr / dt;
                            txRate = ds / dt;
                        }
                        pc.LastRecv = rx;
                        pc.LastSend = tx;
                        pc.LastTimeSec = now;
                    }
                    else
                    {
                        pc = new PrevCounter(rx, tx, now);
                        _prev[nic.Id] = pc;
                    }

                    pc.RecvHist.Add((rxRate * 8.0) / 1000000.0);
                    if (pc.RecvHist.Count > 60) pc.RecvHist.RemoveAt(0);
                    pc.SendHist.Add((txRate * 8.0) / 1000000.0);
                    if (pc.SendHist.Count > 60) pc.SendHist.RemoveAt(0);

                    AdapterTelemetry at = new AdapterTelemetry();
                    at.Id = nic.Id;
                    at.Name = nic.Name;
                    at.Description = nic.Description;
                    at.IsWifi = isWifi;
                    at.IsVirtual = isVirt;
                    at.Category = isWifi ? "Wi-Fi" : (isVirt ? "Virtual / VPN" : "Ethernet");
                    at.IsUp = isUp;
                    at.LinkSpeedMbps = nic.Speed > 0 && nic.Speed < 1000000000000L ? (nic.Speed / 1000000.0) : 0.0;
                    at.RecvBytesPerSec = rxRate;
                    at.SendBytesPerSec = txRate;
                    at.SessionRecvBytes = Math.Max(0, rx - pc.StartRecv);
                    at.SessionSendBytes = Math.Max(0, tx - pc.StartSend);
                    at.RecvHistoryMbps = new List<double>(pc.RecvHist);
                    at.SendHistoryMbps = new List<double>(pc.SendHist);

                    byte[] mac = nic.GetPhysicalAddress().GetAddressBytes();
                    if (mac != null && mac.Length > 0)
                    {
                        string[] hex = new string[mac.Length];
                        for (int i = 0; i < mac.Length; i++) hex[i] = mac[i].ToString("X2");
                        at.MacAddress = string.Join(":", hex);
                    }

                    IPInterfaceProperties ipProps = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation u in ipProps.UnicastAddresses)
                    {
                        if (u.Address.AddressFamily == AddressFamily.InterNetwork && at.IPv4 == "-")
                            at.IPv4 = u.Address.ToString();
                        else if (u.Address.AddressFamily == AddressFamily.InterNetworkV6 && at.IPv6 == "-")
                            at.IPv6 = u.Address.ToString();
                    }

                    List<string> gws = new List<string>();
                    foreach (GatewayIPAddressInformation g in ipProps.GatewayAddresses)
                    {
                        if (g.Address.AddressFamily == AddressFamily.InterNetwork)
                            gws.Add(g.Address.ToString());
                    }
                    if (gws.Count > 0) at.Gateway = string.Join(", ", gws.ToArray());

                    List<string> dnsList = new List<string>();
                    foreach (IPAddress d in ipProps.DnsAddresses)
                    {
                        if (d.AddressFamily == AddressFamily.InterNetwork && dnsList.Count < 3)
                            dnsList.Add(d.ToString());
                    }
                    if (dnsList.Count > 0) at.Dns = string.Join(", ", dnsList.ToArray());

                    list.Add(at);
                }
                catch { }
            }

            // Sort: Active Wi-Fi -> Active Physical Ethernet -> Inactive Physical -> Virtual
            list.Sort(delegate(AdapterTelemetry a, AdapterTelemetry b)
            {
                int pa = GetSortPriority(a);
                int pb = GetSortPriority(b);
                if (pa != pb) return pa.CompareTo(pb);
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return list;
        }

        private int GetSortPriority(AdapterTelemetry a)
        {
            if (a.IsWifi && a.IsUp) return 0;
            if (!a.IsVirtual && a.IsUp) return 1;
            if (a.IsWifi) return 2;
            if (!a.IsVirtual) return 3;
            return 4;
        }

        public static WifiDetails QueryWifiDetails()
        {
            WifiDetails w = new WifiDetails();
            string output = NativeApi.RunCommandCapture("netsh", "wlan show interfaces", 4000);
            if (string.IsNullOrWhiteSpace(output) || output.StartsWith("[")) return w;

            string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in lines)
            {
                int idx = raw.IndexOf(':');
                if (idx <= 0) continue;
                string key = raw.Substring(0, idx).Trim().ToLowerInvariant();
                string val = raw.Substring(idx + 1).Trim();

                if (key == "name") w.InterfaceName = val;
                else if (key == "description") w.Description = val;
                else if (key == "state")
                {
                    w.State = val;
                    w.IsConnected = val.ToLowerInvariant() == "connected" || val.ToLowerInvariant().Contains("terhubung");
                }
                else if (key == "ssid") w.Ssid = val;
                else if (key == "ap bssid" || key == "bssid") w.Bssid = val;
                else if (key == "radio type") w.RadioType = val;
                else if (key == "band") w.Band = val;
                else if (key == "channel") w.Channel = val;
                else if (key == "authentication") w.Authentication = val;
                else if (key.StartsWith("receive rate"))
                {
                    double v;
                    if (TryParseFirstDouble(val, out v)) w.RxRateMbps = v;
                }
                else if (key.StartsWith("transmit rate"))
                {
                    double v;
                    if (TryParseFirstDouble(val, out v)) w.TxRateMbps = v;
                }
                else if (key == "signal")
                {
                    double v;
                    if (TryParseFirstDouble(val, out v)) w.SignalPercent = (int)Math.Round(v);
                }
            }

            if (w.Band == "-" && w.Channel != "-")
            {
                int ch;
                if (int.TryParse(w.Channel, out ch))
                    w.Band = ch <= 14 ? "2.4 GHz" : "5 GHz";
            }
            return w;
        }

        public static List<NearbyWifiItem> ScanNearbyWifi()
        {
            List<NearbyWifiItem> result = new List<NearbyWifiItem>();
            string output = NativeApi.RunCommandCapture("netsh", "wlan show networks mode=bssid", 6000);
            if (string.IsNullOrWhiteSpace(output) || output.StartsWith("[")) return result;

            string curSsid = "";
            string curAuth = "-";
            NearbyWifiItem cur = null;

            string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in lines)
            {
                int idx = raw.IndexOf(':');
                if (idx <= 0) continue;
                string key = raw.Substring(0, idx).Trim();
                string keyLow = key.ToLowerInvariant();
                string val = raw.Substring(idx + 1).Trim();

                if (Regex.IsMatch(key, @"^SSID\s+\d+$", RegexOptions.IgnoreCase))
                {
                    curSsid = string.IsNullOrEmpty(val) ? "(Hidden SSID)" : val;
                    curAuth = "-";
                    cur = null;
                }
                else if (keyLow == "authentication")
                {
                    curAuth = val;
                }
                else if (Regex.IsMatch(key, @"^BSSID\s+\d+$", RegexOptions.IgnoreCase))
                {
                    cur = new NearbyWifiItem();
                    cur.Ssid = curSsid;
                    cur.Auth = curAuth;
                    cur.Bssid = val;
                    cur.Channel = "-";
                    cur.Band = "-";
                    cur.Radio = "-";
                    result.Add(cur);
                }
                else if (cur != null)
                {
                    if (keyLow == "signal")
                    {
                        double v;
                        if (TryParseFirstDouble(val, out v)) cur.SignalPct = (int)Math.Round(v);
                    }
                    else if (keyLow == "radio type") cur.Radio = val;
                    else if (keyLow == "band") cur.Band = val;
                    else if (keyLow == "channel")
                    {
                        cur.Channel = val;
                        if (cur.Band == "-")
                        {
                            int ch;
                            if (int.TryParse(val, out ch))
                                cur.Band = ch <= 14 ? "2.4 GHz" : "5 GHz";
                        }
                    }
                }
            }

            result.Sort(delegate(NearbyWifiItem a, NearbyWifiItem b)
            {
                return b.SignalPct.CompareTo(a.SignalPct);
            });
            return result;
        }

        public static PublicIpInfo FetchPublicIpInfo()
        {
            PublicIpInfo info = new PublicIpInfo();
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://ipinfo.io/json");
                req.Timeout = 4500;
                req.ReadWriteTimeout = 4500;
                req.UserAgent = "SpeedTestMax/1.0";
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                {
                    string json = sr.ReadToEnd();
                    string ip = ExtractJsonString(json, "ip");
                    string org = ExtractJsonString(json, "org");
                    string city = ExtractJsonString(json, "city");
                    string country = ExtractJsonString(json, "country");
                    if (!string.IsNullOrEmpty(ip))
                    {
                        info.PublicIp = ip;
                        info.Isp = string.IsNullOrEmpty(org) ? "Unknown ISP" : org;
                        info.Location = (city + (string.IsNullOrEmpty(country) ? "" : ", " + country)).Trim(' ', ',');
                        info.Loaded = true;
                        return info;
                    }
                }
            }
            catch { }

            info.PublicIp = "Offline / Terbatas";
            info.Isp = "Cloudflare Edge";
            info.Location = "-";
            return info;
        }

        private static string ExtractJsonString(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        private static bool TryParseFirstDouble(string text, out double val)
        {
            val = 0;
            Match m = Regex.Match(text ?? "", @"[0-9]+([.,][0-9]+)?");
            if (!m.Success) return false;
            string s = m.Value.Replace(',', '.');
            return double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out val);
        }
    }
}
