using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace SpeedTestMax
{
    public static class Theme
    {
        // Windows 11 Task Manager Fluent Dark Palette
        public static readonly Color C_WindowBg    = Color.FromRgb(0x19, 0x1A, 0x1E);
        public static readonly Color C_SidebarBg   = Color.FromRgb(0x1E, 0x20, 0x25);
        public static readonly Color C_SurfaceBg   = Color.FromRgb(0x23, 0x26, 0x2C);
        public static readonly Color C_CardBg      = Color.FromRgb(0x28, 0x2B, 0x33);
        public static readonly Color C_CardHover   = Color.FromRgb(0x31, 0x35, 0x40);
        public static readonly Color C_CardSel     = Color.FromRgb(0x34, 0x3A, 0x47);
        public static readonly Color C_GraphBg     = Color.FromRgb(0x15, 0x17, 0x1B);
        public static readonly Color C_Border      = Color.FromRgb(0x38, 0x3C, 0x46);
        public static readonly Color C_BorderSoft  = Color.FromRgb(0x2E, 0x32, 0x3B);

        public static readonly Color C_TextPrimary   = Color.FromRgb(0xF3, 0xF5, 0xF8);
        public static readonly Color C_TextSecondary = Color.FromRgb(0xA4, 0xAC, 0xBA);
        public static readonly Color C_TextMuted     = Color.FromRgb(0x76, 0x7E, 0x8D);

        // Telemetry Accent Colors
        public static readonly Color C_DownStroke  = Color.FromRgb(0x4C, 0xC2, 0xFF); // Windows 11 Cyan
        public static readonly Color C_DownFill    = Color.FromArgb(0x40, 0x4C, 0xC2, 0xFF);
        public static readonly Color C_UpStroke    = Color.FromRgb(0xC0, 0x84, 0xFC); // Vivid Violet
        public static readonly Color C_UpFill      = Color.FromArgb(0x38, 0xC0, 0x84, 0xFC);
        public static readonly Color C_PingStroke  = Color.FromRgb(0x34, 0xD3, 0x99); // Emerald
        public static readonly Color C_PingFill    = Color.FromArgb(0x38, 0x34, 0xD3, 0x99);
        public static readonly Color C_Amber       = Color.FromRgb(0xFB, 0xBF, 0x24); // Amber / Boost
        public static readonly Color C_Danger      = Color.FromRgb(0xF8, 0x71, 0x71); // Coral Red
        public static readonly Color C_WifiStroke  = Color.FromRgb(0xEC, 0x6A, 0x9E); // TaskMgr Wi-Fi Rose-Pink option

        // Frozen Brushes
        public static readonly SolidColorBrush B_WindowBg    = Freeze(C_WindowBg);
        public static readonly SolidColorBrush B_SidebarBg   = Freeze(C_SidebarBg);
        public static readonly SolidColorBrush B_SurfaceBg   = Freeze(C_SurfaceBg);
        public static readonly SolidColorBrush B_CardBg      = Freeze(C_CardBg);
        public static readonly SolidColorBrush B_CardHover   = Freeze(C_CardHover);
        public static readonly SolidColorBrush B_CardSel     = Freeze(C_CardSel);
        public static readonly SolidColorBrush B_GraphBg     = Freeze(C_GraphBg);
        public static readonly SolidColorBrush B_Border      = Freeze(C_Border);
        public static readonly SolidColorBrush B_BorderSoft  = Freeze(C_BorderSoft);

        public static readonly SolidColorBrush B_TextPrimary   = Freeze(C_TextPrimary);
        public static readonly SolidColorBrush B_TextSecondary = Freeze(C_TextSecondary);
        public static readonly SolidColorBrush B_TextMuted     = Freeze(C_TextMuted);

        public static readonly SolidColorBrush B_Down   = Freeze(C_DownStroke);
        public static readonly SolidColorBrush B_Up     = Freeze(C_UpStroke);
        public static readonly SolidColorBrush B_Ping   = Freeze(C_PingStroke);
        public static readonly SolidColorBrush B_Amber  = Freeze(C_Amber);
        public static readonly SolidColorBrush B_Danger = Freeze(C_Danger);

        // Windows 11 Fonts with automatic Windows 10 Fallback
        public static readonly FontFamily UiFont      = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily MonoFont    = new FontFamily("Cascadia Mono, Consolas, Courier New");
        public static readonly FontFamily IconFont    = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public static SolidColorBrush Freeze(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static string FormatRateBits(double bytesPerSec)
        {
            double bps = bytesPerSec * 8.0;
            if (bps < 0) bps = 0;
            if (bps >= 1000000000.0) return string.Format("{0:F2} Gbps", bps / 1000000000.0);
            if (bps >= 1000000.0) return string.Format("{0:F2} Mbps", bps / 1000000.0);
            if (bps >= 1000.0) return string.Format("{0:F1} Kbps", bps / 1000.0);
            return string.Format("{0:F0} bps", bps);
        }

        public static string FormatRateBytes(double bytesPerSec)
        {
            double b = bytesPerSec;
            if (b < 0) b = 0;
            if (b >= 1000000000.0) return string.Format("{0:F2} GB/s", b / 1000000000.0);
            if (b >= 1000000.0) return string.Format("{0:F2} MB/s", b / 1000000.0);
            if (b >= 1000.0) return string.Format("{0:F1} KB/s", b / 1000.0);
            return string.Format("{0:F0} B/s", b);
        }

        public static string FormatSpeedFromMbps(double mbps, bool useMegaBytes)
        {
            double v = Math.Max(0.0, mbps);
            if (useMegaBytes)
            {
                double mbs = v / 8.0;
                if (mbs >= 100.0) return string.Format("{0:F1} MB/s", mbs);
                return string.Format("{0:F2} MB/s", mbs);
            }
            if (v >= 100.0) return string.Format("{0:F1} Mbps", v);
            return string.Format("{0:F2} Mbps", v);
        }

        public static string FormatCeilingLabel(double value, bool useMegaBytes)
        {
            if (useMegaBytes)
            {
                if (value >= 1000.0) return string.Format("{0:0.##} GB/s", value / 1000.0);
                if (value >= 1.0) return string.Format("{0:0.##} MB/s", value);
                return string.Format("{0:0} KB/s", value * 1000.0);
            }
            return FormatCeilingLabel(value);
        }

        public static string FormatEtaForOneGb(double mbps)
        {
            double mbs = mbps / 8.0;
            if (mbs < 0.05) return "--";
            double sec = 1000.0 / mbs;
            if (sec < 60.0) return string.Format("{0:0} dtk", sec);
            int mins = (int)(sec / 60.0);
            int remSec = (int)(sec % 60.0);
            if (mins < 60) return string.Format("{0}m {1}d", mins, remSec);
            int hrs = mins / 60;
            int remMin = mins % 60;
            return string.Format("{0}j {1}m", hrs, remMin);
        }

        public static string FormatBytes(long bytes)
        {
            double b = bytes;
            if (b < 0) b = 0;
            if (b >= 1073741824.0) return string.Format("{0:F2} GB", b / 1073741824.0);
            if (b >= 1048576.0) return string.Format("{0:F1} MB", b / 1048576.0);
            if (b >= 1024.0) return string.Format("{0:F1} KB", b / 1024.0);
            return string.Format("{0:F0} B", b);
        }

        public static double NiceCeilingMbps(double rawMax)
        {
            double[] steps = new double[]
            {
                0.1, 0.25, 0.5, 1, 2, 5, 10, 15, 25, 50, 75, 100, 150, 250, 500, 1000, 2500, 5000, 10000
            };
            double target = Math.Max(0.08, rawMax * 1.18);
            for (int i = 0; i < steps.Length; i++)
            {
                if (target <= steps[i]) return steps[i];
            }
            return Math.Ceiling(target / 1000.0) * 1000.0;
        }

        public static string FormatCeilingLabel(double mbps)
        {
            if (mbps >= 1000.0) return string.Format("{0:0.##} Gbps", mbps / 1000.0);
            if (mbps >= 1.0) return string.Format("{0:0.##} Mbps", mbps);
            return string.Format("{0:0} Kbps", mbps * 1000.0);
        }

        public static ResourceDictionary BuildFluentDarkResources()
        {
            string xaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

    <Style TargetType=""ScrollBar"">
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Width"" Value=""8""/>
        <Setter Property=""MinWidth"" Value=""8""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ScrollBar"">
                    <Grid Background=""Transparent"">
                        <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType=""Thumb"">
                                            <Border Background=""#484E5C"" CornerRadius=""4"" Margin=""1""/>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""FluentButton"" TargetType=""Button"">
        <Setter Property=""Background"" Value=""#2E323C""/>
        <Setter Property=""Foreground"" Value=""#F3F5F8""/>
        <Setter Property=""BorderBrush"" Value=""#444A58""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""Padding"" Value=""14,7""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""FontFamily"" Value=""Segoe UI Variable Text, Segoe UI""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""{TemplateBinding BorderThickness}""
                            CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#3A3F4C""/>
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#586073""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#252932""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter Property=""Opacity"" Value=""0.45""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""AccentButton"" TargetType=""Button"" BasedOn=""{StaticResource FluentButton}"">
        <Setter Property=""Background"" Value=""#4CC2FF""/>
        <Setter Property=""Foreground"" Value=""#0B1218""/>
        <Setter Property=""BorderBrush"" Value=""#70D0FF""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""1"" CornerRadius=""6""
                            Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#6CD0FF""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#35B0EE""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter Property=""Opacity"" Value=""0.45""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""DangerButton"" TargetType=""Button"" BasedOn=""{StaticResource FluentButton}"">
        <Setter Property=""Background"" Value=""#D94452""/>
        <Setter Property=""Foreground"" Value=""#FFFFFF""/>
        <Setter Property=""BorderBrush"" Value=""#F06471""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""Button"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""1"" CornerRadius=""6""
                            Padding=""{TemplateBinding Padding}"">
                        <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#E85664""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#BA3340""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""AmberButton"" TargetType=""Button"" BasedOn=""{StaticResource FluentButton}"">
        <Setter Property=""Background"" Value=""#2F2A1C""/>
        <Setter Property=""Foreground"" Value=""#FCD34D""/>
        <Setter Property=""BorderBrush"" Value=""#785B1C""/>
        <Setter Property=""FontWeight"" Value=""SemiBold""/>
    </Style>

    <Style x:Key=""DarkTextBox"" TargetType=""TextBox"">
        <Setter Property=""Background"" Value=""#1D2026""/>
        <Setter Property=""Foreground"" Value=""#F3F5F8""/>
        <Setter Property=""CaretBrush"" Value=""#4CC2FF""/>
        <Setter Property=""BorderBrush"" Value=""#404654""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""Padding"" Value=""10,6""/>
        <Setter Property=""FontSize"" Value=""12.5""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""TextBox"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""{TemplateBinding BorderThickness}""
                            CornerRadius=""5"">
                        <ScrollViewer x:Name=""PART_ContentHost"" Margin=""2,0""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsKeyboardFocused"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#4CC2FF""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""DarkComboBox"" TargetType=""ComboBox"">
        <Setter Property=""Background"" Value=""#282C35""/>
        <Setter Property=""Foreground"" Value=""#F3F5F8""/>
        <Setter Property=""BorderBrush"" Value=""#434958""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""Padding"" Value=""10,6""/>
        <Setter Property=""FontSize"" Value=""12""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBox"">
                    <Grid>
                        <ToggleButton x:Name=""ToggleButton"" Focusable=""False"" ClickMode=""Press""
                                      IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"">
                            <ToggleButton.Template>
                                <ControlTemplate TargetType=""ToggleButton"">
                                    <Border x:Name=""bd"" Background=""#282C35"" BorderBrush=""#434958""
                                            BorderThickness=""1"" CornerRadius=""6"">
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width=""*""/>
                                                <ColumnDefinition Width=""24""/>
                                            </Grid.ColumnDefinitions>
                                            <TextBlock Grid.Column=""1"" Text=""&#xE70D;"" FontSize=""10""
                                                       Foreground=""#A4ACBA"" HorizontalAlignment=""Center"" VerticalAlignment=""Center""
                                                       FontFamily=""Segoe Fluent Icons, Segoe MDL2 Assets""/>
                                        </Grid>
                                    </Border>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property=""IsMouseOver"" Value=""True"">
                                            <Setter TargetName=""bd"" Property=""Background"" Value=""#333844""/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter IsHitTestVisible=""False"" Margin=""10,5,26,5""
                                          VerticalAlignment=""Center"" HorizontalAlignment=""Left""
                                          Content=""{TemplateBinding SelectionBoxItem}""
                                          ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""/>
                        <Popup x:Name=""Popup"" Placement=""Bottom"" AllowsTransparency=""True""
                               IsOpen=""{TemplateBinding IsDropDownOpen}"" Focusable=""False""
                               PopupAnimation=""Fade"">
                            <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""240""
                                    Background=""#232730"" BorderBrush=""#484F60"" BorderThickness=""1""
                                    CornerRadius=""6"" Margin=""0,3,0,0"" Padding=""3"">
                                <ScrollViewer>
                                    <StackPanel IsItemsHost=""True""/>
                                </ScrollViewer>
                            </Border>
                        </Popup>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
        <Setter Property=""ItemContainerStyle"">
            <Setter.Value>
                <Style TargetType=""ComboBoxItem"">
                    <Setter Property=""Foreground"" Value=""#F3F5F8""/>
                    <Setter Property=""Background"" Value=""Transparent""/>
                    <Setter Property=""Padding"" Value=""8,6""/>
                    <Setter Property=""Cursor"" Value=""Hand""/>
                    <Setter Property=""Template"">
                        <Setter.Value>
                            <ControlTemplate TargetType=""ComboBoxItem"">
                                <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                                        CornerRadius=""4"" Padding=""{TemplateBinding Padding}"">
                                    <ContentPresenter/>
                                </Border>
                                <ControlTemplate.Triggers>
                                    <Trigger Property=""IsHighlighted"" Value=""True"">
                                        <Setter TargetName=""bd"" Property=""Background"" Value=""#353B48""/>
                                    </Trigger>
                                    <Trigger Property=""IsSelected"" Value=""True"">
                                        <Setter TargetName=""bd"" Property=""Background"" Value=""#28465A""/>
                                    </Trigger>
                                </ControlTemplate.Triggers>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                </Style>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""DarkDataGrid"" TargetType=""DataGrid"">
        <Setter Property=""Background"" Value=""#1B1E24""/>
        <Setter Property=""RowBackground"" Value=""#1E2128""/>
        <Setter Property=""AlternatingRowBackground"" Value=""#22262E""/>
        <Setter Property=""Foreground"" Value=""#F3F5F8""/>
        <Setter Property=""BorderBrush"" Value=""#343944""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""GridLinesVisibility"" Value=""Horizontal""/>
        <Setter Property=""HorizontalGridLinesBrush"" Value=""#2A2E38""/>
        <Setter Property=""HeadersVisibility"" Value=""Column""/>
        <Setter Property=""AutoGenerateColumns"" Value=""False""/>
        <Setter Property=""IsReadOnly"" Value=""True""/>
        <Setter Property=""SelectionMode"" Value=""Single""/>
        <Setter Property=""CanUserAddRows"" Value=""False""/>
        <Setter Property=""CanUserDeleteRows"" Value=""False""/>
        <Setter Property=""CanUserResizeRows"" Value=""False""/>
        <Setter Property=""RowHeight"" Value=""32""/>
        <Setter Property=""FontSize"" Value=""12""/>
        <Setter Property=""ColumnHeaderStyle"">
            <Setter.Value>
                <Style TargetType=""DataGridColumnHeader"">
                    <Setter Property=""Background"" Value=""#252932""/>
                    <Setter Property=""Foreground"" Value=""#A4ACBA""/>
                    <Setter Property=""FontWeight"" Value=""SemiBold""/>
                    <Setter Property=""FontSize"" Value=""11.5""/>
                    <Setter Property=""Padding"" Value=""10,7""/>
                    <Setter Property=""BorderBrush"" Value=""#343944""/>
                    <Setter Property=""BorderThickness"" Value=""0,0,0,1""/>
                </Style>
            </Setter.Value>
        </Setter>
        <Setter Property=""CellStyle"">
            <Setter.Value>
                <Style TargetType=""DataGridCell"">
                    <Setter Property=""BorderThickness"" Value=""0""/>
                    <Setter Property=""Padding"" Value=""10,0""/>
                    <Setter Property=""VerticalAlignment"" Value=""Center""/>
                    <Setter Property=""Template"">
                        <Setter.Value>
                            <ControlTemplate TargetType=""DataGridCell"">
                                <Border Padding=""{TemplateBinding Padding}"" Background=""Transparent"">
                                    <ContentPresenter VerticalAlignment=""Center""/>
                                </Border>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                    <Style.Triggers>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                    </Style.Triggers>
                </Style>
            </Setter.Value>
        </Setter>
        <Setter Property=""RowStyle"">
            <Setter.Value>
                <Style TargetType=""DataGridRow"">
                    <Style.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter Property=""Background"" Value=""#2C313C""/>
                        </Trigger>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter Property=""Background"" Value=""#264154""/>
                        </Trigger>
                    </Style.Triggers>
                </Style>
            </Setter.Value>
        </Setter>
    </Style>

</ResourceDictionary>";

            using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(xaml)))
            {
                return (ResourceDictionary)XamlReader.Load(ms);
            }
        }
    }
}
