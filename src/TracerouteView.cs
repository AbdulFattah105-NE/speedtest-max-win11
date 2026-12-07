using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SpeedTestMax
{
    public class TraceHopItem
    {
        public int Hop { get; set; }
        public string IpAddress { get; set; }
        public string Hostname { get; set; }
        public string Rtt1 { get; set; }
        public string Rtt2 { get; set; }
        public string Rtt3 { get; set; }
        public double AvgMs { get; set; }
        public string AvgText { get { return AvgMs >= 0 ? string.Format("{0:F1} ms", AvgMs) : "*"; } }
        public int LossPct { get; set; }
        public string LossText { get { return LossPct + "%"; } }
        public string Status { get; set; }
    }

    /// <summary>
    /// Live hop-by-hop ICMP Traceroute view with Task-Manager-style RTT graph and bottleneck summary.
    /// </summary>
    public class TracerouteView : UserControl
    {
        private TextBox _txtHost;
        private ComboBox _cmbMaxHops;
        private CheckBox _chkResolve;
        private Button _btnRun;
        private TextBlock _lblStatus;
        private TextBlock _lblTargetInfo;
        private TextBlock _sumHops, _sumDest, _sumSlowest, _sumAvg;
        private readonly LiveGraph _hopGraph = new LiveGraph();
        private readonly ObservableCollection<TraceHopItem> _hops = new ObservableCollection<TraceHopItem>();
        private DataGrid _grid;

        private volatile bool _running = false;
        private readonly List<double> _hopRtts = new List<double>();

        public TracerouteView()
        {
            BuildUI();
        }

        public void StopTrace()
        {
            _running = false;
        }

        private void BuildUI()
        {
            Grid root = new Grid { Margin = new Thickness(20, 14, 20, 16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Header
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Toolbar
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(132) }); // 4: Hop RTT graph
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 6: 4 Summary cards
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 8: Hop table

            // Row 0: Header
            DockPanel hdr = new DockPanel { LastChildFill = false };
            StackPanel tl = new StackPanel();
            tl.Children.Add(UiHelpers.MakeLabel("Traceroute — Lacak Jalur Hop Jaringan", 21, Theme.B_TextPrimary, FontWeights.SemiBold));
            tl.Children.Add(UiHelpers.MakeLabel("Tampilkan rute router per hop secara real-time (3 probe ICMP/hop) + deteksi lonjakan latensi", 11.8, Theme.B_TextSecondary, FontWeights.Normal));
            DockPanel.SetDock(tl, Dock.Left);
            hdr.Children.Add(tl);

            _lblTargetInfo = UiHelpers.MakeLabel("", 11.5, Theme.B_TextMuted, FontWeights.Medium);
            _lblTargetInfo.VerticalAlignment = VerticalAlignment.Bottom;
            DockPanel.SetDock(_lblTargetInfo, Dock.Right);
            hdr.Children.Add(_lblTargetInfo);
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            // Row 2: WrapPanel Toolbar
            WrapPanel bar = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _btnRun = new Button
            {
                Content = "▶  Mulai Trace",
                Style = (Style)Application.Current.FindResource("AccentButton"),
                Padding = new Thickness(14, 6, 14, 6),
                Height = 31,
                MinWidth = 118,
                Margin = new Thickness(0, 0, 8, 4)
            };
            _btnRun.Click += OnToggleTrace;
            bar.Children.Add(_btnRun);

            _txtHost = new TextBox
            {
                Style = (Style)Application.Current.FindResource("DarkTextBox"),
                Text = "1.1.1.1",
                Width = 165,
                Height = 31,
                Margin = new Thickness(0, 0, 6, 4)
            };
            _txtHost.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && !_running) OnToggleTrace(null, null);
            };
            bar.Children.Add(_txtHost);

            bar.Children.Add(MakeQuickBtn("1.1.1.1"));
            bar.Children.Add(MakeQuickBtn("8.8.8.8"));
            bar.Children.Add(MakeQuickBtn("google.com"));
            bar.Children.Add(MakeQuickBtn("github.com"));

            _cmbMaxHops = new ComboBox
            {
                Style = (Style)Application.Current.FindResource("DarkComboBox"),
                Width = 104,
                Height = 31,
                Margin = new Thickness(4, 0, 8, 4)
            };
            _cmbMaxHops.Items.Add("Max 15 Hop");
            _cmbMaxHops.Items.Add("Max 30 Hop");
            _cmbMaxHops.Items.Add("Max 40 Hop");
            _cmbMaxHops.SelectedIndex = 1;
            bar.Children.Add(_cmbMaxHops);

            _chkResolve = new CheckBox
            {
                Content = "Resolve DNS",
                IsChecked = true,
                Foreground = Theme.B_TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11.8,
                Margin = new Thickness(0, 0, 10, 4),
                Cursor = Cursors.Hand
            };
            bar.Children.Add(_chkResolve);

            Button btnCopy = new Button
            {
                Content = "Copy Hasil",
                Style = (Style)Application.Current.FindResource("FluentButton"),
                Padding = new Thickness(10, 5, 10, 5),
                Height = 31,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 4)
            };
            btnCopy.Click += OnCopyResults;
            bar.Children.Add(btnCopy);

            Border tbCard = new Border
            {
                Background = Theme.B_SurfaceBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 3),
                Child = bar
            };
            Grid.SetRow(tbCard, 2);
            root.Children.Add(tbCard);

            // Row 4: Graph card (RTT per hop)
            Grid gWrap = new Grid();
            gWrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            gWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
            gWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel gHead = new DockPanel { LastChildFill = false };
            TextBlock gTitle = UiHelpers.MakeLabel("Grafik Latensi per Hop (ms)", 11.8, Theme.B_TextPrimary, FontWeights.SemiBold);
            _lblStatus = UiHelpers.MakeLabel("Siap — masukkan domain/IP lalu klik Mulai Trace.", 11.2, Theme.B_TextSecondary, FontWeights.Normal);
            DockPanel.SetDock(gTitle, Dock.Left);
            DockPanel.SetDock(_lblStatus, Dock.Right);
            gHead.Children.Add(gTitle);
            gHead.Children.Add(_lblStatus);
            Grid.SetRow(gHead, 0);
            gWrap.Children.Add(gHead);

            _hopGraph.PrimaryColor = Theme.C_DownStroke;
            _hopGraph.BorderColor = Color.FromArgb(0xB0, 0x4C, 0xC2, 0xFF);
            _hopGraph.GridColor = Color.FromArgb(0x28, 0x4C, 0xC2, 0xFF);
            _hopGraph.ShowSecondary = false;
            _hopGraph.AutoScale = true;
            _hopGraph.BottomLeftLabel = "Hop 1";
            _hopGraph.BottomRightLabel = "Tujuan";
            _hopGraph.Reset(30);
            Grid.SetRow(_hopGraph, 2);
            gWrap.Children.Add(_hopGraph);

            Border gCard = UiHelpers.MakeCard(gWrap, new Thickness(12, 9, 12, 9));
            Grid.SetRow(gCard, 4);
            root.Children.Add(gCard);

            // Row 6: 4 Summary cards
            Grid sum = new Grid();
            for (int i = 0; i < 4; i++)
            {
                sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (i < 3) sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            }
            sum.Children.Add(MakeSum(0, "TOTAL HOP", Theme.C_DownStroke, out _sumHops));
            sum.Children.Add(MakeSum(2, "STATUS TUJUAN", Theme.C_PingStroke, out _sumDest));
            sum.Children.Add(MakeSum(4, "HOP TERLAMBAT (BOTTLENECK)", Theme.C_Amber, out _sumSlowest));
            sum.Children.Add(MakeSum(6, "RTT TUJUAN / AKHIR", Theme.C_UpStroke, out _sumAvg));
            Grid.SetRow(sum, 6);
            root.Children.Add(sum);

            // Row 8: Live Hop Table
            _grid = new DataGrid { Style = (Style)Application.Current.FindResource("DarkDataGrid"), ItemsSource = _hops };
            _grid.Columns.Add(UiHelpers.MakeCol("Hop", "Hop", 48, false));
            _grid.Columns.Add(UiHelpers.MakeCol("IP Address", "IpAddress", 132, false));
            _grid.Columns.Add(UiHelpers.MakeCol("Hostname (Reverse DNS)", "Hostname", 2.0, true));
            _grid.Columns.Add(UiHelpers.MakeCol("RTT 1", "Rtt1", 72, false));
            _grid.Columns.Add(UiHelpers.MakeCol("RTT 2", "Rtt2", 72, false));
            _grid.Columns.Add(UiHelpers.MakeCol("RTT 3", "Rtt3", 72, false));
            _grid.Columns.Add(UiHelpers.MakeCol("Rata-rata", "AvgText", 82, false));
            _grid.Columns.Add(UiHelpers.MakeCol("Loss", "LossText", 54, false));
            _grid.Columns.Add(UiHelpers.MakeCol("Status", "Status", 142, false));
            Grid.SetRow(_grid, 8);
            root.Children.Add(_grid);

            Content = root;
        }

        private Button MakeQuickBtn(string host)
        {
            Button b = new Button
            {
                Content = host,
                Style = (Style)Application.Current.FindResource("FluentButton"),
                Padding = new Thickness(8, 4, 8, 4),
                Height = 31,
                FontSize = 11.2,
                Margin = new Thickness(0, 0, 4, 4)
            };
            b.Click += delegate { _txtHost.Text = host; };
            return b;
        }

        private Border MakeSum(int col, string title, Color c, out TextBlock val)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(UiHelpers.MakeLabel(title, 9.8, Theme.B_TextMuted, FontWeights.SemiBold));
            val = UiHelpers.MakeLabel("--", 13.5, Theme.Freeze(c), FontWeights.SemiBold);
            val.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(val);
            Border bd = UiHelpers.MakeCard(sp, new Thickness(11, 7, 11, 7));
            Grid.SetColumn(bd, col);
            return bd;
        }

        private void OnToggleTrace(object sender, RoutedEventArgs e)
        {
            if (_running)
            {
                _running = false;
                _btnRun.IsEnabled = false;
                _btnRun.Content = "Berhenti...";
                return;
            }

            string target = (_txtHost.Text ?? "").Trim();
            if (string.IsNullOrEmpty(target)) target = "1.1.1.1";
            // Strip http(s):// or path if user pastes a URL
            if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) target = target.Substring(7);
            if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) target = target.Substring(8);
            int slash = target.IndexOf('/');
            if (slash > 0) target = target.Substring(0, slash);
            _txtHost.Text = target;

            int[] hopOpts = new int[] { 15, 30, 40 };
            int maxHops = hopOpts[Math.Max(0, Math.Min(2, _cmbMaxHops.SelectedIndex))];
            bool resolveDns = (_chkResolve.IsChecked == true);

            _hops.Clear();
            _hopRtts.Clear();
            _hopGraph.Reset(maxHops);
            _hopGraph.TopRightUnitLabel = "";
            _sumHops.Text = "0";
            _sumDest.Text = "Melacak...";
            _sumDest.Foreground = Theme.B_Down;
            _sumSlowest.Text = "--";
            _sumAvg.Text = "--";
            _lblTargetInfo.Text = "Target: " + target;
            _lblStatus.Text = "Resolve alamat IP " + target + "...";

            _running = true;
            _btnRun.Style = (Style)Application.Current.FindResource("DangerButton");
            _btnRun.Content = "■  Stop Trace";
            _txtHost.IsEnabled = false;
            _cmbMaxHops.IsEnabled = false;
            _chkResolve.IsEnabled = false;

            Thread worker = new Thread(delegate()
            {
                Stopwatch totalSw = Stopwatch.StartNew();
                bool reached = false;
                int slowestHop = -1;
                double slowestMs = -1;
                double prevValidAvg = -1;
                double lastValidAvg = -1;
                int timeoutStreak = 0;

                try
                {
                    IPAddress destIp = ResolveIPv4(target);
                    if (destIp == null)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate()
                        {
                            _lblStatus.Text = "Gagal resolve hostname: " + target;
                            _sumDest.Text = "Host tidak ditemukan";
                            _sumDest.Foreground = Theme.B_Danger;
                            FinishUi();
                        }));
                        return;
                    }

                    Dispatcher.BeginInvoke(new Action(delegate()
                    {
                        _lblTargetInfo.Text = string.Format("Target: {0} [{1}] · Max {2} hop", target, destIp.ToString(), maxHops);
                    }));

                    byte[] payload = Encoding.ASCII.GetBytes("SpeedTestMax-TraceRoute-Probe-32");
                    using (Ping ping = new Ping())
                    {
                        for (int ttl = 1; ttl <= maxHops && _running; ttl++)
                        {
                            int curTtl = ttl;
                            Dispatcher.BeginInvoke(new Action(delegate()
                            {
                                _lblStatus.Text = string.Format("Melacak hop {0}/{1} menuju {2}...", curTtl, maxHops, destIp);
                            }));

                            string[] rttStr = new string[] { "*", "*", "*" };
                            List<double> valid = new List<double>();
                            IPAddress hopAddr = null;
                            bool hitDest = false;

                            PingOptions opts = new PingOptions(ttl, true);
                            for (int p = 0; p < 3 && _running; p++)
                            {
                                try
                                {
                                    Stopwatch sw = Stopwatch.StartNew();
                                    PingReply rep = ping.Send(destIp, 1200, payload, opts);
                                    sw.Stop();
                                    if (rep != null && (rep.Status == IPStatus.TtlExpired || rep.Status == IPStatus.Success))
                                    {
                                        double ms = rep.RoundtripTime > 0 ? (double)rep.RoundtripTime : Math.Max(0.4, sw.Elapsed.TotalMilliseconds);
                                        rttStr[p] = string.Format("{0:F0} ms", ms);
                                        valid.Add(ms);
                                        if (rep.Address != null && !rep.Address.Equals(IPAddress.Any))
                                            hopAddr = rep.Address;
                                        if (rep.Status == IPStatus.Success || (hopAddr != null && hopAddr.Equals(destIp)))
                                            hitDest = true;
                                    }
                                }
                                catch { }
                            }

                            if (!_running) break;

                            TraceHopItem item = new TraceHopItem();
                            item.Hop = ttl;
                            item.IpAddress = hopAddr != null ? hopAddr.ToString() : "*";
                            item.Hostname = hopAddr != null ? (resolveDns ? TryReverseDns(hopAddr) : "-") : "Request timed out";
                            item.Rtt1 = rttStr[0];
                            item.Rtt2 = rttStr[1];
                            item.Rtt3 = rttStr[2];
                            item.LossPct = (int)Math.Round(((3 - valid.Count) * 100.0) / 3.0);

                            if (valid.Count > 0)
                            {
                                timeoutStreak = 0;
                                double sumMs = 0;
                                for (int k = 0; k < valid.Count; k++) sumMs += valid[k];
                                double avg = sumMs / valid.Count;
                                item.AvgMs = avg;
                                lastValidAvg = avg;

                                double jump = prevValidAvg >= 0 ? (avg - prevValidAvg) : 0;
                                if (avg > slowestMs) { slowestMs = avg; slowestHop = ttl; }

                                if (hitDest) item.Status = "✓ Tujuan tercapai";
                                else if (jump >= 45) item.Status = string.Format("⚠ Lonjakan +{0:F0} ms", jump);
                                else if (item.LossPct > 0) item.Status = "Loss parsial";
                                else item.Status = "OK";

                                prevValidAvg = avg;
                            }
                            else
                            {
                                timeoutStreak++;
                                item.AvgMs = -1;
                                item.Status = "Timeout (*)";
                            }

                            int capSlowHop = slowestHop;
                            double capSlowMs = slowestMs;
                            double capLastAvg = lastValidAvg;
                            bool capHit = hitDest;

                            Dispatcher.BeginInvoke(new Action(delegate()
                            {
                                _hops.Add(item);
                                _hopRtts.Add(item.AvgMs >= 0 ? item.AvgMs : 0.0);
                                if (_hopRtts.Count >= 2)
                                    _hopGraph.SetSeries(_hopRtts, null, -1);
                                else
                                    _hopGraph.Push(item.AvgMs >= 0 ? item.AvgMs : 0.0, 0);

                                _hopGraph.TopRightUnitLabel = string.Format("{0:0} ms", _hopGraph.CurrentCeiling);
                                _hopGraph.BottomRightLabel = "Hop " + item.Hop;
                                _sumHops.Text = item.Hop.ToString() + " hop";
                                if (capSlowHop > 0)
                                    _sumSlowest.Text = string.Format("Hop #{0} ({1:F1} ms)", capSlowHop, capSlowMs);
                                if (capLastAvg >= 0)
                                    _sumAvg.Text = string.Format("{0:F1} ms", capLastAvg);
                                if (capHit)
                                {
                                    _sumDest.Text = "✓ Tercapai";
                                    _sumDest.Foreground = Theme.B_Ping;
                                }
                                if (_hops.Count > 0)
                                    _grid.ScrollIntoView(_hops[_hops.Count - 1]);
                            }));

                            if (hitDest)
                            {
                                reached = true;
                                break;
                            }
                            if (timeoutStreak >= 8 && ttl >= 12)
                                break; // Stop gracefully when route blocks ICMP endlessly
                        }
                    }

                    totalSw.Stop();
                    bool wasStopped = !_running;
                    Dispatcher.BeginInvoke(new Action(delegate()
                    {
                        if (wasStopped)
                        {
                            _lblStatus.Text = "Dihentikan oleh pengguna.";
                            if (!reached) { _sumDest.Text = "Dihentikan"; _sumDest.Foreground = Theme.B_Amber; }
                        }
                        else if (reached)
                        {
                            _lblStatus.Text = string.Format("Selesai! Tujuan tercapai dalam {0} hop ({1:F1} detik).",
                                _hops.Count, totalSw.Elapsed.TotalSeconds);
                        }
                        else
                        {
                            _lblStatus.Text = string.Format("Berhenti di {0} hop ({1:F1} detik) — sebagian router memblokir ICMP.",
                                _hops.Count, totalSw.Elapsed.TotalSeconds);
                            _sumDest.Text = "Sebagian (*)";
                            _sumDest.Foreground = Theme.B_Amber;
                        }
                        FinishUi();
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate()
                    {
                        _lblStatus.Text = "Error traceroute: " + ex.Message;
                        _sumDest.Text = "Error";
                        _sumDest.Foreground = Theme.B_Danger;
                        FinishUi();
                    }));
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void FinishUi()
        {
            _running = false;
            _btnRun.IsEnabled = true;
            _btnRun.Style = (Style)Application.Current.FindResource("AccentButton");
            _btnRun.Content = "▶  Mulai Trace";
            _txtHost.IsEnabled = true;
            _cmbMaxHops.IsEnabled = true;
            _chkResolve.IsEnabled = true;
        }

        private static IPAddress ResolveIPv4(string host)
        {
            IPAddress direct;
            if (IPAddress.TryParse(host, out direct)) return direct;
            try
            {
                IPAddress[] addrs = Dns.GetHostAddresses(host);
                for (int i = 0; i < addrs.Length; i++)
                    if (addrs[i].AddressFamily == AddressFamily.InterNetwork) return addrs[i];
                if (addrs.Length > 0) return addrs[0];
            }
            catch { }
            return null;
        }

        private static string TryReverseDns(IPAddress ip)
        {
            try
            {
                IAsyncResult ar = Dns.BeginGetHostEntry(ip, null, null);
                if (ar.AsyncWaitHandle.WaitOne(450))
                {
                    IPHostEntry entry = Dns.EndGetHostEntry(ar);
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.HostName) && entry.HostName != ip.ToString())
                        return entry.HostName;
                }
            }
            catch { }
            return "-";
        }

        private void OnCopyResults(object sender, RoutedEventArgs e)
        {
            if (_hops.Count == 0) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("SpeedTest Max - Traceroute " + _lblTargetInfo.Text);
            sb.AppendLine("Hop\tIP Address\tHostname\tRTT1\tRTT2\tRTT3\tAvg\tLoss\tStatus");
            foreach (TraceHopItem h in _hops)
            {
                sb.AppendLine(string.Format("{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}",
                    h.Hop, h.IpAddress, h.Hostname, h.Rtt1, h.Rtt2, h.Rtt3, h.AvgText, h.LossText, h.Status));
            }
            try
            {
                Clipboard.SetText(sb.ToString());
                _lblStatus.Text = "Hasil traceroute (" + _hops.Count + " hop) berhasil disalin ke clipboard!";
            }
            catch { }
        }
    }
}
