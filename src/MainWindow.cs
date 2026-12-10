using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace SpeedTestMax
{
    public class MainWindow : Window
    {
        private class NavItem
        {
            public string Key;
            public Border Root;
            public Border Indicator;
            public TextBlock Icon;
            public TextBlock Label;
            public Color? CustomIconColor;
        }

        private readonly Dictionary<string, NavItem> _navItems = new Dictionary<string, NavItem>();
        private string _activePage = "SpeedTest";
        private bool _sidebarExpanded = true;
        private ColumnDefinition _sidebarCol;
        private TextBlock _lblBrand;
        private Border _watermarkBadge;
        private Border _livePill;
        private TextBlock _pillSsid, _pillRates;
        private TextBlock _pinLabel;
        private Border _pinBtn;

        private readonly ContentControl _pageHost = new ContentControl();
        private readonly SpeedTestView _speedView = new SpeedTestView();
        private readonly LiveMonitorView _liveView = new LiveMonitorView();
        private readonly PingScanView _pingView = new PingScanView();
        private readonly TracerouteView _traceView = new TracerouteView();
        private readonly OptimizerView _optView = new OptimizerView();
        private readonly HistoryView _histView = new HistoryView();

        private readonly NetworkEngine _netEngine = new NetworkEngine();
        private readonly DispatcherTimer _timer = new DispatcherTimer();
        private WifiDetails _latestWifi = new WifiDetails();
        private PublicIpInfo _latestIp = new PublicIpInfo();
        private int _tickCount = 0;
        private volatile bool _queryingWifi = false;
        private bool _scannedWifiOnce = false;

        public MainWindow()
        {
            Title = "SpeedTest Max — Wi-Fi Telemetry & Booster";
            Width = 1180;
            Height = 700;
            MinWidth = 960;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.B_WindowBg;
            Foreground = Theme.B_TextPrimary;
            FontFamily = Theme.UiFont;

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeApi.ApplyWindows11DarkFrame(hwnd);
            };

            Closing += delegate
            {
                _timer.Stop();
                _speedView.StopIfRunning();
                _pingView.StopPing();
                _traceView.StopTrace();
            };

            _speedView.TestCompleted += delegate(SpeedHistoryEntry entry)
            {
                _histView.Prepend(entry);
            };

            BuildShell();
            SwitchPage("SpeedTest");

            // Initial async lookups (Public IP + Wi-Fi details)
            NativeApi.ConfigureHighSpeedHttp();
            RefreshWifiAsync();
            Thread ipThread = new Thread(delegate()
            {
                PublicIpInfo info = NetworkEngine.FetchPublicIpInfo();
                _latestIp = info;
            });
            ipThread.IsBackground = true;
            ipThread.Start();

            // 1-second Task Manager style live sampling
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += OnTick;
            _timer.Start();
            OnTick(null, EventArgs.Empty);
        }

        private void BuildShell()
        {
            Grid outer = new Grid();
            _sidebarCol = new ColumnDefinition { Width = new GridLength(216) };
            outer.ColumnDefinitions.Add(_sidebarCol);
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Windows 11 Navigation Rail
            Border sideBorder = new Border
            {
                Background = Theme.B_SidebarBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(8, 12, 8, 12)
            };

            Grid sideGrid = new Grid();
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hamburger + Brand
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Nav list
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Live pill + pin

            // Top row: hamburger button + brand
            StackPanel topRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };
            Border hamBtn = new Border
            {
                Width = 36,
                Height = 34,
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = "\uE700",
                    FontFamily = Theme.IconFont,
                    FontSize = 14,
                    Foreground = Theme.B_TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            hamBtn.MouseEnter += delegate { hamBtn.Background = Theme.B_CardHover; };
            hamBtn.MouseLeave += delegate { hamBtn.Background = Brushes.Transparent; };
            hamBtn.MouseLeftButtonDown += delegate { ToggleSidebar(); };
            topRow.Children.Add(hamBtn);

            _lblBrand = new TextBlock
            {
                Text = "SpeedTest Max",
                FontFamily = Theme.DisplayFont,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.B_Down,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            topRow.Children.Add(_lblBrand);
            Grid.SetRow(topRow, 0);
            sideGrid.Children.Add(topRow);

            // Nav items
            StackPanel navStack = new StackPanel();
            AddNavItem(navStack, "SpeedTest", "\uEC4A", "SpeedTest Max", Theme.C_DownStroke);
            AddNavItem(navStack, "LiveMonitor", "\uE9D9", "Live Monitor", null);
            AddNavItem(navStack, "PingScan", "\uE701", "Ping & Wi-Fi Scan", null);
            AddNavItem(navStack, "Traceroute", "\uE774", "Traceroute", null);
            navStack.Children.Add(new Border { Height = 1, Background = Theme.B_BorderSoft, Margin = new Thickness(8, 8, 8, 8) });
            AddNavItem(navStack, "Optimizer", "\uE945", "Geber Wi-Fi", Theme.C_Amber);
            AddNavItem(navStack, "History", "\uE81C", "Riwayat Tes", null);

            // Subtle developer watermark below Riwayat Tes
            TextBlock wmText = new TextBlock
            {
                FontSize = 11,
                FontFamily = Theme.UiFont,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            wmText.Inlines.Add(new System.Windows.Documents.Run("dev by ") { Foreground = Theme.Freeze(Color.FromRgb(0x78, 0x82, 0x8E)) });
            wmText.Inlines.Add(new System.Windows.Documents.Run("Abdul Fattah") { Foreground = Theme.Freeze(Color.FromRgb(0x9C, 0xCA, 0xE8)), FontWeight = FontWeights.SemiBold });

            _watermarkBadge = new Border
            {
                Background = Theme.Freeze(Color.FromRgb(0x18, 0x1A, 0x20)),
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(4, 14, 4, 0),
                Padding = new Thickness(8, 6, 8, 6),
                IsHitTestVisible = false,
                Child = wmText
            };
            navStack.Children.Add(_watermarkBadge);

            Grid.SetRow(navStack, 2);
            sideGrid.Children.Add(navStack);

            // Bottom area: mini live status pill + Always on top button
            StackPanel botStack = new StackPanel();

            StackPanel pillContent = new StackPanel();
            _pillSsid = UiHelpers.MakeLabel("Wi-Fi: --", 11, Theme.B_TextSecondary, FontWeights.SemiBold);
            _pillRates = UiHelpers.MakeLabel("↓ 0 bps  ↑ 0 bps", 10.5, Theme.B_Down, FontWeights.Normal);
            _pillRates.FontFamily = Theme.MonoFont;
            _pillRates.Margin = new Thickness(0, 3, 0, 0);
            pillContent.Children.Add(_pillSsid);
            pillContent.Children.Add(_pillRates);

            _livePill = new Border
            {
                Background = Theme.B_GraphBg,
                BorderBrush = Theme.B_BorderSoft,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(2, 0, 2, 8),
                Cursor = Cursors.Hand,
                ToolTip = "Klik untuk buka Live Monitor ala Task Manager",
                Child = pillContent
            };
            _livePill.MouseLeftButtonDown += delegate { SwitchPage("LiveMonitor"); };
            botStack.Children.Add(_livePill);

            // Always on Top toggle
            StackPanel pinRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pinRow.Children.Add(new TextBlock
            {
                Text = "\uE718",
                FontFamily = Theme.IconFont,
                FontSize = 13.5,
                Foreground = Theme.B_TextSecondary,
                Width = 22,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            _pinLabel = UiHelpers.MakeLabel("Always on top: Off", 11.5, Theme.B_TextSecondary, FontWeights.Normal);
            _pinLabel.Margin = new Thickness(8, 0, 0, 0);
            _pinLabel.VerticalAlignment = VerticalAlignment.Center;
            pinRow.Children.Add(_pinLabel);

            _pinBtn = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 7, 8, 7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = pinRow
            };
            _pinBtn.MouseEnter += delegate { _pinBtn.Background = Theme.B_CardHover; };
            _pinBtn.MouseLeave += delegate { _pinBtn.Background = Topmost ? Theme.B_CardSel : Brushes.Transparent; };
            _pinBtn.MouseLeftButtonDown += delegate
            {
                Topmost = !Topmost;
                _pinLabel.Text = Topmost ? "Always on top: On" : "Always on top: Off";
                _pinLabel.Foreground = Topmost ? Theme.B_Down : Theme.B_TextSecondary;
                _pinBtn.Background = Topmost ? Theme.B_CardSel : Brushes.Transparent;
            };
            botStack.Children.Add(_pinBtn);

            Grid.SetRow(botStack, 3);
            sideGrid.Children.Add(botStack);

            sideBorder.Child = sideGrid;
            Grid.SetColumn(sideBorder, 0);
            outer.Children.Add(sideBorder);

            // Right page container
            Border hostWrap = new Border { Background = Theme.B_WindowBg, Child = _pageHost };
            Grid.SetColumn(hostWrap, 1);
            outer.Children.Add(hostWrap);

            Content = outer;
        }

        private void AddNavItem(Panel parent, string key, string glyph, string text, Color? iconColor)
        {
            Grid g = new Grid { Height = 36 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border ind = new Border
            {
                Width = 3,
                Height = 16,
                CornerRadius = new CornerRadius(1.5),
                Background = Theme.B_Down,
                Visibility = Visibility.Hidden,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(ind, 0);
            g.Children.Add(ind);

            TextBlock icon = new TextBlock
            {
                Text = glyph,
                FontFamily = Theme.IconFont,
                FontSize = 15,
                Foreground = iconColor.HasValue ? Theme.Freeze(iconColor.Value) : Theme.B_TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(icon, 1);
            g.Children.Add(icon);

            TextBlock lbl = new TextBlock
            {
                Text = text,
                FontSize = 12.8,
                Foreground = Theme.B_TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(lbl, 2);
            g.Children.Add(lbl);

            Border bd = new Border
            {
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 0, 3),
                Padding = new Thickness(2, 0, 6, 0),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = text,
                Child = g
            };

            string k = key;
            bd.MouseLeftButtonDown += delegate { SwitchPage(k); };
            bd.MouseEnter += delegate { if (_activePage != k) bd.Background = Theme.B_CardHover; };
            bd.MouseLeave += delegate { if (_activePage != k) bd.Background = Brushes.Transparent; };

            parent.Children.Add(bd);
            _navItems[key] = new NavItem
            {
                Key = key,
                Root = bd,
                Indicator = ind,
                Icon = icon,
                Label = lbl,
                CustomIconColor = iconColor
            };
        }

        private void ToggleSidebar()
        {
            _sidebarExpanded = !_sidebarExpanded;
            _sidebarCol.Width = new GridLength(_sidebarExpanded ? 216 : 56);
            _lblBrand.Visibility = _sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
            if (_watermarkBadge != null)
                _watermarkBadge.Visibility = _sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
            _livePill.Visibility = _sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
            _pinLabel.Visibility = _sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
            foreach (NavItem ni in _navItems.Values)
            {
                ni.Label.Visibility = _sidebarExpanded ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void SwitchPage(string key)
        {
            _activePage = key;
            foreach (KeyValuePair<string, NavItem> kv in _navItems)
            {
                bool active = (kv.Key == key);
                kv.Value.Root.Background = active ? Theme.B_CardSel : Brushes.Transparent;
                kv.Value.Indicator.Visibility = active ? Visibility.Visible : Visibility.Hidden;
                kv.Value.Label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }

            if (key == "SpeedTest") _pageHost.Content = _speedView;
            else if (key == "LiveMonitor") _pageHost.Content = _liveView;
            else if (key == "PingScan")
            {
                _pageHost.Content = _pingView;
                if (!_scannedWifiOnce)
                {
                    _scannedWifiOnce = true;
                    _pingView.RunWifiScan();
                }
            }
            else if (key == "Traceroute") _pageHost.Content = _traceView;
            else if (key == "Optimizer") _pageHost.Content = _optView;
            else if (key == "History") _pageHost.Content = _histView;
        }

        private void RefreshWifiAsync()
        {
            if (_queryingWifi) return;
            _queryingWifi = true;
            Thread t = new Thread(delegate()
            {
                try { _latestWifi = NetworkEngine.QueryWifiDetails(); }
                catch { }
                finally { _queryingWifi = false; }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            _tickCount++;
            if (_tickCount % 4 == 0) RefreshWifiAsync();

            List<AdapterTelemetry> adapters = _netEngine.SampleAdapters();
            AdapterTelemetry primary = adapters.Count > 0 ? adapters[0] : null;

            _liveView.UpdateData(adapters, _latestWifi);
            _speedView.UpdateNetworkContext(_latestWifi, primary, _latestIp);
            _optView.UpdateAdapters(adapters);

            if (primary != null)
            {
                if (!string.IsNullOrEmpty(primary.Gateway) && primary.Gateway != "-")
                    _pingView.SetGateway(primary.Gateway);

                string netTitle = (_latestWifi != null && _latestWifi.IsConnected && _latestWifi.Ssid != "-")
                    ? string.Format("{0} ({1}%)", _latestWifi.Ssid, _latestWifi.SignalPercent)
                    : (primary.IsUp ? primary.Name : "Offline");
                _pillSsid.Text = netTitle;
                _pillRates.Text = string.Format("↓ {0}  ↑ {1}",
                    ShortRate(primary.RecvBytesPerSec), ShortRate(primary.SendBytesPerSec));
            }
        }

        private string ShortRate(double bytesPerSec)
        {
            double bps = bytesPerSec * 8.0;
            if (bps >= 1000000.0) return string.Format("{0:F1}M", bps / 1000000.0);
            if (bps >= 1000.0) return string.Format("{0:F0}K", bps / 1000.0);
            return "0";
        }
    }
}
