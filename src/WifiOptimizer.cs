using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SpeedTestMax
{
    /// <summary>
    /// Safe, standard, reversible Windows network optimizations.
    /// Does not modify external routers or bypass ISP limits.
    /// </summary>
    public static class WifiOptimizer
    {
        private const string SUB_WIFI = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1";
        private const string SET_WIFI_PSM = "12bbebe6-58d6-4636-95bb-3217ef867c1a";

        public static string FlushDns()
        {
            return "[Flush DNS]\r\n" + NativeApi.RunCommandCapture("ipconfig", "/flushdns", 8000);
        }

        public static string SetWifiPowerMaxPerf()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Wi-Fi Power Mode -> Maximum Performance (AC & DC)]");
            // 0 = Maximum Performance on currently active power scheme
            string r1 = NativeApi.RunCommandCapture("powercfg", "/setacvalueindex SCHEME_CURRENT " + SUB_WIFI + " " + SET_WIFI_PSM + " 0", 6000);
            string r2 = NativeApi.RunCommandCapture("powercfg", "/setdcvalueindex SCHEME_CURRENT " + SUB_WIFI + " " + SET_WIFI_PSM + " 0", 6000);
            string r3 = NativeApi.RunCommandCapture("powercfg", "/setactive SCHEME_CURRENT", 6000);
            if (string.IsNullOrWhiteSpace(r1) && string.IsNullOrWhiteSpace(r2) && string.IsNullOrWhiteSpace(r3))
                sb.AppendLine("OK: Wi-Fi power saving pada power plan aktif diatur ke Maximum Performance (0).");
            else
                sb.AppendLine((r1 + " " + r2 + " " + r3).Trim());
            return sb.ToString().Trim();
        }

        public static string ResetWifiPowerBalanced()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Wi-Fi Power Mode -> Reset Default (AC: Max Perf, DC: Medium Saving)]");
            string r1 = NativeApi.RunCommandCapture("powercfg", "/setacvalueindex SCHEME_CURRENT " + SUB_WIFI + " " + SET_WIFI_PSM + " 0", 6000);
            string r2 = NativeApi.RunCommandCapture("powercfg", "/setdcvalueindex SCHEME_CURRENT " + SUB_WIFI + " " + SET_WIFI_PSM + " 2", 6000);
            string r3 = NativeApi.RunCommandCapture("powercfg", "/setactive SCHEME_CURRENT", 6000);
            if (string.IsNullOrWhiteSpace(r1) && string.IsNullOrWhiteSpace(r2) && string.IsNullOrWhiteSpace(r3))
                sb.AppendLine("OK: Dikembalikan ke default (AC=0, DC=2 Medium Power Saving).");
            else
                sb.AppendLine((r1 + " " + r2 + " " + r3).Trim());
            return sb.ToString().Trim();
        }

        public static string OptimizeTcpStack()
        {
            if (!NativeApi.IsAdministrator())
                return "[Optimasi TCP Stack] Perlu izin Administrator. Klik tombol 'Restart sebagai Administrator' di atas.";

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Optimasi Windows TCP Stack]");
            sb.AppendLine("• autotuninglevel=normal -> " + NativeApi.RunCommandCapture("netsh", "int tcp set global autotuninglevel=normal", 6000));
            sb.AppendLine("• rss=enabled            -> " + NativeApi.RunCommandCapture("netsh", "int tcp set global rss=enabled", 6000));
            sb.AppendLine("• ecncapability=default  -> " + NativeApi.RunCommandCapture("netsh", "int tcp set global ecncapability=default", 6000));
            return sb.ToString().Trim();
        }

        private static string SanitizeInterfaceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string cleaned = name.Replace("\"", "").Replace("\r", "").Replace("\n", "").Replace("\0", "").Trim();
            while (cleaned.EndsWith("\\")) cleaned = cleaned.Substring(0, cleaned.Length - 1);
            return cleaned;
        }

        private static bool IsValidIPv4(string ip)
        {
            IPAddress parsed;
            return !string.IsNullOrWhiteSpace(ip) &&
                   IPAddress.TryParse(ip.Trim(), out parsed) &&
                   parsed.AddressFamily == AddressFamily.InterNetwork;
        }

        public static string SetStaticDns(string interfaceName, string label, string primary, string secondary)
        {
            string safeName = SanitizeInterfaceName(interfaceName);
            if (string.IsNullOrWhiteSpace(safeName))
                return "[DNS] Tidak ada adapter valid yang dipilih.";
            if (!IsValidIPv4(primary) || !IsValidIPv4(secondary))
                return "[DNS] Alamat IPv4 DNS tidak valid.";
            if (!NativeApi.IsAdministrator())
                return "[DNS " + label + "] Perlu izin Administrator. Klik tombol 'Restart sebagai Administrator' di atas.";

            string p1 = primary.Trim();
            string p2 = secondary.Trim();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Set DNS -> " + label + " pada '" + safeName + "']");
            string r1 = NativeApi.RunCommandCapture("netsh", "interface ipv4 set dnsservers name=\"" + safeName + "\" source=static address=" + p1 + " validate=no", 8000);
            string r2 = NativeApi.RunCommandCapture("netsh", "interface ipv4 add dnsservers name=\"" + safeName + "\" address=" + p2 + " index=2 validate=no", 8000);
            string r3 = NativeApi.RunCommandCapture("ipconfig", "/flushdns", 6000);
            sb.AppendLine("Primary   : " + p1 + (string.IsNullOrWhiteSpace(r1) ? " (OK)" : " -> " + r1));
            sb.AppendLine("Secondary : " + p2 + (string.IsNullOrWhiteSpace(r2) ? " (OK)" : " -> " + r2));
            sb.AppendLine("Cache DNS : " + (r3.Contains("Successfully") || r3.Contains("Berhasil") ? "Flushed OK" : r3));
            return sb.ToString().Trim();
        }

        public static string SetDhcpDns(string interfaceName)
        {
            string safeName = SanitizeInterfaceName(interfaceName);
            if (string.IsNullOrWhiteSpace(safeName))
                return "[DNS] Tidak ada adapter valid yang dipilih.";
            if (!NativeApi.IsAdministrator())
                return "[Reset DNS DHCP] Perlu izin Administrator. Klik tombol 'Restart sebagai Administrator' di atas.";

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Reset DNS -> Otomatis (DHCP) pada '" + safeName + "']");
            string r1 = NativeApi.RunCommandCapture("netsh", "interface ipv4 set dnsservers name=\"" + safeName + "\" source=dhcp", 8000);
            string r2 = NativeApi.RunCommandCapture("ipconfig", "/flushdns", 6000);
            sb.AppendLine("Status    : " + (string.IsNullOrWhiteSpace(r1) ? "OK (Otomatis dari Router/ISP)" : r1));
            sb.AppendLine("Cache DNS : " + (r2.Contains("Successfully") || r2.Contains("Berhasil") ? "Flushed OK" : r2));
            return sb.ToString().Trim();
        }

        public static string RenewIp()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Renew IP Address]");
            sb.AppendLine(NativeApi.RunCommandCapture("ipconfig", "/release", 10000));
            sb.AppendLine(NativeApi.RunCommandCapture("ipconfig", "/renew", 15000));
            return sb.ToString().Trim();
        }

        public static string InspectCurrentTcpStatus()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Status TCP Global Windows]");
            sb.AppendLine(NativeApi.RunCommandCapture("netsh", "int tcp show global", 6000));
            return sb.ToString().Trim();
        }

        public static string RunOneClickSafeBoost()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 1-KLIK OPTIMASI AMAN JARINGAN ===");
            sb.AppendLine(FlushDns());
            sb.AppendLine();
            sb.AppendLine(SetWifiPowerMaxPerf());
            sb.AppendLine();
            sb.AppendLine(OptimizeTcpStack());
            sb.AppendLine("=== SELESAI ===");
            return sb.ToString();
        }
    }
}
