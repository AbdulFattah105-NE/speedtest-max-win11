using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace SpeedTestMax
{
    public static class UiHelpers
    {
        public static Border MakeCard(UIElement child, Thickness padding)
        {
            return new Border
            {
                Background = Theme.B_CardBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = padding,
                Child = child
            };
        }

        public static TextBlock MakeLabel(string text, double size, Brush brush, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = brush,
                FontWeight = weight,
                FontFamily = Theme.UiFont,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
        }

        public static DataGridTextColumn MakeCol(string header, string bindingPath, double width, bool star)
        {
            DataGridTextColumn col = new DataGridTextColumn();
            col.Header = header;
            col.Binding = new Binding(bindingPath);
            col.Width = star ? new DataGridLength(width, DataGridLengthUnitType.Star) : new DataGridLength(width);
            return col;
        }
    }

    // =========================================================================
    // 1. SPEEDTEST MAX HERO VIEW (Gauge + Task-Manager-style live grid graph)
    // =========================================================================
    public class SpeedTestView : UserControl
    {
        private readonly SpeedTestEngine _engine = new SpeedTestEngine();
        private readonly SpeedGauge _gauge = new SpeedGauge();
        private readonly LiveGraph _graph = new LiveGraph();

        private ComboBox _cmbMode;
        private ComboBox _cmbDur;
        private ComboBox _cmbServer;
        private CheckBox _chkUpload;
        private Button _btnStart;
        private Border _btnUnitMb;
        private Border _btnUnitMB;
        private TextBlock _lblUnitMb;
        private TextBlock _lblUnitMB;
        private bool _useMegaBytes = false;

        // Dedicated MB/s (or Mbps companion) card between gauge & graph
        private TextBlock _mbCardTitle;
        private TextBlock _mbCardTag;
        private TextBlock _mbCardVal;
        private TextBlock _mbCardUnit;
        private TextBlock _mbCardPeak;
        private TextBlock _mbCardDown;
        private TextBlock _mbCardUp;
        private TextBlock _mbCardEta;
        private Border _mbBarFill;
        private Grid _mbBarTrack;

        private Border _progressFill;
        private Grid _progressTrack;
        private TextBlock _lblStatus;
        private TextBlock _lblGraphCeiling;

        private TextBlock _valDown, _subDown;
        private TextBlock _valUp, _subUp;
        private TextBlock _valPing, _subPing;
        private TextBlock _valLoaded, _subLoaded;
        private TextBlock _valJitter, _subJitter;

        private TextBlock _lblNetBadge;
        private TextBlock _lblIpBadge;

        // Bottom 3 info boxes (Quota Used / Quota Upload / Latency & Bufferbloat Insight)
        private TextBlock _qTotalVal, _qTotalSub;
        private TextBlock _qUpVal, _qUpSub;
        private Border _latGradeBadge;
        private TextBlock _latGradeTxt, _latHeadline, _latDetail;
        private Border _tagBrowse, _tagCall, _tagStream, _tagGame;
        private TextBlock _txtBrowse, _txtCall, _txtStream, _txtGame;
        private long _sessionDownBytes = 0;
        private long _sessionUpBytes = 0;

        private string _latestNetName = "Wi-Fi";
        private string _latestPublicIp = "-";
        private SpeedTestProgress _lastProgress = null;
        private SpeedTestConfig _lastCfg = new SpeedTestConfig();

        public event Action<SpeedHistoryEntry> TestCompleted;
        public bool IsTestRunning { get { return _engine.IsRunning; } }

        public SpeedTestView()
        {
            BuildUI();
            RefreshUnitToggleVisual();
            ResetIdleVisuals();
        }

        public void SetUnitMegaBytes(bool useMegaBytes)
        {
            _useMegaBytes = useMegaBytes;
            RefreshUnitToggleVisual();
            if (_lastProgress != null)
                RenderProgress(_lastProgress, _lastCfg, false);
            else
                ResetIdleVisuals();
        }

        private void ResetIdleVisuals()
        {
            _gauge.Update(0, 0, Theme.C_DownStroke, "SIAP TEST", _useMegaBytes ? "MB/s" : "Mbps", _useMegaBytes);
            UpdateCompanionCard(0, 0, 0, 0, 0, 0, Theme.C_DownStroke, "SIAP");
            string unit = _useMegaBytes ? "MB/s" : "Mbps";
            _valDown.Text = "0.00 " + unit;
            _valUp.Text = "0.00 " + unit;
            _lblGraphCeiling.Text = "Maks: Auto (" + unit + ")";
            UpdateBottomInsights(null, false);
        }

        public void StopIfRunning()
        {
            if (_engine.IsRunning) _engine.Cancel();
        }

        public void UpdateNetworkContext(WifiDetails wifi, AdapterTelemetry activeNic, PublicIpInfo ip)
        {
            if (wifi != null && wifi.IsConnected && !string.IsNullOrEmpty(wifi.Ssid) && wifi.Ssid != "-")
            {
                _latestNetName = wifi.Ssid;
                _lblNetBadge.Text = string.Format("Wi-Fi: {0}  ·  Sinyal {1}%  ·  {2} (Ch {3})",
                    wifi.Ssid, wifi.SignalPercent, wifi.Band, wifi.Channel);
            }
            else if (activeNic != null && activeNic.IsUp)
            {
                _latestNetName = activeNic.Name;
                _lblNetBadge.Text = string.Format("{0}: {1}  ·  Link {2:0} Mbps",
                    activeNic.Category, activeNic.Name, activeNic.LinkSpeedMbps);
            }
            else
            {
                _latestNetName = "Offline";
                _lblNetBadge.Text = "Tidak ada koneksi aktif";
            }

            if (ip != null)
            {
                _latestPublicIp = ip.PublicIp;
                string loc = string.IsNullOrEmpty(ip.Location) || ip.Location == "-" ? "" : " (" + ip.Location + ")";
                _lblIpBadge.Text = string.Format("IP Publik: {0}  ·  {1}{2}", ip.PublicIp, ip.Isp, loc);
            }
        }

        private void BuildUI()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid root = new Grid { Margin = new Thickness(20, 12, 20, 14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Title + unit toggle
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Compact WrapPanel toolbar (Start on LEFT!)
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(252) }); // 4: Gauge + MB + Graph
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 6: Progress + status
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 8: 5 metric cards
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 10: Info footer (Wi-Fi + IP)
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 12: 3 bottom cards (Kuota, Upload, Info Latensi)

            // --- Row 0: Clean Title (Left) + Unit Toggle [Mbps | MB/s] (Right) ---
            DockPanel header = new DockPanel { LastChildFill = false };
            StackPanel titleBox = new StackPanel { Orientation = Orientation.Vertical };
            titleBox.Children.Add(UiHelpers.MakeLabel("SpeedTest Max", 21, Theme.B_TextPrimary, FontWeights.SemiBold));
            titleBox.Children.Add(UiHelpers.MakeLabel("Uji kecepatan multi-stream real-time & grafik ala Task Manager (auto-fallback server)", 11.8, Theme.B_TextSecondary, FontWeights.Normal));
            DockPanel.SetDock(titleBox, Dock.Left);
            header.Children.Add(titleBox);

            Border unitToggle = BuildUnitToggle();
            unitToggle.Margin = new Thickness(0);
            DockPanel.SetDock(unitToggle, Dock.Right);
            header.Children.Add(unitToggle);

            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // --- Row 2: Ergonomic WrapPanel Toolbar (Start button right at left, never clipped!) ---
            WrapPanel ctrl = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _btnStart = new Button
            {
                Content = "▶  MULAI TEST",
                Style = (Style)Application.Current.FindResource("AccentButton"),
                Padding = new Thickness(16, 7, 16, 7),
                FontSize = 12.5,
                MinWidth = 128,
                Height = 32,
                Margin = new Thickness(0, 0, 10, 4)
            };
            _btnStart.Click += OnStartStopClick;

            _cmbMode = new ComboBox { Style = (Style)Application.Current.FindResource("DarkComboBox"), Width = 144, Height = 32, Margin = new Thickness(0, 0, 8, 4) };
            _cmbMode.Items.Add("Single (1x Stream)");
            _cmbMode.Items.Add("Normal (4x Stream)");
            _cmbMode.Items.Add("Turbo (8x Stream)");
            _cmbMode.Items.Add("Boost (12x Stream)");
            _cmbMode.Items.Add("GEBER MAX (16x)");
            _cmbMode.SelectedIndex = 2; // Turbo 8x default

            _cmbDur = new ComboBox { Style = (Style)Application.Current.FindResource("DarkComboBox"), Width = 142, Height = 32, Margin = new Thickness(0, 0, 8, 4) };
            _cmbDur.Items.Add("Cepat (8s)");
            _cmbDur.Items.Add("Standar (10s)");
            _cmbDur.Items.Add("Ekstra (16s)");
            _cmbDur.Items.Add("1 Menit");
            _cmbDur.Items.Add("5 Menit");
            _cmbDur.Items.Add("10 Menit");
            _cmbDur.Items.Add("30 Menit");
            _cmbDur.Items.Add("∞ No Limit (Terus)");
            _cmbDur.SelectedIndex = 1;

            _cmbServer = new ComboBox { Style = (Style)Application.Current.FindResource("DarkComboBox"), Width = 152, Height = 32, Margin = new Thickness(0, 0, 10, 4) };
            _cmbServer.Items.Add("Server: Auto (Smart)");
            _cmbServer.Items.Add("Cloudflare Edge");
            _cmbServer.Items.Add("Hetzner Singapore");
            _cmbServer.Items.Add("Vultr Singapore");
            _cmbServer.Items.Add("OVH Global");
            _cmbServer.SelectedIndex = 0;

            _chkUpload = new CheckBox
            {
                Content = "Sertakan Upload",
                IsChecked = true,
                Foreground = Theme.B_TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 4),
                FontSize = 12,
                Cursor = Cursors.Hand
            };

            ctrl.Children.Add(_btnStart);
            ctrl.Children.Add(_cmbMode);
            ctrl.Children.Add(_cmbDur);
            ctrl.Children.Add(_cmbServer);
            ctrl.Children.Add(_chkUpload);

            Border toolbarCard = new Border
            {
                Background = Theme.B_SurfaceBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 3),
                Child = ctrl
            };
            Grid.SetRow(toolbarCard, 2);
            root.Children.Add(toolbarCard);

            // --- Row 4: Hero Gauge (Left) + MB/s Companion Box (Middle) + Task Manager Live Graph (Right) ---
            Grid visualRow = new Grid();
            visualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(244) });
            visualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            visualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
            visualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            visualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border gaugeCard = UiHelpers.MakeCard(_gauge, new Thickness(8));
            Grid.SetColumn(gaugeCard, 0);
            visualRow.Children.Add(gaugeCard);

            Border mbCard = BuildCompanionMbCard();
            Grid.SetColumn(mbCard, 2);
            visualRow.Children.Add(mbCard);

            // Graph Card
            Grid graphInner = new Grid();
            graphInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            graphInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            graphInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel gHead = new DockPanel { LastChildFill = false };
            StackPanel legend = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            legend.Children.Add(UiHelpers.MakeLabel("Grafik Live", 12.2, Theme.B_TextPrimary, FontWeights.SemiBold));
            legend.Children.Add(MakeLegendDot(Theme.C_DownStroke, "Download"));
            legend.Children.Add(MakeLegendDot(Theme.C_UpStroke, "Upload"));
            DockPanel.SetDock(legend, Dock.Left);
            gHead.Children.Add(legend);

            _lblGraphCeiling = UiHelpers.MakeLabel("Maks: Auto", 11.2, Theme.B_TextSecondary, FontWeights.Normal);
            _lblGraphCeiling.VerticalAlignment = VerticalAlignment.Center;
            _lblGraphCeiling.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(_lblGraphCeiling, Dock.Right);
            gHead.Children.Add(_lblGraphCeiling);

            Grid.SetRow(gHead, 0);
            graphInner.Children.Add(gHead);

            _graph.PrimaryColor = Theme.C_DownStroke;
            _graph.SecondaryColor = Theme.C_UpStroke;
            _graph.ShowSecondary = true;
            _graph.SecondaryDashed = false;
            _graph.FillUnderSecondary = true;
            _graph.AutoScale = true;
            _graph.BottomLeftLabel = "Mulai";
            _graph.BottomRightLabel = "Sekarang";
            _graph.Reset(60);

            Grid.SetRow(_graph, 2);
            graphInner.Children.Add(_graph);

            Border graphCard = UiHelpers.MakeCard(graphInner, new Thickness(14, 12, 14, 12));
            Grid.SetColumn(graphCard, 4);
            visualRow.Children.Add(graphCard);

            Grid.SetRow(visualRow, 4);
            root.Children.Add(visualRow);

            // --- Row 6: Slim progress bar + status text ---
            StackPanel progWrap = new StackPanel();
            _progressTrack = new Grid { Height = 6, Background = Theme.Freeze(Color.FromRgb(0x2B, 0x30, 0x3A)), ClipToBounds = true };
            Border trackRounded = new Border { CornerRadius = new CornerRadius(3), Background = Theme.Freeze(Color.FromRgb(0x2B, 0x30, 0x3A)), Child = _progressTrack };
            _progressFill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0,
                CornerRadius = new CornerRadius(3),
                Background = Theme.B_Down
            };
            _progressTrack.Children.Add(_progressFill);
            progWrap.Children.Add(trackRounded);

            _lblStatus = UiHelpers.MakeLabel("Siap menjalankan SpeedTest Max. Klik MULAI TEST — server otomatis beralih jika ada rate limit (429).", 12, Theme.B_TextSecondary, FontWeights.Normal);
            _lblStatus.Margin = new Thickness(2, 6, 0, 0);
            progWrap.Children.Add(_lblStatus);

            Grid.SetRow(progWrap, 6);
            root.Children.Add(progWrap);

            // --- Row 8: 5 Metric Cards ---
            Grid cards = new Grid();
            for (int i = 0; i < 5; i++)
            {
                cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (i < 4) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            }

            cards.Children.Add(BuildMetricCard(0, "DOWNLOAD", Theme.C_DownStroke, out _valDown, out _subDown, "0.00 Mbps", "Peak: -- · 0.0 MB"));
            cards.Children.Add(BuildMetricCard(2, "UPLOAD", Theme.C_UpStroke, out _valUp, out _subUp, "0.00 Mbps", "Peak: -- · 0.0 MB"));
            cards.Children.Add(BuildMetricCard(4, "PING (IDLE)", Theme.C_PingStroke, out _valPing, out _subPing, "-- ms", "Server 1.1.1.1"));
            cards.Children.Add(BuildMetricCard(6, "LOADED PING", Theme.C_Amber, out _valLoaded, out _subLoaded, "-- ms", "↓ -- · ↑ -- ms"));
            cards.Children.Add(BuildMetricCard(8, "JITTER / LOSS", Color.FromRgb(0x38, 0xBD, 0xF8), out _valJitter, out _subJitter, "-- ms", "Loss: --%"));

            Grid.SetRow(cards, 8);
            root.Children.Add(cards);

            // --- Row 10: Footer Context Pill ---
            DockPanel foot = new DockPanel { LastChildFill = false };
            _lblNetBadge = UiHelpers.MakeLabel("Wi-Fi: Mendeteksi...", 11.5, Theme.B_TextSecondary, FontWeights.Medium);
            _lblIpBadge = UiHelpers.MakeLabel("IP Publik: Mendeteksi...", 11.5, Theme.B_TextMuted, FontWeights.Normal);
            DockPanel.SetDock(_lblNetBadge, Dock.Left);
            DockPanel.SetDock(_lblIpBadge, Dock.Right);
            foot.Children.Add(_lblNetBadge);
            foot.Children.Add(_lblIpBadge);

            Border footCard = new Border
            {
                Background = Theme.B_SurfaceBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 7, 12, 7),
                Child = foot
            };
            Grid.SetRow(footCard, 10);
            root.Children.Add(footCard);

            // --- Row 12: 3 Bottom Cards (Kuota Terpakai | Kuota Upload | Info Latensi & Grade) ---
            Grid botRow = BuildBottomInsightRow();
            Grid.SetRow(botRow, 12);
            root.Children.Add(botRow);

            sv.Content = root;
            Content = sv;
        }

        private Grid BuildBottomInsightRow()
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.45, GridUnitType.Star) });

            // Card 1: Total Kuota Terpakai (Download + Total)
            StackPanel q1 = new StackPanel();
            StackPanel q1Top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            q1Top.Children.Add(new Border { Width = 3, Height = 11, CornerRadius = new CornerRadius(1.5), Background = Theme.B_Down, Margin = new Thickness(0, 0, 6, 0) });
            q1Top.Children.Add(UiHelpers.MakeLabel("KUOTA TERPAKAI (TES INI)", 10, Theme.B_TextSecondary, FontWeights.SemiBold));
            q1.Children.Add(q1Top);
            _qTotalVal = UiHelpers.MakeLabel("0.0 MB", 18, Theme.B_TextPrimary, FontWeights.Bold);
            _qTotalVal.FontFamily = Theme.DisplayFont;
            q1.Children.Add(_qTotalVal);
            _qTotalSub = UiHelpers.MakeLabel("↓ Down: 0 B · Sesi total: 0 B", 10.6, Theme.B_TextMuted, FontWeights.Normal);
            _qTotalSub.Margin = new Thickness(0, 3, 0, 0);
            q1.Children.Add(_qTotalSub);
            Border c1 = UiHelpers.MakeCard(q1, new Thickness(12, 9, 12, 9));
            Grid.SetColumn(c1, 0);
            g.Children.Add(c1);

            // Card 2: Kuota Upload
            StackPanel q2 = new StackPanel();
            StackPanel q2Top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            q2Top.Children.Add(new Border { Width = 3, Height = 11, CornerRadius = new CornerRadius(1.5), Background = Theme.B_Up, Margin = new Thickness(0, 0, 6, 0) });
            q2Top.Children.Add(UiHelpers.MakeLabel("KUOTA UPLOAD", 10, Theme.B_TextSecondary, FontWeights.SemiBold));
            q2.Children.Add(q2Top);
            _qUpVal = UiHelpers.MakeLabel("0.0 MB", 18, Theme.B_Up, FontWeights.Bold);
            _qUpVal.FontFamily = Theme.DisplayFont;
            q2.Children.Add(_qUpVal);
            _qUpSub = UiHelpers.MakeLabel("Porsi: 0% · Upload sesi: 0 B", 10.6, Theme.B_TextMuted, FontWeights.Normal);
            _qUpSub.Margin = new Thickness(0, 3, 0, 0);
            q2.Children.Add(_qUpSub);
            Border c2 = UiHelpers.MakeCard(q2, new Thickness(12, 9, 12, 9));
            Grid.SetColumn(c2, 2);
            g.Children.Add(c2);

            // Card 3: Info Latensi & Bufferbloat Grade
            Grid latGrid = new Grid();
            latGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            latGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            latGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _latGradeTxt = new TextBlock
            {
                Text = "--",
                FontSize = 21,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.DisplayFont,
                Foreground = Theme.B_TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel gradeInner = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            gradeInner.Children.Add(_latGradeTxt);
            TextBlock gCap = UiHelpers.MakeLabel("GRADE", 8.2, Theme.B_TextMuted, FontWeights.SemiBold);
            gCap.HorizontalAlignment = HorizontalAlignment.Center;
            gradeInner.Children.Add(gCap);

            _latGradeBadge = new Border
            {
                Width = 54,
                Height = 52,
                CornerRadius = new CornerRadius(8),
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_Border,
                BorderThickness = new Thickness(1.5),
                VerticalAlignment = VerticalAlignment.Center,
                Child = gradeInner
            };
            Grid.SetColumn(_latGradeBadge, 0);
            latGrid.Children.Add(_latGradeBadge);

            StackPanel latRight = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            DockPanel latTop = new DockPanel { LastChildFill = false };
            _latHeadline = UiHelpers.MakeLabel("INFO LATENSI & BUFFERBLOAT — Menunggu hasil tes", 10.8, Theme.B_TextPrimary, FontWeights.SemiBold);
            _latHeadline.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(_latHeadline, Dock.Left);
            latTop.Children.Add(_latHeadline);

            WrapPanel pills = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _tagBrowse = MakeSuitPill("Browsing", out _txtBrowse);
            _tagCall = MakeSuitPill("Video Call", out _txtCall);
            _tagStream = MakeSuitPill("Streaming", out _txtStream);
            _tagGame = MakeSuitPill("Gaming", out _txtGame);
            pills.Children.Add(_tagBrowse);
            pills.Children.Add(_tagCall);
            pills.Children.Add(_tagStream);
            pills.Children.Add(_tagGame);
            DockPanel.SetDock(pills, Dock.Right);
            latTop.Children.Add(pills);
            latRight.Children.Add(latTop);

            _latDetail = new TextBlock
            {
                Text = "Jalankan speedtest untuk melihat lonjakan ping saat beban penuh (bufferbloat) & kelayakan aktivitas.",
                FontSize = 10.8,
                Foreground = Theme.B_TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 0, 0)
            };
            latRight.Children.Add(_latDetail);

            Grid.SetColumn(latRight, 2);
            latGrid.Children.Add(latRight);

            Border c3 = UiHelpers.MakeCard(latGrid, new Thickness(12, 8, 12, 8));
            Grid.SetColumn(c3, 4);
            g.Children.Add(c3);

            return g;
        }

        private Border MakeSuitPill(string label, out TextBlock tb)
        {
            tb = new TextBlock
            {
                Text = label,
                FontSize = 9.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.B_TextMuted
            };
            return new Border
            {
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(4, 0, 0, 0),
                Child = tb
            };
        }

        private void SetPillState(Border bd, TextBlock tb, string label, int level)
        {
            // level: 2 = good (green), 1 = fair (amber), 0 = poor (red), -1 = neutral
            if (level == 2)
            {
                tb.Text = "✓ " + label;
                tb.Foreground = Theme.B_Ping;
                bd.Background = Theme.Freeze(Color.FromRgb(0x16, 0x33, 0x28));
                bd.BorderBrush = Theme.Freeze(Color.FromRgb(0x28, 0x6E, 0x52));
            }
            else if (level == 1)
            {
                tb.Text = "• " + label;
                tb.Foreground = Theme.B_Amber;
                bd.Background = Theme.Freeze(Color.FromRgb(0x30, 0x29, 0x18));
                bd.BorderBrush = Theme.Freeze(Color.FromRgb(0x70, 0x5A, 0x22));
            }
            else if (level == 0)
            {
                tb.Text = "! " + label;
                tb.Foreground = Theme.B_Danger;
                bd.Background = Theme.Freeze(Color.FromRgb(0x36, 0x1D, 0x20));
                bd.BorderBrush = Theme.Freeze(Color.FromRgb(0x7A, 0x32, 0x3A));
            }
            else
            {
                tb.Text = label;
                tb.Foreground = Theme.B_TextMuted;
                bd.Background = Theme.B_GraphBg;
                bd.BorderBrush = Theme.B_BorderSoft;
            }
        }

        private void UpdateBottomInsights(SpeedTestProgress p, bool includeCurrentInSession)
        {
            if (_qTotalVal == null) return;
            long curDown = p != null ? Math.Max(0, p.TotalDownBytes) : 0;
            long curUp = p != null ? Math.Max(0, p.TotalUpBytes) : 0;
            long curTotal = curDown + curUp;

            long dispSessDown = _sessionDownBytes + (includeCurrentInSession ? curDown : 0);
            long dispSessUp = _sessionUpBytes + (includeCurrentInSession ? curUp : 0);
            long dispSessTotal = dispSessDown + dispSessUp;

            _qTotalVal.Text = Theme.FormatBytes(curTotal);
            _qTotalSub.Text = string.Format("↓ Down: {0}  ·  Total sesi: {1}",
                Theme.FormatBytes(curDown), Theme.FormatBytes(dispSessTotal));

            double upShare = curTotal > 0 ? (curUp * 100.0) / curTotal : 0.0;
            _qUpVal.Text = Theme.FormatBytes(curUp);
            _qUpSub.Text = string.Format("Porsi: {0:F0}%  ·  Upload sesi: {1}",
                upShare, Theme.FormatBytes(dispSessUp));

            if (p == null || p.IdlePingMs <= 0)
            {
                _latGradeTxt.Text = "--";
                _latGradeTxt.Foreground = Theme.B_TextSecondary;
                _latGradeBadge.BorderBrush = Theme.B_Border;
                _latGradeBadge.Background = Theme.B_GraphBg;
                _latHeadline.Text = "INFO LATENSI & BUFFERBLOAT — Menunggu hasil tes";
                _latDetail.Text = "Jalankan speedtest untuk melihat lonjakan ping saat beban penuh (bufferbloat) & kelayakan aktivitas.";
                SetPillState(_tagBrowse, _txtBrowse, "Browsing", -1);
                SetPillState(_tagCall, _txtCall, "Video Call", -1);
                SetPillState(_tagStream, _txtStream, "Streaming", -1);
                SetPillState(_tagGame, _txtGame, "Gaming", -1);
                return;
            }

            double idle = p.IdlePingMs;
            double worstLoaded = Math.Max(p.LoadedDownPingMs, p.LoadedUpPingMs);
            double bloat = worstLoaded > 0 ? Math.Max(0.0, worstLoaded - idle) : 0.0;

            string grade;
            Color gCol;
            string bloatDesc;
            if (worstLoaded <= 0)
            {
                grade = idle < 25 ? "A" : (idle < 60 ? "B" : (idle < 100 ? "C" : "D"));
                gCol = idle < 60 ? Theme.C_PingStroke : (idle < 100 ? Theme.C_Amber : Theme.C_Danger);
                bloatDesc = "mengukur loaded ping...";
            }
            else if (bloat < 5 && idle < 40)
            {
                grade = "A+"; gCol = Theme.C_PingStroke; bloatDesc = "Bufferbloat minimal (sangat mulus)";
            }
            else if (bloat < 30)
            {
                grade = "A"; gCol = Theme.C_PingStroke; bloatDesc = "Stabil saat beban penuh";
            }
            else if (bloat < 60)
            {
                grade = "B"; gCol = Theme.C_DownStroke; bloatDesc = "Lonjakan ping ringan";
            }
            else if (bloat < 180)
            {
                grade = "C"; gCol = Theme.C_Amber; bloatDesc = "Bufferbloat sedang saat unduh/upload";
            }
            else if (bloat < 350)
            {
                grade = "D"; gCol = Theme.C_Amber; bloatDesc = "Bufferbloat terasa saat beban penuh";
            }
            else
            {
                grade = "F"; gCol = Theme.C_Danger; bloatDesc = "Lag parah saat bandwidth penuh";
            }

            _latGradeTxt.Text = grade;
            _latGradeTxt.Foreground = Theme.Freeze(gCol);
            _latGradeBadge.BorderBrush = Theme.Freeze(gCol);
            _latGradeBadge.Background = Theme.Freeze(Color.FromArgb(0x2A, gCol.R, gCol.G, gCol.B));

            _latHeadline.Text = "INFO LATENSI — " + bloatDesc;
            if (worstLoaded > 0)
            {
                _latDetail.Text = string.Format("Idle {0:F1} ms → Loaded {1:F0} ms (+{2:F0} ms) · Jitter {3:F1} ms · Loss {4:F0}%. {5}",
                    idle, worstLoaded, bloat, p.JitterMs, p.PacketLossPct,
                    bloat >= 180 ? "Hindari download/upload besar saat gaming atau video call." :
                    (p.PacketLossPct >= 2 ? "Terdeteksi packet loss — cek jarak/sinyal Wi-Fi." : "Koneksi cukup responsif untuk aktivitas harian."));
            }
            else
            {
                _latDetail.Text = string.Format("Ping idle {0:F1} ms · Jitter {1:F1} ms · Loss {2:F0}% — sedang mengukur respons saat beban penuh...",
                    idle, p.JitterMs, p.PacketLossPct);
            }

            // Activity suitability pills
            double down = p.DownloadAvgMbps;
            double up = p.UploadAvgMbps;
            int lvBrowse = (idle < 150 && p.PacketLossPct < 5) ? 2 : 1;
            int lvCall = (idle < 80 && p.JitterMs < 30 && p.PacketLossPct < 2 && (bloat < 150 || worstLoaded <= 0)) ? 2
                       : ((idle < 140 && p.PacketLossPct < 4) ? 1 : 0);
            int lvStream = (down >= 15 || (p.Phase == SpeedPhase.Ping && idle < 100)) ? 2 : (down >= 5 ? 1 : 0);
            int lvGame = (idle < 45 && p.JitterMs < 15 && p.PacketLossPct < 1 && bloat < 50) ? 2
                       : ((idle < 85 && p.JitterMs < 35 && p.PacketLossPct < 2 && bloat < 200) ? 1 : 0);
            if (p.Phase == SpeedPhase.Completed && up > 0 && up < 1.0 && lvCall == 2) lvCall = 1;

            SetPillState(_tagBrowse, _txtBrowse, "Browsing", lvBrowse);
            SetPillState(_tagCall, _txtCall, "Video Call", lvCall);
            SetPillState(_tagStream, _txtStream, "Streaming", lvStream);
            SetPillState(_tagGame, _txtGame, "Gaming", lvGame);
        }

        private Border BuildUnitToggle()
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };

            _lblUnitMb = new TextBlock { Text = "Mbps (mb)", FontSize = 11.2, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _btnUnitMb = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 5, 9, 5),
                Cursor = Cursors.Hand,
                ToolTip = "Tampilkan satuan utama Megabit per detik (Mbps / mb)",
                Child = _lblUnitMb
            };
            _btnUnitMb.MouseLeftButtonDown += delegate { SetUnitMegaBytes(false); };

            _lblUnitMB = new TextBlock { Text = "MB/s (MB)", FontSize = 11.2, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _btnUnitMB = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 5, 9, 5),
                Cursor = Cursors.Hand,
                ToolTip = "Tampilkan satuan utama MegaByte per detik (MB/s / MB — 1 MB/s = 8 Mbps)",
                Child = _lblUnitMB
            };
            _btnUnitMB.MouseLeftButtonDown += delegate { SetUnitMegaBytes(true); };

            sp.Children.Add(_btnUnitMb);
            sp.Children.Add(_btnUnitMB);

            return new Border
            {
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(2),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = sp
            };
        }

        private void RefreshUnitToggleVisual()
        {
            if (_btnUnitMb == null || _btnUnitMB == null) return;
            if (!_useMegaBytes)
            {
                _btnUnitMb.Background = Theme.Freeze(Color.FromRgb(0x21, 0x4A, 0x62));
                _lblUnitMb.Foreground = Theme.B_Down;
                _btnUnitMB.Background = Brushes.Transparent;
                _lblUnitMB.Foreground = Theme.B_TextMuted;
            }
            else
            {
                _btnUnitMB.Background = Theme.Freeze(Color.FromRgb(0x18, 0x45, 0x36));
                _lblUnitMB.Foreground = Theme.B_Ping;
                _btnUnitMb.Background = Brushes.Transparent;
                _lblUnitMb.Foreground = Theme.B_TextMuted;
            }
        }

        private Border BuildCompanionMbCard()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top badge
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Big center readout
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bar
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Down / Up / ETA details
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1 MB/s = 8 Mbps hint

            DockPanel top = new DockPanel { LastChildFill = false };
            _mbCardTitle = UiHelpers.MakeLabel("REAL FILE (MB)", 10.5, Theme.B_Ping, FontWeights.SemiBold);
            _mbCardTag = UiHelpers.MakeLabel("SIAP", 9.8, Theme.B_TextMuted, FontWeights.SemiBold);
            Border tagPill = new Border
            {
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Child = _mbCardTag
            };
            DockPanel.SetDock(_mbCardTitle, Dock.Left);
            DockPanel.SetDock(tagPill, Dock.Right);
            _mbCardTitle.VerticalAlignment = VerticalAlignment.Center;
            top.Children.Add(_mbCardTitle);
            top.Children.Add(tagPill);
            Grid.SetRow(top, 0);
            g.Children.Add(top);

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _mbCardVal = new TextBlock
            {
                Text = "0.00",
                FontSize = 36,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.DisplayFont,
                Foreground = Theme.B_Ping,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _mbCardUnit = UiHelpers.MakeLabel("MB/s  (MegaByte)", 11.5, Theme.B_TextSecondary, FontWeights.Medium);
            _mbCardUnit.HorizontalAlignment = HorizontalAlignment.Center;
            _mbCardPeak = UiHelpers.MakeLabel("PEAK 0.00 MB/s", 10.2, Theme.B_Amber, FontWeights.SemiBold);
            _mbCardPeak.HorizontalAlignment = HorizontalAlignment.Center;
            _mbCardPeak.Margin = new Thickness(0, 6, 0, 0);
            mid.Children.Add(_mbCardVal);
            mid.Children.Add(_mbCardUnit);
            mid.Children.Add(_mbCardPeak);
            Grid.SetRow(mid, 1);
            g.Children.Add(mid);

            _mbBarTrack = new Grid { Height = 5, Background = Theme.Freeze(Color.FromRgb(0x1D, 0x21, 0x29)), ClipToBounds = true };
            _mbBarFill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(2.5), Background = Theme.B_Ping };
            _mbBarTrack.Children.Add(_mbBarFill);
            Border barWrap = new Border { CornerRadius = new CornerRadius(2.5), ClipToBounds = true, Child = _mbBarTrack };
            Grid.SetRow(barWrap, 2);
            g.Children.Add(barWrap);

            Border infoBox = new Border
            {
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 8, 9, 8)
            };
            StackPanel infoStack = new StackPanel();
            _mbCardDown = UiHelpers.MakeLabel("↓ 0.00 MB/s · 0 B", 11, Theme.B_Down, FontWeights.Medium);
            _mbCardDown.FontFamily = Theme.MonoFont;
            _mbCardUp = UiHelpers.MakeLabel("↑ 0.00 MB/s · 0 B", 11, Theme.B_Up, FontWeights.Medium);
            _mbCardUp.FontFamily = Theme.MonoFont;
            _mbCardUp.Margin = new Thickness(0, 3, 0, 0);
            _mbCardEta = UiHelpers.MakeLabel("Unduh 1 GB: --", 10.6, Theme.B_TextSecondary, FontWeights.Normal);
            _mbCardEta.Margin = new Thickness(0, 5, 0, 0);
            infoStack.Children.Add(_mbCardDown);
            infoStack.Children.Add(_mbCardUp);
            infoStack.Children.Add(_mbCardEta);
            infoBox.Child = infoStack;
            Grid.SetRow(infoBox, 4);
            g.Children.Add(infoBox);

            TextBlock hint = UiHelpers.MakeLabel("1 MB/s = 8 Mbps · klik untuk tukar", 9.6, Theme.B_TextMuted, FontWeights.Normal);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            hint.Margin = new Thickness(0, 7, 0, 0);
            Grid.SetRow(hint, 5);
            g.Children.Add(hint);

            Border card = UiHelpers.MakeCard(g, new Thickness(13, 12, 13, 10));
            card.Cursor = Cursors.Hand;
            card.ToolTip = "Klik untuk tukar satuan utama antara Mbps (mb) dan MB/s (MB)";
            card.MouseLeftButtonDown += delegate { SetUnitMegaBytes(!_useMegaBytes); };
            return card;
        }

        private void UpdateCompanionCard(double curMbps, double peakMbps, double downAvgMbps, double upAvgMbps, long downBytes, long upBytes, Color accent, string tag)
        {
            // Companion card ALWAYS shows the opposite unit so both Mbps (mb) and MB/s (MB) are visible side-by-side!
            bool cardIsMB = !_useMegaBytes;
            double v = cardIsMB ? (curMbps / 8.0) : curMbps;
            double pk = cardIsMB ? (peakMbps / 8.0) : peakMbps;
            string uShort = cardIsMB ? "MB/s" : "Mbps";

            _mbCardTitle.Text = cardIsMB ? "KECEPATAN (MB)" : "KECEPATAN (mb)";
            _mbCardTitle.Foreground = cardIsMB ? Theme.B_Ping : Theme.B_Down;
            _mbCardTag.Text = tag;
            _mbCardVal.Text = v >= 100 ? string.Format("{0:F1}", v) : string.Format("{0:F2}", v);
            _mbCardVal.Foreground = cardIsMB ? (accent == Theme.C_UpStroke ? Theme.B_Up : Theme.B_Ping) : Theme.Freeze(accent);
            _mbCardUnit.Text = cardIsMB ? "MB/s  (MegaByte)" : "Mbps  (Megabit)";
            _mbCardPeak.Text = string.Format("PEAK {0:F2} {1}", pk, uShort);

            double dVal = cardIsMB ? (downAvgMbps / 8.0) : downAvgMbps;
            double uVal = cardIsMB ? (upAvgMbps / 8.0) : upAvgMbps;
            _mbCardDown.Text = string.Format("↓ {0:F2} {1} · {2}", dVal, uShort, Theme.FormatBytes(downBytes));
            _mbCardUp.Text = string.Format("↑ {0:F2} {1} · {2}", uVal, uShort, Theme.FormatBytes(upBytes));
            _mbCardEta.Text = "Unduh 1 GB: ≈ " + Theme.FormatEtaForOneGb(downAvgMbps > 0 ? downAvgMbps : curMbps);

            double w = _mbBarTrack.ActualWidth > 0 ? _mbBarTrack.ActualWidth : 170.0;
            double denom = Math.Max(0.1, pk > 0 ? pk : (cardIsMB ? 12.5 : 100.0));
            _mbBarFill.Width = w * Math.Min(1.0, Math.Max(0.0, v / denom));
            _mbBarFill.Background = cardIsMB ? (accent == Theme.C_UpStroke ? Theme.B_Up : Theme.B_Ping) : Theme.Freeze(accent);
        }

        private StackPanel MakeLegendDot(Color c, string text)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            sp.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Theme.Freeze(c), Margin = new Thickness(0, 1, 5, 0) });
            sp.Children.Add(UiHelpers.MakeLabel(text, 11.5, Theme.B_TextSecondary, FontWeights.Normal));
            return sp;
        }

        private Border BuildMetricCard(int col, string title, Color accent, out TextBlock valLbl, out TextBlock subLbl, string initVal, string initSub)
        {
            StackPanel sp = new StackPanel();
            StackPanel top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            top.Children.Add(new Border { Width = 3, Height = 12, CornerRadius = new CornerRadius(1.5), Background = Theme.Freeze(accent), Margin = new Thickness(0, 0, 7, 0) });
            top.Children.Add(UiHelpers.MakeLabel(title, 10.5, Theme.B_TextSecondary, FontWeights.SemiBold));
            sp.Children.Add(top);

            valLbl = new TextBlock
            {
                Text = initVal,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                FontFamily = Theme.DisplayFont,
                Foreground = Theme.B_TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sp.Children.Add(valLbl);

            subLbl = UiHelpers.MakeLabel(initSub, 11, Theme.B_TextMuted, FontWeights.Normal);
            subLbl.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(subLbl);

            Border bd = UiHelpers.MakeCard(sp, new Thickness(13, 11, 13, 11));
            Grid.SetColumn(bd, col);
            return bd;
        }

        private void OnStartStopClick(object sender, RoutedEventArgs e)
        {
            if (_engine.IsRunning)
            {
                _btnStart.IsEnabled = false;
                _btnStart.Content = "Menghentikan...";
                _engine.Cancel();
                return;
            }

            SpeedTestConfig cfg = new SpeedTestConfig();
            int[] streamMap = new int[] { 1, 4, 8, 12, 16 };
            string[] modeNames = new string[] { "Single 1x", "Normal 4x", "Turbo 8x", "Boost 12x", "MAX 16x" };
            int mi = Math.Max(0, Math.Min(4, _cmbMode.SelectedIndex));
            cfg.Streams = streamMap[mi];
            cfg.ModeLabel = modeNames[mi];

            int di = _cmbDur.SelectedIndex;
            if (di == 0)      { cfg.DownloadSeconds = 8;    cfg.UploadSeconds = 6;   cfg.DurationLabel = "8s"; }
            else if (di == 1) { cfg.DownloadSeconds = 10;   cfg.UploadSeconds = 8;   cfg.DurationLabel = "10s"; }
            else if (di == 2) { cfg.DownloadSeconds = 16;   cfg.UploadSeconds = 12;  cfg.DurationLabel = "16s"; }
            else if (di == 3) { cfg.DownloadSeconds = 60;   cfg.UploadSeconds = 30;  cfg.DurationLabel = "1m"; }
            else if (di == 4) { cfg.DownloadSeconds = 300;  cfg.UploadSeconds = 120; cfg.DurationLabel = "5m"; }
            else if (di == 5) { cfg.DownloadSeconds = 600;  cfg.UploadSeconds = 180; cfg.DurationLabel = "10m"; }
            else if (di == 6) { cfg.DownloadSeconds = 1800; cfg.UploadSeconds = 300; cfg.DurationLabel = "30m"; }
            else              { cfg.DownloadSeconds = 0;    cfg.UploadSeconds = 0;   cfg.Unlimited = true; cfg.DurationLabel = "NoLimit"; }

            if (cfg.Unlimited || cfg.DownloadSeconds >= 600)
            {
                string durText = cfg.Unlimited ? "∞ No Limit (nyala terus sampai klik STOP)" : (cfg.DownloadSeconds / 60) + " Menit";
                MessageBoxResult ask = MessageBox.Show(
                    "Mode durasi panjang: " + durText + "\n\n" +
                    "• Dapat menghabiskan kuota besar (ratusan MB hingga beberapa GB).\n" +
                    "• Laptop otomatis dijaga tetap menyala (tidak auto-sleep) selama tes.\n" +
                    "• Kamu bisa klik STOP kapan saja — hasil tetap tersimpan di Riwayat.\n\n" +
                    "Lanjutkan tes sekarang?",
                    "Konfirmasi Durasi Panjang — SpeedTest Max",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (ask != MessageBoxResult.Yes) return;
            }

            cfg.ModeLabel = modeNames[mi] + " · " + cfg.DurationLabel;

            string[] serverKeys = new string[] { "Auto", "Cloudflare", "HetznerSG", "VultrSG", "OVH" };
            int si = Math.Max(0, Math.Min(4, _cmbServer.SelectedIndex));
            cfg.ServerChoice = serverKeys[si];

            cfg.IncludeUpload = (_chkUpload.IsChecked == true);

            // Reset UI for fresh run
            _btnStart.Style = (Style)Application.Current.FindResource("DangerButton");
            _btnStart.Content = "■  STOP";
            _cmbMode.IsEnabled = false;
            _cmbDur.IsEnabled = false;
            _cmbServer.IsEnabled = false;
            _chkUpload.IsEnabled = false;

            string unit = _useMegaBytes ? "MB/s" : "Mbps";
            _lastProgress = null;
            _lastCfg = cfg;
            _valDown.Text = "-- " + unit;
            _subDown.Text = "Menunggu...";
            _valUp.Text = cfg.Unlimited ? "∞ Mode" : (cfg.IncludeUpload ? ("-- " + unit) : "Skip");
            _subUp.Text = cfg.Unlimited ? "Download terus (klik STOP)" : (cfg.IncludeUpload ? "Menunggu..." : "Upload dimatikan");
            _valPing.Text = "-- ms";
            _subPing.Text = "Mengukur...";
            _valLoaded.Text = "-- ms";
            _subLoaded.Text = "Bufferbloat probe";
            _valJitter.Text = "-- ms";
            _subJitter.Text = "Loss: --%";
            _graph.Reset(60);
            _progressFill.Width = 0;
            UpdateCompanionCard(0, 0, 0, 0, 0, 0, Theme.C_PingStroke, "PING");
            UpdateBottomInsights(null, false);

            _engine.StartAsync(cfg, delegate(SpeedTestProgress p)
            {
                Dispatcher.BeginInvoke(new Action(delegate() { RenderProgress(p, cfg, true); }));
            });
        }

        private void RenderProgress(SpeedTestProgress p, SpeedTestConfig cfg, bool saveHistoryIfDone)
        {
            _lastProgress = p;
            _lastCfg = cfg;
            bool mb = _useMegaBytes;
            string uMain = mb ? "MB/s" : "Mbps";
            string uAlt = mb ? "Mbps" : "MB/s";

            if (p.Phase == SpeedPhase.Completed)
            {
                _lblStatus.Text = string.Format("Selesai ({0})! Down {1} (Peak {2}) · Up {3} · Ping {4:F1} ms",
                    p.ActiveServer ?? "Auto",
                    Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, mb),
                    Theme.FormatSpeedFromMbps(p.DownloadPeakMbps, mb),
                    cfg.IncludeUpload ? Theme.FormatSpeedFromMbps(p.UploadAvgMbps, mb) : "Skip",
                    p.IdlePingMs);
            }
            else
            {
                _lblStatus.Text = p.StatusMessage ?? "";
            }

            double trackW = _progressTrack.ActualWidth;
            if (trackW > 0)
                _progressFill.Width = trackW * Math.Max(0.0, Math.Min(1.0, p.ProgressRatio));

            if (p.IdlePingMs > 0)
            {
                _valPing.Text = string.Format("{0:F1} ms", p.IdlePingMs);
                _subPing.Text = p.IdlePingMs < 25 ? "Sangat responsif" : (p.IdlePingMs < 60 ? "Baik / stabil" : (p.IdlePingMs < 110 ? "Cukup" : "Latensi tinggi"));
                _valJitter.Text = string.Format("{0:F1} ms", p.JitterMs);
                _subJitter.Text = string.Format("Packet Loss: {0:F0}%", p.PacketLossPct);
            }

            if (p.Phase == SpeedPhase.Ping)
            {
                _progressFill.Background = Theme.B_Ping;
                _gauge.Update(0, 0, Theme.C_PingStroke, "PING TEST", string.Format("{0:F1} ms", p.IdlePingMs), mb);
                UpdateCompanionCard(0, 0, 0, 0, 0, 0, Theme.C_PingStroke, "PING");
            }
            else if (p.Phase == SpeedPhase.Download)
            {
                _progressFill.Background = Theme.B_Down;
                _gauge.Update(p.CurrentMbps, p.DownloadPeakMbps, Theme.C_DownStroke, "DOWNLOAD " + cfg.Streams + "X", uMain, mb);
                UpdateCompanionCard(p.CurrentMbps, p.DownloadPeakMbps, p.DownloadAvgMbps, p.UploadAvgMbps, p.TotalDownBytes, p.TotalUpBytes, Theme.C_DownStroke, "DOWN");
                _valDown.Text = Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, mb);
                _subDown.Text = string.Format("Peak {0} · {1}",
                    Theme.FormatSpeedFromMbps(p.DownloadPeakMbps, mb), Theme.FormatBytes(p.TotalDownBytes));
            }
            else if (p.Phase == SpeedPhase.Upload)
            {
                _progressFill.Background = Theme.B_Up;
                _gauge.Update(p.CurrentMbps, p.UploadPeakMbps, Theme.C_UpStroke, "UPLOAD " + cfg.Streams + "X", uMain, mb);
                UpdateCompanionCard(p.CurrentMbps, p.UploadPeakMbps, p.DownloadAvgMbps, p.UploadAvgMbps, p.TotalDownBytes, p.TotalUpBytes, Theme.C_UpStroke, "UP");
                _valDown.Text = Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, mb);
                _subDown.Text = string.Format("Peak {0} · {1}",
                    Theme.FormatSpeedFromMbps(p.DownloadPeakMbps, mb), Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, !mb));
                _valUp.Text = Theme.FormatSpeedFromMbps(p.UploadAvgMbps, mb);
                _subUp.Text = string.Format("Peak {0} · {1}",
                    Theme.FormatSpeedFromMbps(p.UploadPeakMbps, mb), Theme.FormatBytes(p.TotalUpBytes));
            }

            if (p.LoadedDownPingMs > 0 || p.LoadedUpPingMs > 0)
            {
                double worst = Math.Max(p.LoadedDownPingMs, p.LoadedUpPingMs);
                _valLoaded.Text = string.Format("{0:F0} ms", worst);
                _subLoaded.Text = string.Format("↓ {0} · ↑ {1} ms",
                    p.LoadedDownPingMs > 0 ? p.LoadedDownPingMs.ToString("F0") : "--",
                    p.LoadedUpPingMs > 0 ? p.LoadedUpPingMs.ToString("F0") : "--");
            }

            if (p.DownSeries.Count >= 2)
            {
                if (mb)
                {
                    List<double> dScaled = new List<double>(p.DownSeries.Count);
                    List<double> uScaled = new List<double>(p.UpSeries.Count);
                    for (int i = 0; i < p.DownSeries.Count; i++) dScaled.Add(p.DownSeries[i] / 8.0);
                    for (int i = 0; i < p.UpSeries.Count; i++) uScaled.Add(p.UpSeries[i] / 8.0);
                    _graph.SetSeries(dScaled, uScaled, p.DividerRatio);
                }
                else
                {
                    _graph.SetSeries(p.DownSeries, p.UpSeries, p.DividerRatio);
                }
                string ceil = Theme.FormatCeilingLabel(_graph.CurrentCeiling, mb);
                _graph.TopRightUnitLabel = ceil;
                _lblGraphCeiling.Text = "Maks: " + ceil;
            }

            if (p.Phase == SpeedPhase.Completed || p.Phase == SpeedPhase.Cancelled || p.Phase == SpeedPhase.Error)
            {
                if (saveHistoryIfDone)
                {
                    _btnStart.IsEnabled = true;
                    _btnStart.Style = (Style)Application.Current.FindResource("AccentButton");
                    _btnStart.Content = "▶  TEST ULANG";
                    _cmbMode.IsEnabled = true;
                    _cmbDur.IsEnabled = true;
                    _cmbServer.IsEnabled = true;
                    _chkUpload.IsEnabled = true;
                }

                if (p.Phase == SpeedPhase.Completed)
                {
                    if (saveHistoryIfDone)
                    {
                        _sessionDownBytes += Math.Max(0, p.TotalDownBytes);
                        _sessionUpBytes += Math.Max(0, p.TotalUpBytes);
                    }
                    _progressFill.Background = Theme.B_Ping;
                    _valDown.Text = Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, mb);
                    _subDown.Text = string.Format("Peak {0} · {1}",
                        Theme.FormatSpeedFromMbps(p.DownloadPeakMbps, mb),
                        Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, !mb));
                    if (cfg.IncludeUpload)
                    {
                        _valUp.Text = Theme.FormatSpeedFromMbps(p.UploadAvgMbps, mb);
                        _subUp.Text = string.Format("Peak {0} · {1}",
                            Theme.FormatSpeedFromMbps(p.UploadPeakMbps, mb),
                            Theme.FormatSpeedFromMbps(p.UploadAvgMbps, !mb));
                    }
                    else
                    {
                        _valUp.Text = "Skip";
                        _subUp.Text = "Upload dimatikan (" + uAlt + ")";
                    }
                    _gauge.Update(p.DownloadAvgMbps, p.DownloadPeakMbps, Theme.C_DownStroke, "HASIL DOWNLOAD", uMain + " (avg)", mb);
                    UpdateCompanionCard(p.DownloadAvgMbps, p.DownloadPeakMbps, p.DownloadAvgMbps, p.UploadAvgMbps, p.TotalDownBytes, p.TotalUpBytes, Theme.C_DownStroke, "HASIL");

                    if (saveHistoryIfDone)
                    {
                        SpeedHistoryEntry entry = new SpeedHistoryEntry();
                        entry.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        entry.NetworkName = _latestNetName;
                        entry.Mode = cfg.ModeLabel;
                        entry.DownloadMbps = p.DownloadAvgMbps;
                        entry.DownloadPeakMbps = p.DownloadPeakMbps;
                        entry.UploadMbps = cfg.IncludeUpload ? p.UploadAvgMbps : 0;
                        entry.UploadPeakMbps = cfg.IncludeUpload ? p.UploadPeakMbps : 0;
                        entry.PingMs = p.IdlePingMs;
                        entry.JitterMs = p.JitterMs;
                        entry.LossPct = p.PacketLossPct;
                        entry.PublicIp = _latestPublicIp;

                        SpeedHistoryStore.Append(entry);
                        if (TestCompleted != null) TestCompleted(entry);
                    }
                }
                else if (p.Phase == SpeedPhase.Error)
                {
                    _progressFill.Background = Theme.B_Danger;
                    _gauge.Update(0, 0, Theme.C_Danger, "ERROR", "Cek koneksi", mb);
                    UpdateCompanionCard(0, 0, 0, 0, 0, 0, Theme.C_Danger, "ERR");
                }
                else
                {
                    if (saveHistoryIfDone)
                    {
                        _sessionDownBytes += Math.Max(0, p.TotalDownBytes);
                        _sessionUpBytes += Math.Max(0, p.TotalUpBytes);
                        if (cfg.Unlimited && p.TotalDownBytes > 0)
                        {
                            SpeedHistoryEntry entry = new SpeedHistoryEntry();
                            entry.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                            entry.NetworkName = _latestNetName;
                            entry.Mode = cfg.ModeLabel;
                            entry.DownloadMbps = p.DownloadAvgMbps;
                            entry.DownloadPeakMbps = p.DownloadPeakMbps;
                            entry.UploadMbps = p.UploadAvgMbps;
                            entry.UploadPeakMbps = p.UploadPeakMbps;
                            entry.PingMs = p.IdlePingMs;
                            entry.JitterMs = p.JitterMs;
                            entry.LossPct = p.PacketLossPct;
                            entry.PublicIp = _latestPublicIp;
                            SpeedHistoryStore.Append(entry);
                            if (TestCompleted != null) TestCompleted(entry);
                        }
                    }
                    string stopTag = cfg.Unlimited ? "SELESAI (∞)" : "DIBATALKAN";
                    _gauge.Update(p.DownloadAvgMbps, p.DownloadPeakMbps, cfg.Unlimited ? Theme.C_PingStroke : Theme.C_Amber, stopTag, uMain, mb);
                    UpdateCompanionCard(p.DownloadAvgMbps, p.DownloadPeakMbps, p.DownloadAvgMbps, p.UploadAvgMbps, p.TotalDownBytes, p.TotalUpBytes, cfg.Unlimited ? Theme.C_PingStroke : Theme.C_Amber, "STOP");
                    if (cfg.Unlimited && p.TotalDownBytes > 0)
                    {
                        _lblStatus.Text = string.Format("No Limit dihentikan ({0}) · Avg Down {1} (Peak {2}) · Total {3} — tersimpan di Riwayat.",
                            p.ActiveServer ?? "Auto",
                            Theme.FormatSpeedFromMbps(p.DownloadAvgMbps, mb),
                            Theme.FormatSpeedFromMbps(p.DownloadPeakMbps, mb),
                            Theme.FormatBytes(p.TotalDownBytes + p.TotalUpBytes));
                    }
                }
            }

            bool isLivePhase = (p.Phase == SpeedPhase.Ping || p.Phase == SpeedPhase.Download || p.Phase == SpeedPhase.Upload);
            UpdateBottomInsights(p, isLivePhase);
        }
    }

    // =========================================================================
    // 2. LIVE MONITOR VIEW (Windows 11 Task Manager -> Performance -> Wi-Fi twin)
    // =========================================================================
    public class LiveMonitorView : UserControl
    {
        private class AdapterCardUI
        {
            public string Id;
            public Border Root;
            public LiveGraph Spark;
            public TextBlock Title;
            public TextBlock Sub;
            public TextBlock Rate;
        }

        private readonly StackPanel _adapterList = new StackPanel();
        private readonly Dictionary<string, AdapterCardUI> _cards = new Dictionary<string, AdapterCardUI>();
        private string _selectedId = null;
        private string _lastKey = "";

        private readonly LiveGraph _mainGraph = new LiveGraph();
        private TextBlock _lblCat, _lblModel, _lblCeiling;
        private TextBlock _valSend, _subSend, _valRecv, _subRecv, _valSession, _valSignal;
        private readonly Rectangle[] _sigBars = new Rectangle[5];
        private readonly Dictionary<string, TextBlock> _specVals = new Dictionary<string, TextBlock>();
        private bool _useMegaBytes = false;
        private Border _lmBtnMb, _lmBtnMB;
        private TextBlock _lmTxtMb, _lmTxtMB;
        private List<AdapterTelemetry> _lastAdapters = null;
        private WifiDetails _lastWifi = null;

        public LiveMonitorView()
        {
            BuildUI();
            RefreshLmToggle();
        }

        public void SetUnitMegaBytes(bool useMegaBytes)
        {
            _useMegaBytes = useMegaBytes;
            RefreshLmToggle();
            if (_lastAdapters != null) UpdateData(_lastAdapters, _lastWifi);
        }

        private void RefreshLmToggle()
        {
            if (_lmBtnMb == null || _lmBtnMB == null) return;
            if (!_useMegaBytes)
            {
                _lmBtnMb.Background = Theme.Freeze(Color.FromRgb(0x21, 0x4A, 0x62));
                _lmTxtMb.Foreground = Theme.B_Down;
                _lmBtnMB.Background = Brushes.Transparent;
                _lmTxtMB.Foreground = Theme.B_TextMuted;
            }
            else
            {
                _lmBtnMB.Background = Theme.Freeze(Color.FromRgb(0x18, 0x45, 0x36));
                _lmTxtMB.Foreground = Theme.B_Ping;
                _lmBtnMb.Background = Brushes.Transparent;
                _lmTxtMb.Foreground = Theme.B_TextMuted;
            }
        }

        private void BuildUI()
        {
            Grid root = new Grid { Margin = new Thickness(18, 16, 22, 18) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Adapter sparkline list
            Grid leftWrap = new Grid();
            leftWrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            leftWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            TextBlock leftTitle = UiHelpers.MakeLabel("Adapter Jaringan", 14, Theme.B_TextPrimary, FontWeights.SemiBold);
            Grid.SetRow(leftTitle, 0);
            leftWrap.Children.Add(leftTitle);

            ScrollViewer leftSv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _adapterList };
            Grid.SetRow(leftSv, 2);
            leftWrap.Children.Add(leftSv);

            Grid.SetColumn(leftWrap, 0);
            root.Children.Add(leftWrap);

            // Vertical divider
            Border sep = new Border { Width = 1, Background = Theme.B_BorderSoft, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetColumn(sep, 1);
            root.Children.Add(sep);

            // Right: Task Manager Performance layout
            ScrollViewer rightSv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid right = new Grid();
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Title + model
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Throughput + ceiling
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(285) }); // 60s grid graph
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 60 seconds ... 0
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Stats + specs

            DockPanel head = new DockPanel { LastChildFill = false };
            _lblCat = UiHelpers.MakeLabel("Wi-Fi", 26, Theme.B_TextPrimary, FontWeights.SemiBold);

            StackPanel headRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4) };
            _lblModel = UiHelpers.MakeLabel("Mendeteksi adapter...", 13.5, Theme.B_TextSecondary, FontWeights.Normal);
            _lblModel.VerticalAlignment = VerticalAlignment.Center;
            _lblModel.Margin = new Thickness(0, 0, 12, 0);

            StackPanel tgSp = new StackPanel { Orientation = Orientation.Horizontal };
            _lmTxtMb = new TextBlock { Text = "Mbps", FontSize = 10.8, FontWeight = FontWeights.SemiBold };
            _lmBtnMb = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 3, 8, 3), Cursor = Cursors.Hand, Child = _lmTxtMb };
            _lmBtnMb.MouseLeftButtonDown += delegate { SetUnitMegaBytes(false); };
            _lmTxtMB = new TextBlock { Text = "MB/s", FontSize = 10.8, FontWeight = FontWeights.SemiBold };
            _lmBtnMB = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 3, 8, 3), Cursor = Cursors.Hand, Child = _lmTxtMB };
            _lmBtnMB.MouseLeftButtonDown += delegate { SetUnitMegaBytes(true); };
            tgSp.Children.Add(_lmBtnMb);
            tgSp.Children.Add(_lmBtnMB);
            Border lmToggle = new Border
            {
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = tgSp
            };

            headRight.Children.Add(_lblModel);
            headRight.Children.Add(lmToggle);
            DockPanel.SetDock(_lblCat, Dock.Left);
            DockPanel.SetDock(headRight, Dock.Right);
            head.Children.Add(_lblCat);
            head.Children.Add(headRight);
            Grid.SetRow(head, 0);
            right.Children.Add(head);

            DockPanel gTop = new DockPanel { LastChildFill = false };
            StackPanel gLeft = new StackPanel { Orientation = Orientation.Horizontal };
            gLeft.Children.Add(UiHelpers.MakeLabel("Throughput", 11.5, Theme.B_TextSecondary, FontWeights.Normal));
            gLeft.Children.Add(UiHelpers.MakeLabel("   (Solid: Receive · Putus-putus: Send)", 11, Theme.B_TextMuted, FontWeights.Normal));
            _lblCeiling = UiHelpers.MakeLabel("10 Mbps", 11.5, Theme.B_TextSecondary, FontWeights.Normal);
            DockPanel.SetDock(gLeft, Dock.Left);
            DockPanel.SetDock(_lblCeiling, Dock.Right);
            gTop.Children.Add(gLeft);
            gTop.Children.Add(_lblCeiling);
            Grid.SetRow(gTop, 2);
            right.Children.Add(gTop);

            _mainGraph.PrimaryColor = Theme.C_DownStroke;
            _mainGraph.SecondaryColor = Theme.C_UpStroke;
            _mainGraph.BorderColor = Color.FromArgb(0xB8, 0x4C, 0xC2, 0xFF);
            _mainGraph.GridColor = Color.FromArgb(0x28, 0x4C, 0xC2, 0xFF);
            _mainGraph.ShowSecondary = true;
            _mainGraph.SecondaryDashed = true;
            _mainGraph.FillUnderSecondary = false;
            _mainGraph.AutoScale = true;
            _mainGraph.Reset(60);
            Grid.SetRow(_mainGraph, 4);
            right.Children.Add(_mainGraph);

            DockPanel gBot = new DockPanel { LastChildFill = false };
            TextBlock t60 = UiHelpers.MakeLabel("60 seconds", 11, Theme.B_TextMuted, FontWeights.Normal);
            TextBlock t0 = UiHelpers.MakeLabel("0", 11, Theme.B_TextMuted, FontWeights.Normal);
            DockPanel.SetDock(t60, Dock.Left);
            DockPanel.SetDock(t0, Dock.Right);
            gBot.Children.Add(t60);
            gBot.Children.Add(t0);
            Grid.SetRow(gBot, 6);
            right.Children.Add(gBot);

            // Bottom stats + details (Task Manager layout)
            Grid bottom = new Grid();
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel bigStats = new StackPanel();
            Grid sendRecv = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            sendRecv.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sendRecv.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Send stat (dashed vertical indicator)
            StackPanel sBox = new StackPanel { Orientation = Orientation.Horizontal };
            Line sDash = new Line { X1 = 1, Y1 = 2, X2 = 1, Y2 = 44, Stroke = Theme.B_Up, StrokeThickness = 2.5, StrokeDashArray = new DoubleCollection { 2, 1.5 }, Margin = new Thickness(0, 2, 9, 0) };
            StackPanel sTxt = new StackPanel();
            sTxt.Children.Add(UiHelpers.MakeLabel("Send", 12, Theme.B_TextSecondary, FontWeights.Normal));
            _valSend = UiHelpers.MakeLabel("0 bps", 19, Theme.B_TextPrimary, FontWeights.SemiBold);
            _subSend = UiHelpers.MakeLabel("0.00 MB/s", 11, Theme.B_TextMuted, FontWeights.Normal);
            sTxt.Children.Add(_valSend);
            sTxt.Children.Add(_subSend);
            sBox.Children.Add(sDash);
            sBox.Children.Add(sTxt);
            Grid.SetColumn(sBox, 0);
            sendRecv.Children.Add(sBox);

            // Receive stat (solid vertical indicator)
            StackPanel rBox = new StackPanel { Orientation = Orientation.Horizontal };
            Border rBar = new Border { Width = 3, Height = 44, CornerRadius = new CornerRadius(1.5), Background = Theme.B_Down, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 9, 0) };
            StackPanel rTxt = new StackPanel();
            rTxt.Children.Add(UiHelpers.MakeLabel("Receive", 12, Theme.B_TextSecondary, FontWeights.Normal));
            _valRecv = UiHelpers.MakeLabel("0 bps", 19, Theme.B_TextPrimary, FontWeights.SemiBold);
            _subRecv = UiHelpers.MakeLabel("0.00 MB/s", 11, Theme.B_TextMuted, FontWeights.Normal);
            rTxt.Children.Add(_valRecv);
            rTxt.Children.Add(_subRecv);
            rBox.Children.Add(rBar);
            rBox.Children.Add(rTxt);
            Grid.SetColumn(rBox, 1);
            sendRecv.Children.Add(rBox);
            bigStats.Children.Add(sendRecv);

            // Session bytes + Signal bar
            StackPanel sesBox = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            sesBox.Children.Add(UiHelpers.MakeLabel("Total Data Sesi Ini", 11.5, Theme.B_TextSecondary, FontWeights.Normal));
            _valSession = UiHelpers.MakeLabel("↓ 0 B  ·  ↑ 0 B", 13.5, Theme.B_TextPrimary, FontWeights.Medium);
            _valSession.Margin = new Thickness(0, 2, 0, 0);
            sesBox.Children.Add(_valSession);
            bigStats.Children.Add(sesBox);

            StackPanel sigWrap = new StackPanel();
            sigWrap.Children.Add(UiHelpers.MakeLabel("Signal strength", 11.5, Theme.B_TextSecondary, FontWeights.Normal));
            StackPanel sigRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 5, 0, 0) };
            for (int i = 0; i < 5; i++)
            {
                Rectangle r = new Rectangle
                {
                    Width = 5,
                    Height = 6 + (i * 4),
                    RadiusX = 1.5,
                    RadiusY = 1.5,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Fill = Theme.B_Border,
                    Margin = new Thickness(0, 0, 3, 0)
                };
                _sigBars[i] = r;
                sigRow.Children.Add(r);
            }
            _valSignal = UiHelpers.MakeLabel("-", 12.5, Theme.B_TextPrimary, FontWeights.SemiBold);
            _valSignal.Margin = new Thickness(8, 0, 0, 0);
            _valSignal.VerticalAlignment = VerticalAlignment.Bottom;
            sigRow.Children.Add(_valSignal);
            sigWrap.Children.Add(sigRow);
            bigStats.Children.Add(sigWrap);

            Grid.SetColumn(bigStats, 0);
            bottom.Children.Add(bigStats);

            // Right specs grid
            Grid specGrid = new Grid();
            specGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(142) });
            specGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            string[] keys = new string[]
            {
                "Adapter name", "Status", "SSID", "Connection type", "Band / Channel",
                "Link speed", "IPv4 address", "Default gateway", "DNS servers", "MAC address", "Security"
            };
            for (int i = 0; i < keys.Length; i++)
            {
                specGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
                TextBlock k = UiHelpers.MakeLabel(keys[i] + ":", 12, Theme.B_TextSecondary, FontWeights.Normal);
                TextBlock v = UiHelpers.MakeLabel("-", 12, Theme.B_TextPrimary, FontWeights.Medium);
                k.VerticalAlignment = VerticalAlignment.Center;
                v.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(k, i); Grid.SetColumn(k, 0);
                Grid.SetRow(v, i); Grid.SetColumn(v, 1);
                specGrid.Children.Add(k);
                specGrid.Children.Add(v);
                _specVals[keys[i]] = v;
            }
            Grid.SetColumn(specGrid, 2);
            bottom.Children.Add(specGrid);

            Grid.SetRow(bottom, 8);
            right.Children.Add(bottom);

            rightSv.Content = right;
            Grid.SetColumn(rightSv, 2);
            root.Children.Add(rightSv);

            Content = root;
        }

        public void UpdateData(List<AdapterTelemetry> adapters, WifiDetails wifi)
        {
            if (adapters == null || adapters.Count == 0) return;
            _lastAdapters = adapters;
            _lastWifi = wifi;

            string key = "";
            for (int i = 0; i < adapters.Count; i++) key += adapters[i].Id + "|";
            if (key != _lastKey)
            {
                _lastKey = key;
                _adapterList.Children.Clear();
                _cards.Clear();
                foreach (AdapterTelemetry a in adapters)
                {
                    AddCard(a);
                }
            }

            if (string.IsNullOrEmpty(_selectedId) || !_cards.ContainsKey(_selectedId))
                _selectedId = adapters[0].Id;

            AdapterTelemetry selected = adapters[0];
            foreach (AdapterTelemetry a in adapters)
            {
                AdapterCardUI ui;
                if (_cards.TryGetValue(a.Id, out ui))
                {
                    bool isSel = (a.Id == _selectedId);
                    ui.Root.Background = isSel ? Theme.B_CardSel : Brushes.Transparent;
                    ui.Root.BorderBrush = isSel ? Theme.B_Border : Brushes.Transparent;
                    ui.Sub.Text = a.IsWifi && wifi != null && wifi.IsConnected ? wifi.Ssid : (a.IsUp ? a.Name : a.Name + " (Off)");
                    ui.Rate.Text = string.Format("S: {0}  R: {1}",
                        CompactRate(a.SendBytesPerSec), CompactRate(a.RecvBytesPerSec));
                    ui.Spark.SetSeries(a.RecvHistoryMbps, a.SendHistoryMbps, -1);
                }
                if (a.Id == _selectedId) selected = a;
            }

            // Update main Task Manager panel
            _lblCat.Text = selected.Category == "Wi-Fi" ? "Wi-Fi" : selected.Name;
            _lblModel.Text = selected.Description;

            _mainGraph.PrimaryColor = selected.IsWifi ? Theme.C_DownStroke : Theme.C_PingStroke;
            _mainGraph.BorderColor = selected.IsWifi
                ? Color.FromArgb(0xB8, 0x4C, 0xC2, 0xFF)
                : Color.FromArgb(0xB8, 0x34, 0xD3, 0x99);
            _mainGraph.GridColor = selected.IsWifi
                ? Color.FromArgb(0x28, 0x4C, 0xC2, 0xFF)
                : Color.FromArgb(0x28, 0x34, 0xD3, 0x99);
            if (_useMegaBytes)
            {
                List<double> rMB = new List<double>(selected.RecvHistoryMbps.Count);
                List<double> sMB = new List<double>(selected.SendHistoryMbps.Count);
                for (int i = 0; i < selected.RecvHistoryMbps.Count; i++) rMB.Add(selected.RecvHistoryMbps[i] / 8.0);
                for (int i = 0; i < selected.SendHistoryMbps.Count; i++) sMB.Add(selected.SendHistoryMbps[i] / 8.0);
                _mainGraph.SetSeries(rMB, sMB, -1);
                _lblCeiling.Text = Theme.FormatCeilingLabel(_mainGraph.CurrentCeiling, true);

                _valSend.Text = Theme.FormatRateBytes(selected.SendBytesPerSec);
                _subSend.Text = Theme.FormatRateBits(selected.SendBytesPerSec);
                _valRecv.Text = Theme.FormatRateBytes(selected.RecvBytesPerSec);
                _subRecv.Text = Theme.FormatRateBits(selected.RecvBytesPerSec);
            }
            else
            {
                _mainGraph.SetSeries(selected.RecvHistoryMbps, selected.SendHistoryMbps, -1);
                _lblCeiling.Text = Theme.FormatCeilingLabel(_mainGraph.CurrentCeiling, false);

                _valSend.Text = Theme.FormatRateBits(selected.SendBytesPerSec);
                _subSend.Text = Theme.FormatRateBytes(selected.SendBytesPerSec);
                _valRecv.Text = Theme.FormatRateBits(selected.RecvBytesPerSec);
                _subRecv.Text = Theme.FormatRateBytes(selected.RecvBytesPerSec);
            }
            _valSession.Text = string.Format("↓ {0}   ·   ↑ {1}",
                Theme.FormatBytes(selected.SessionRecvBytes), Theme.FormatBytes(selected.SessionSendBytes));

            bool showWifi = selected.IsWifi && wifi != null && wifi.IsConnected;
            int sigPct = showWifi ? wifi.SignalPercent : (selected.IsUp ? 100 : 0);
            int lit = sigPct == 0 ? 0 : (int)Math.Ceiling(sigPct / 20.0);
            for (int i = 0; i < 5; i++)
            {
                if (i < lit)
                    _sigBars[i].Fill = sigPct >= 60 ? Theme.B_Ping : (sigPct >= 35 ? Theme.B_Amber : Theme.B_Danger);
                else
                    _sigBars[i].Fill = Theme.B_Border;
            }
            _valSignal.Text = showWifi ? (wifi.SignalPercent + "%") : (selected.IsUp ? "Kabel / Aktif" : "Terputus");

            _specVals["Adapter name"].Text = selected.Name;
            _specVals["Status"].Text = selected.IsUp ? "Connected (Up)" : "Disconnected";
            _specVals["SSID"].Text = showWifi ? wifi.Ssid : "-";
            _specVals["Connection type"].Text = showWifi ? wifi.RadioType : selected.Category;
            _specVals["Band / Channel"].Text = showWifi ? string.Format("{0} (Channel {1})", wifi.Band, wifi.Channel) : "-";
            _specVals["Link speed"].Text = showWifi && wifi.RxRateMbps > 0
                ? string.Format("Rx {0:0.#} / Tx {1:0.#} Mbps", wifi.RxRateMbps, wifi.TxRateMbps)
                : (selected.LinkSpeedMbps > 0 ? string.Format("{0:0.#} Mbps", selected.LinkSpeedMbps) : "-");
            _specVals["IPv4 address"].Text = selected.IPv4;
            _specVals["Default gateway"].Text = selected.Gateway;
            _specVals["DNS servers"].Text = selected.Dns;
            _specVals["MAC address"].Text = selected.MacAddress;
            _specVals["Security"].Text = showWifi ? wifi.Authentication : "-";
        }

        private void AddCard(AdapterTelemetry a)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            LiveGraph sp = new LiveGraph
            {
                Height = 44,
                CompactSparkline = true,
                ShowGrid = false,
                ShowSecondary = true,
                SecondaryDashed = true,
                PrimaryColor = a.IsWifi ? Theme.C_DownStroke : Theme.C_PingStroke,
                SecondaryColor = Theme.C_UpStroke,
                BorderColor = a.IsWifi ? Color.FromArgb(0x90, 0x4C, 0xC2, 0xFF) : Color.FromArgb(0x90, 0x34, 0xD3, 0x99),
                AutoScale = true
            };
            Grid.SetColumn(sp, 0);
            g.Children.Add(sp);

            StackPanel txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock tTitle = UiHelpers.MakeLabel(a.Category, 12.5, Theme.B_TextPrimary, FontWeights.SemiBold);
            TextBlock tSub = UiHelpers.MakeLabel(a.Name, 10.8, Theme.B_TextSecondary, FontWeights.Normal);
            TextBlock tRate = UiHelpers.MakeLabel("S: 0  R: 0", 10.2, Theme.B_TextMuted, FontWeights.Normal);
            txt.Children.Add(tTitle);
            txt.Children.Add(tSub);
            txt.Children.Add(tRate);
            Grid.SetColumn(txt, 2);
            g.Children.Add(txt);

            Border bd = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 8, 8, 8),
                Margin = new Thickness(0, 0, 0, 6),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Transparent,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = g
            };

            string cid = a.Id;
            bd.MouseLeftButtonDown += delegate { _selectedId = cid; };
            bd.MouseEnter += delegate { if (_selectedId != cid) bd.Background = Theme.B_CardHover; };
            bd.MouseLeave += delegate { if (_selectedId != cid) bd.Background = Brushes.Transparent; };

            _adapterList.Children.Add(bd);
            _cards[a.Id] = new AdapterCardUI { Id = a.Id, Root = bd, Spark = sp, Title = tTitle, Sub = tSub, Rate = tRate };
        }

        private string CompactRate(double bytesPerSec)
        {
            double bps = bytesPerSec * 8.0;
            if (bps >= 1000000.0) return string.Format("{0:F1}M", bps / 1000000.0);
            if (bps >= 1000.0) return string.Format("{0:F0}K", bps / 1000.0);
            return "0";
        }
    }

    // =========================================================================
    // 3. PING MONITOR & NEARBY WI-FI SCANNER VIEW
    // =========================================================================
    public class PingScanView : UserControl
    {
        private TextBox _txtHost;
        private Button _btnPing;
        private readonly LiveGraph _pingGraph = new LiveGraph();
        private TextBlock _pLast, _pMin, _pAvg, _pMax, _pJitLoss, _lblPingCeil;

        private volatile bool _pingRunning = false;
        private readonly List<double> _rtts = new List<double>();
        private int _sent = 0;
        private int _lost = 0;
        private string _gatewayIp = "192.168.1.1";

        private Button _btnScan;
        private TextBlock _lblScanStatus;
        private DataGrid _wifiGrid;
        private readonly ObservableCollection<NearbyWifiItem> _wifiItems = new ObservableCollection<NearbyWifiItem>();

        public PingScanView()
        {
            BuildUI();
        }

        public void SetGateway(string gw)
        {
            if (!string.IsNullOrWhiteSpace(gw) && gw != "-")
            {
                string first = gw.Split(',')[0].Trim();
                if (!string.IsNullOrWhiteSpace(first)) _gatewayIp = first;
            }
        }

        public void StopPing()
        {
            _pingRunning = false;
        }

        private void BuildUI()
        {
            Grid root = new Grid { Margin = new Thickness(22, 16, 22, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Title
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Ping controls
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(175) }); // Ping graph
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Ping stats
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Scanner header
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Wi-Fi table

            StackPanel hdr = new StackPanel();
            hdr.Children.Add(UiHelpers.MakeLabel("Ping Live & Scan Wi-Fi Sekitar", 21, Theme.B_TextPrimary, FontWeights.SemiBold));
            hdr.Children.Add(UiHelpers.MakeLabel("Pantau kestabilan latensi real-time + cari channel Wi-Fi 2.4 / 5 GHz yang paling kuat", 12, Theme.B_TextSecondary, FontWeights.Normal));
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            // Ping controls
            StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _txtHost = new TextBox { Style = (Style)Application.Current.FindResource("DarkTextBox"), Text = "1.1.1.1", Width = 170, Margin = new Thickness(0, 0, 8, 0) };
            bar.Children.Add(_txtHost);
            bar.Children.Add(MakeQuickHostBtn("1.1.1.1"));
            bar.Children.Add(MakeQuickHostBtn("8.8.8.8"));
            bar.Children.Add(MakeQuickHostBtn("google.com"));

            Button btnGw = new Button { Content = "Gateway", Style = (Style)Application.Current.FindResource("FluentButton"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 10, 0), FontSize = 11.5 };
            btnGw.Click += delegate { _txtHost.Text = _gatewayIp; };
            bar.Children.Add(btnGw);

            _btnPing = new Button { Content = "▶  Mulai Ping", Style = (Style)Application.Current.FindResource("AccentButton"), Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            _btnPing.Click += OnTogglePing;
            bar.Children.Add(_btnPing);

            Button btnClr = new Button { Content = "Reset", Style = (Style)Application.Current.FindResource("FluentButton"), Padding = new Thickness(10, 6, 10, 6) };
            btnClr.Click += delegate { ResetPingStats(); };
            bar.Children.Add(btnClr);

            _lblPingCeil = UiHelpers.MakeLabel("", 11.5, Theme.B_TextMuted, FontWeights.Normal);
            _lblPingCeil.VerticalAlignment = VerticalAlignment.Center;
            _lblPingCeil.Margin = new Thickness(14, 0, 0, 0);
            bar.Children.Add(_lblPingCeil);

            Grid.SetRow(bar, 2);
            root.Children.Add(bar);

            _pingGraph.PrimaryColor = Theme.C_PingStroke;
            _pingGraph.BorderColor = Color.FromArgb(0xB0, 0x34, 0xD3, 0x99);
            _pingGraph.GridColor = Color.FromArgb(0x28, 0x34, 0xD3, 0x99);
            _pingGraph.ShowSecondary = false;
            _pingGraph.AutoScale = true;
            _pingGraph.BottomLeftLabel = "60 ping terakhir";
            _pingGraph.BottomRightLabel = "ms";
            _pingGraph.Reset(60);
            Grid.SetRow(_pingGraph, 4);
            root.Children.Add(_pingGraph);

            // Ping summary strip
            Grid ps = new Grid();
            for (int i = 0; i < 5; i++)
            {
                ps.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (i < 4) ps.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            }
            ps.Children.Add(MakeMiniStat(0, "TERAKHIR", out _pLast));
            ps.Children.Add(MakeMiniStat(2, "MIN", out _pMin));
            ps.Children.Add(MakeMiniStat(4, "RATA-RATA", out _pAvg));
            ps.Children.Add(MakeMiniStat(6, "MAX", out _pMax));
            ps.Children.Add(MakeMiniStat(8, "JITTER / LOSS", out _pJitLoss));
            Grid.SetRow(ps, 6);
            root.Children.Add(ps);

            // Wi-Fi Scanner Header
            DockPanel scanHdr = new DockPanel { LastChildFill = false };
            StackPanel shLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            shLeft.Children.Add(UiHelpers.MakeLabel("Jaringan Wi-Fi Terdeteksi di Sekitar", 14.5, Theme.B_TextPrimary, FontWeights.SemiBold));
            _lblScanStatus = UiHelpers.MakeLabel("   (Klik Scan untuk memperbarui)", 11.5, Theme.B_TextMuted, FontWeights.Normal);
            shLeft.Children.Add(_lblScanStatus);
            DockPanel.SetDock(shLeft, Dock.Left);
            scanHdr.Children.Add(shLeft);

            _btnScan = new Button { Content = "⟳  Scan Wi-Fi", Style = (Style)Application.Current.FindResource("FluentButton"), Padding = new Thickness(14, 6, 14, 6) };
            _btnScan.Click += delegate { RunWifiScan(); };
            DockPanel.SetDock(_btnScan, Dock.Right);
            scanHdr.Children.Add(_btnScan);
            Grid.SetRow(scanHdr, 8);
            root.Children.Add(scanHdr);

            _wifiGrid = new DataGrid { Style = (Style)Application.Current.FindResource("DarkDataGrid"), ItemsSource = _wifiItems };
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("SSID", "Ssid", 2.0, true));
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("Sinyal", "SignalText", 130, false));
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("Band", "Band", 80, false));
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("Ch", "Channel", 54, false));
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("Radio", "Radio", 92, false));
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("Keamanan", "Auth", 130, false));
            _wifiGrid.Columns.Add(UiHelpers.MakeCol("BSSID", "Bssid", 145, false));
            Grid.SetRow(_wifiGrid, 10);
            root.Children.Add(_wifiGrid);

            Content = root;
        }

        private Button MakeQuickHostBtn(string host)
        {
            Button b = new Button
            {
                Content = host,
                Style = (Style)Application.Current.FindResource("FluentButton"),
                Padding = new Thickness(9, 5, 9, 5),
                Margin = new Thickness(0, 0, 5, 0),
                FontSize = 11.5
            };
            b.Click += delegate { _txtHost.Text = host; };
            return b;
        }

        private Border MakeMiniStat(int col, string title, out TextBlock val)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(UiHelpers.MakeLabel(title, 10, Theme.B_TextMuted, FontWeights.SemiBold));
            val = UiHelpers.MakeLabel("--", 14.5, Theme.B_TextPrimary, FontWeights.SemiBold);
            val.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(val);
            Border bd = UiHelpers.MakeCard(sp, new Thickness(11, 7, 11, 7));
            Grid.SetColumn(bd, col);
            return bd;
        }

        private void ResetPingStats()
        {
            _rtts.Clear();
            _sent = 0;
            _lost = 0;
            _pingGraph.Reset(60);
            _pLast.Text = "--";
            _pMin.Text = "--";
            _pAvg.Text = "--";
            _pMax.Text = "--";
            _pJitLoss.Text = "--";
            _lblPingCeil.Text = "";
        }

        private void OnTogglePing(object sender, RoutedEventArgs e)
        {
            if (_pingRunning)
            {
                _pingRunning = false;
                _btnPing.Style = (Style)Application.Current.FindResource("AccentButton");
                _btnPing.Content = "▶  Mulai Ping";
                return;
            }

            string target = (_txtHost.Text ?? "").Trim();
            if (string.IsNullOrEmpty(target)) target = "1.1.1.1";

            ResetPingStats();
            _pingRunning = true;
            _btnPing.Style = (Style)Application.Current.FindResource("DangerButton");
            _btnPing.Content = "■  Stop Ping";

            Thread t = new Thread(delegate()
            {
                while (_pingRunning)
                {
                    double ms = SpeedTestEngine.MeasureSinglePingMs(target, 1500);
                    Dispatcher.BeginInvoke(new Action(delegate()
                    {
                        _sent++;
                        if (ms >= 0)
                        {
                            _rtts.Add(ms);
                            _pingGraph.Push(ms, 0);
                            _pLast.Text = string.Format("{0:F1} ms", ms);
                            _pLast.Foreground = ms < 35 ? Theme.B_Ping : (ms < 100 ? Theme.B_Amber : Theme.B_Danger);
                        }
                        else
                        {
                            _lost++;
                            _pingGraph.Push(0, 0);
                            _pLast.Text = "Timeout";
                            _pLast.Foreground = Theme.B_Danger;
                        }

                        if (_rtts.Count > 0)
                        {
                            double mn = _rtts[0], mx = _rtts[0], sum = 0;
                            for (int i = 0; i < _rtts.Count; i++)
                            {
                                double v = _rtts[i];
                                if (v < mn) mn = v;
                                if (v > mx) mx = v;
                                sum += v;
                            }
                            double jit = 0;
                            if (_rtts.Count >= 2)
                            {
                                double ds = 0;
                                for (int i = 1; i < _rtts.Count; i++) ds += Math.Abs(_rtts[i] - _rtts[i - 1]);
                                jit = ds / (_rtts.Count - 1);
                            }
                            _pMin.Text = string.Format("{0:F1} ms", mn);
                            _pAvg.Text = string.Format("{0:F1} ms", sum / _rtts.Count);
                            _pMax.Text = string.Format("{0:F1} ms", mx);
                            _pJitLoss.Text = string.Format("{0:F1} ms / {1:F0}%", jit, (_lost * 100.0) / _sent);
                            _pingGraph.TopRightUnitLabel = string.Format("{0:0} ms", _pingGraph.CurrentCeiling);
                            _lblPingCeil.Text = string.Format("Terkirim: {0} · Hilang: {1}", _sent, _lost);
                        }
                    }));
                    Thread.Sleep(750);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public void RunWifiScan()
        {
            _btnScan.IsEnabled = false;
            _lblScanStatus.Text = "   (Memindai jaringan Wi-Fi...)";
            Thread t = new Thread(delegate()
            {
                List<NearbyWifiItem> found = NetworkEngine.ScanNearbyWifi();
                Dispatcher.BeginInvoke(new Action(delegate()
                {
                    _wifiItems.Clear();
                    foreach (NearbyWifiItem it in found) _wifiItems.Add(it);
                    _lblScanStatus.Text = string.Format("   ({0} access point ditemukan · {1})", found.Count, DateTime.Now.ToString("HH:mm:ss"));
                    _btnScan.IsEnabled = true;
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    // =========================================================================
    // 4. WI-FI OPTIMIZER VIEW ("Geber Wi-Fi" — Safe Windows Tuning)
    // =========================================================================
    public class OptimizerView : UserControl
    {
        private ComboBox _cmbAdapter;
        private TextBox _logBox;
        private string _lastAdapterList = "";
        private bool _busy = false;

        public OptimizerView()
        {
            BuildUI();
        }

        public void UpdateAdapters(List<AdapterTelemetry> adapters)
        {
            if (adapters == null) return;
            List<string> names = new List<string>();
            foreach (AdapterTelemetry a in adapters)
            {
                if (!a.IsVirtual) names.Add(a.Name);
            }
            string key = string.Join("|", names.ToArray());
            if (key == _lastAdapterList) return;
            _lastAdapterList = key;

            string prev = _cmbAdapter.SelectedItem as string;
            _cmbAdapter.Items.Clear();
            foreach (string n in names) _cmbAdapter.Items.Add(n);
            if (!string.IsNullOrEmpty(prev) && names.Contains(prev)) _cmbAdapter.SelectedItem = prev;
            else if (_cmbAdapter.Items.Count > 0) _cmbAdapter.SelectedIndex = 0;
        }

        private void BuildUI()
        {
            Grid root = new Grid { Margin = new Thickness(22, 16, 22, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Title + Admin button
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Info disclaimer
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1-Click + Action cards
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // DNS switcher
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Log console

            bool isAdmin = NativeApi.IsAdministrator();

            DockPanel hdr = new DockPanel { LastChildFill = false };
            StackPanel tl = new StackPanel();
            tl.Children.Add(UiHelpers.MakeLabel("Geber Wi-Fi — Optimizer Aman Windows", 21, Theme.B_TextPrimary, FontWeights.SemiBold));
            tl.Children.Add(UiHelpers.MakeLabel("Optimasi pengaturan resmi Windows (power saving Wi-Fi, cache DNS, TCP stack, & DNS cepat)", 12, Theme.B_TextSecondary, FontWeights.Normal));
            DockPanel.SetDock(tl, Dock.Left);
            hdr.Children.Add(tl);

            if (isAdmin)
            {
                Border badge = new Border
                {
                    Background = Theme.Freeze(Color.FromRgb(0x18, 0x36, 0x29)),
                    BorderBrush = Theme.B_Ping,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 6, 12, 6),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = UiHelpers.MakeLabel("✓ Mode Administrator Aktif", 12, Theme.B_Ping, FontWeights.SemiBold)
                };
                DockPanel.SetDock(badge, Dock.Right);
                hdr.Children.Add(badge);
            }
            else
            {
                Button btnElev = new Button
                {
                    Content = "🛡  Restart sebagai Administrator",
                    Style = (Style)Application.Current.FindResource("AmberButton"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                btnElev.Click += delegate
                {
                    if (NativeApi.RestartAsAdministrator()) Application.Current.Shutdown();
                };
                DockPanel.SetDock(btnElev, Dock.Right);
                hdr.Children.Add(btnElev);
            }
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            // Honest notice banner
            Border banner = new Border
            {
                Background = Theme.Freeze(Color.FromRgb(0x27, 0x24, 0x1B)),
                BorderBrush = Theme.Freeze(Color.FromRgb(0x63, 0x51, 0x22)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8, 12, 8),
                Child = new TextBlock
                {
                    Text = "Info: Semua tombol di sini memakai perintah resmi Windows (netsh, powercfg, ipconfig) untuk memaksimalkan sisi laptop & bisa dikembalikan ke default kapan saja. Tidak membobol/melewati limit bandwidth router atau ISP. (Ganti DNS & TCP stack butuh mode Administrator.)",
                    Foreground = Theme.Freeze(Color.FromRgb(0xF6, 0xDC, 0x8E)),
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            Grid.SetRow(banner, 2);
            root.Children.Add(banner);

            // Action Grid (2x2 + hero button)
            StackPanel actWrap = new StackPanel();
            Button btnBoostAll = new Button
            {
                Content = "⚡  1-KLIK OPTIMASI AMAN  (Flush DNS + Wi-Fi Max Performance + TCP Stack)",
                Style = (Style)Application.Current.FindResource("AccentButton"),
                Padding = new Thickness(18, 11, 18, 11),
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 10),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            btnBoostAll.Click += delegate { RunOpt(delegate { return WifiOptimizer.RunOneClickSafeBoost(); }); };
            actWrap.Children.Add(btnBoostAll);

            Grid g2 = new Grid();
            for (int c = 0; c < 4; c++)
            {
                g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < 3) g2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            }
            g2.Children.Add(MakeOptCard(0, "Wi-Fi Max Perf", "Matikan hemat daya kartu Wi-Fi (AC & DC) agar sinyal stabil.",
                "Aktifkan", delegate { RunOpt(WifiOptimizer.SetWifiPowerMaxPerf); },
                "Default", delegate { RunOpt(WifiOptimizer.ResetWifiPowerBalanced); }));

            g2.Children.Add(MakeOptCard(2, "Flush DNS Cache", "Bersihkan cache DNS lama agar lookup web lebih cepat.",
                "Flush DNS", delegate { RunOpt(WifiOptimizer.FlushDns); }, null, null));

            g2.Children.Add(MakeOptCard(4, "TCP Auto-Tuning", "Pastikan TCP autotuning normal & RSS aktif (Admin).",
                "Optimasi TCP", delegate { RunOpt(WifiOptimizer.OptimizeTcpStack); },
                "Cek Status", delegate { RunOpt(WifiOptimizer.InspectCurrentTcpStatus); }));

            g2.Children.Add(MakeOptCard(6, "Renew IP Address", "Lepas & minta ulang IP dari router/DHCP (putus sesaat).",
                "Renew IP", delegate { RunOpt(WifiOptimizer.RenewIp); }, null, null));

            actWrap.Children.Add(g2);
            Grid.SetRow(actWrap, 4);
            root.Children.Add(actWrap);

            // Fast DNS Switcher Card
            StackPanel dnsPanel = new StackPanel();
            DockPanel dnsTop = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 8) };
            StackPanel dtL = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            dtL.Children.Add(UiHelpers.MakeLabel("Quick DNS Switcher", 13.5, Theme.B_TextPrimary, FontWeights.SemiBold));
            dtL.Children.Add(UiHelpers.MakeLabel("   — Pilih adapter lalu klik DNS target (butuh Admin)", 11.5, Theme.B_TextMuted, FontWeights.Normal));
            DockPanel.SetDock(dtL, Dock.Left);
            dnsTop.Children.Add(dtL);

            _cmbAdapter = new ComboBox { Style = (Style)Application.Current.FindResource("DarkComboBox"), Width = 170 };
            _cmbAdapter.Items.Add("Wi-Fi");
            _cmbAdapter.SelectedIndex = 0;
            DockPanel.SetDock(_cmbAdapter, Dock.Right);
            dnsTop.Children.Add(_cmbAdapter);
            dnsPanel.Children.Add(dnsTop);

            WrapPanel dnsBtns = new WrapPanel();
            dnsBtns.Children.Add(MakeDnsBtn("Cloudflare (1.1.1.1)", "1.1.1.1", "1.0.0.1"));
            dnsBtns.Children.Add(MakeDnsBtn("Google (8.8.8.8)", "8.8.8.8", "8.8.4.4"));
            dnsBtns.Children.Add(MakeDnsBtn("Quad9 Security (9.9.9.9)", "9.9.9.9", "149.112.112.112"));
            dnsBtns.Children.Add(MakeDnsBtn("AdGuard DNS (94.140.14.14)", "94.140.14.14", "94.140.15.15"));

            Button btnDhcp = new Button
            {
                Content = "↺  Reset DHCP Otomatis",
                Style = (Style)Application.Current.FindResource("FluentButton"),
                Margin = new Thickness(0, 0, 8, 4),
                Padding = new Thickness(12, 7, 12, 7)
            };
            btnDhcp.Click += delegate
            {
                string nic = _cmbAdapter.SelectedItem as string;
                RunOpt(delegate { return WifiOptimizer.SetDhcpDns(nic); });
            };
            dnsBtns.Children.Add(btnDhcp);
            dnsPanel.Children.Add(dnsBtns);

            Border dnsCard = UiHelpers.MakeCard(dnsPanel, new Thickness(14, 11, 14, 11));
            Grid.SetRow(dnsCard, 6);
            root.Children.Add(dnsCard);

            // Live Log Console
            Grid logWrap = new Grid();
            logWrap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            logWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            logWrap.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel lTop = new DockPanel { LastChildFill = false };
            lTop.Children.Add(UiHelpers.MakeLabel("Log Output Perintah", 12, Theme.B_TextSecondary, FontWeights.SemiBold));
            Button btnClrLog = new Button { Content = "Bersihkan Log", Style = (Style)Application.Current.FindResource("FluentButton"), Padding = new Thickness(9, 3, 9, 3), FontSize = 11 };
            btnClrLog.Click += delegate { _logBox.Clear(); };
            DockPanel.SetDock(btnClrLog, Dock.Right);
            lTop.Children.Add(btnClrLog);
            Grid.SetRow(lTop, 0);
            logWrap.Children.Add(lTop);

            _logBox = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Theme.B_GraphBg,
                Foreground = Theme.Freeze(Color.FromRgb(0xC7, 0xD2, 0xE0)),
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                FontFamily = Theme.MonoFont,
                FontSize = 11.5,
                Padding = new Thickness(10),
                Text = "Siap. Pilih salah satu optimasi di atas untuk melihat hasilnya di sini.\r\n"
            };
            Grid.SetRow(_logBox, 2);
            logWrap.Children.Add(_logBox);

            Grid.SetRow(logWrap, 8);
            root.Children.Add(logWrap);

            Content = root;
        }

        private Border MakeOptCard(int col, string title, string desc, string btn1Text, Action on1, string btn2Text, Action on2)
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock t = UiHelpers.MakeLabel(title, 13, Theme.B_TextPrimary, FontWeights.SemiBold);
            Grid.SetRow(t, 0); g.Children.Add(t);

            TextBlock d = new TextBlock
            {
                Text = desc,
                FontSize = 11.2,
                Foreground = Theme.B_TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 10)
            };
            Grid.SetRow(d, 1); g.Children.Add(d);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal };
            Button b1 = new Button { Content = btn1Text, Style = (Style)Application.Current.FindResource("FluentButton"), Padding = new Thickness(10, 5, 10, 5), FontSize = 11.5 };
            b1.Click += delegate { if (on1 != null) on1(); };
            btns.Children.Add(b1);

            if (!string.IsNullOrEmpty(btn2Text))
            {
                Button b2 = new Button { Content = btn2Text, Style = (Style)Application.Current.FindResource("FluentButton"), Padding = new Thickness(9, 5, 9, 5), FontSize = 11.5, Margin = new Thickness(6, 0, 0, 0) };
                b2.Click += delegate { if (on2 != null) on2(); };
                btns.Children.Add(b2);
            }
            Grid.SetRow(btns, 2); g.Children.Add(btns);

            Border bd = UiHelpers.MakeCard(g, new Thickness(12, 10, 12, 10));
            Grid.SetColumn(bd, col);
            return bd;
        }

        private Button MakeDnsBtn(string label, string p1, string p2)
        {
            Button b = new Button
            {
                Content = label,
                Style = (Style)Application.Current.FindResource("FluentButton"),
                Margin = new Thickness(0, 0, 8, 4),
                Padding = new Thickness(12, 7, 12, 7)
            };
            b.Click += delegate
            {
                string nic = _cmbAdapter.SelectedItem as string;
                RunOpt(delegate { return WifiOptimizer.SetStaticDns(nic, label, p1, p2); });
            };
            return b;
        }

        private void RunOpt(Func<string> action)
        {
            if (_busy) return;
            _busy = true;
            _logBox.AppendText(string.Format("\r\n[{0}] Menjalankan...\r\n", DateTime.Now.ToString("HH:mm:ss")));
            _logBox.ScrollToEnd();

            Thread t = new Thread(delegate()
            {
                string res = "";
                try { res = action(); }
                catch (Exception ex) { res = "[ERROR] " + ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate()
                {
                    _logBox.AppendText(res + "\r\n");
                    _logBox.ScrollToEnd();
                    _busy = false;
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    // =========================================================================
    // 5. HISTORY VIEW (Saved tests, best records, CSV export)
    // =========================================================================
    public class HistoryView : UserControl
    {
        private readonly ObservableCollection<SpeedHistoryEntry> _rows = new ObservableCollection<SpeedHistoryEntry>();
        private TextBlock _lblCount, _lblBestDown, _lblBestUp, _lblBestPing;

        public HistoryView()
        {
            BuildUI();
            Reload();
        }

        public void Reload()
        {
            _rows.Clear();
            List<SpeedHistoryEntry> loaded = SpeedHistoryStore.Load();
            for (int i = loaded.Count - 1; i >= 0; i--) _rows.Add(loaded[i]);
            RefreshSummary();
        }

        public void Prepend(SpeedHistoryEntry e)
        {
            if (e == null) return;
            _rows.Insert(0, e);
            RefreshSummary();
        }

        private void RefreshSummary()
        {
            _lblCount.Text = _rows.Count.ToString();
            if (_rows.Count == 0)
            {
                _lblBestDown.Text = "-- Mbps";
                _lblBestUp.Text = "-- Mbps";
                _lblBestPing.Text = "-- ms";
                return;
            }

            double bd = 0, bu = 0, bp = double.MaxValue;
            foreach (SpeedHistoryEntry e in _rows)
            {
                if (e.DownloadMbps > bd) bd = e.DownloadMbps;
                if (e.UploadMbps > bu) bu = e.UploadMbps;
                if (e.PingMs > 0 && e.PingMs < bp) bp = e.PingMs;
            }
            _lblBestDown.Text = string.Format("{0:F2} Mbps", bd);
            _lblBestUp.Text = bu > 0 ? string.Format("{0:F2} Mbps", bu) : "-- Mbps";
            _lblBestPing.Text = bp < double.MaxValue ? string.Format("{0:F1} ms", bp) : "-- ms";
        }

        private void BuildUI()
        {
            Grid root = new Grid { Margin = new Thickness(22, 16, 22, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel hdr = new DockPanel { LastChildFill = false };
            StackPanel tl = new StackPanel();
            tl.Children.Add(UiHelpers.MakeLabel("Riwayat SpeedTest", 21, Theme.B_TextPrimary, FontWeights.SemiBold));
            tl.Children.Add(UiHelpers.MakeLabel("Disimpan otomatis di %LocalAppData%\\SpeedTestMax", 12, Theme.B_TextSecondary, FontWeights.Normal));
            DockPanel.SetDock(tl, Dock.Left);
            hdr.Children.Add(tl);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnExp = new Button { Content = "Export CSV", Style = (Style)Application.Current.FindResource("FluentButton"), Margin = new Thickness(0, 0, 8, 0) };
            btnExp.Click += OnExportCsv;
            Button btnClr = new Button { Content = "Hapus Semua", Style = (Style)Application.Current.FindResource("FluentButton") };
            btnClr.Click += delegate
            {
                if (_rows.Count == 0) return;
                if (MessageBox.Show("Hapus semua riwayat speedtest?", "SpeedTest Max", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    SpeedHistoryStore.Clear();
                    Reload();
                }
            };
            btns.Children.Add(btnExp);
            btns.Children.Add(btnClr);
            DockPanel.SetDock(btns, Dock.Right);
            hdr.Children.Add(btns);
            Grid.SetRow(hdr, 0);
            root.Children.Add(hdr);

            Grid sum = new Grid();
            for (int i = 0; i < 4; i++)
            {
                sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (i < 3) sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            }
            sum.Children.Add(MakeSumCard(0, "TOTAL TES", Theme.C_TextPrimary, out _lblCount));
            sum.Children.Add(MakeSumCard(2, "REKOR DOWNLOAD", Theme.C_DownStroke, out _lblBestDown));
            sum.Children.Add(MakeSumCard(4, "REKOR UPLOAD", Theme.C_UpStroke, out _lblBestUp));
            sum.Children.Add(MakeSumCard(6, "PING TERENDAH", Theme.C_PingStroke, out _lblBestPing));
            Grid.SetRow(sum, 2);
            root.Children.Add(sum);

            DataGrid dg = new DataGrid { Style = (Style)Application.Current.FindResource("DarkDataGrid"), ItemsSource = _rows };
            dg.Columns.Add(UiHelpers.MakeCol("Waktu", "Timestamp", 142, false));
            dg.Columns.Add(UiHelpers.MakeCol("Jaringan / SSID", "NetworkName", 1.5, true));
            dg.Columns.Add(UiHelpers.MakeCol("Mode", "Mode", 86, false));
            dg.Columns.Add(UiHelpers.MakeCol("Download (mb)", "DownText", 98, false));
            dg.Columns.Add(UiHelpers.MakeCol("Down (MB)", "DownMBText", 86, false));
            dg.Columns.Add(UiHelpers.MakeCol("Peak Down", "DownPeakText", 94, false));
            dg.Columns.Add(UiHelpers.MakeCol("Upload (mb)", "UpText", 92, false));
            dg.Columns.Add(UiHelpers.MakeCol("Up (MB)", "UpMBText", 80, false));
            dg.Columns.Add(UiHelpers.MakeCol("Ping", "PingText", 72, false));
            dg.Columns.Add(UiHelpers.MakeCol("Jitter", "JitterText", 72, false));
            dg.Columns.Add(UiHelpers.MakeCol("Loss", "LossText", 54, false));
            dg.Columns.Add(UiHelpers.MakeCol("IP Publik", "PublicIp", 118, false));
            Grid.SetRow(dg, 4);
            root.Children.Add(dg);

            Content = root;
        }

        private Border MakeSumCard(int col, string title, Color c, out TextBlock val)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(UiHelpers.MakeLabel(title, 10.5, Theme.B_TextMuted, FontWeights.SemiBold));
            val = UiHelpers.MakeLabel("--", 19, Theme.Freeze(c), FontWeights.Bold);
            val.FontFamily = Theme.DisplayFont;
            val.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(val);
            Border bd = UiHelpers.MakeCard(sp, new Thickness(14, 10, 14, 10));
            Grid.SetColumn(bd, col);
            return bd;
        }

        private void OnExportCsv(object sender, RoutedEventArgs e)
        {
            if (_rows.Count == 0)
            {
                MessageBox.Show("Belum ada data riwayat untuk di-export.", "SpeedTest Max", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV File (*.csv)|*.csv",
                FileName = "SpeedTestMax-History-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv"
            };
            if (sfd.ShowDialog() == true)
            {
                try
                {
                    SpeedHistoryStore.ExportCsv(sfd.FileName, _rows);
                    MessageBox.Show("Berhasil disimpan ke:\n" + sfd.FileName, "SpeedTest Max", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Gagal export: " + ex.Message, "SpeedTest Max", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}
