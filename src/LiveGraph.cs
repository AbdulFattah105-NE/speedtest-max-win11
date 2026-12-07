using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SpeedTestMax
{
    /// <summary>
    /// Windows 11 Task Manager style scrolling telemetry grid graph.
    /// Supports Primary (solid + gradient fill) and optional Secondary (dashed or solid + fill) series.
    /// </summary>
    public class LiveGraph : FrameworkElement
    {
        private readonly List<double> _primary = new List<double>();
        private readonly List<double> _secondary = new List<double>();
        private int _maxPoints = 60;
        private int _tickCounter = 0;

        public Color PrimaryColor { get; set; }
        public Color SecondaryColor { get; set; }
        public Color BorderColor { get; set; }
        public Color GridColor { get; set; }
        public Color BackgroundColor { get; set; }
        public bool ShowSecondary { get; set; }
        public bool SecondaryDashed { get; set; }
        public bool ShowGrid { get; set; }
        public bool AutoScale { get; set; }
        public bool CompactSparkline { get; set; }
        public double FixedMaxValue { get; set; }
        public double CurrentCeiling { get; private set; }
        public string TopRightUnitLabel { get; set; }
        public string BottomLeftLabel { get; set; }
        public string BottomRightLabel { get; set; }
        public bool FillUnderSecondary { get; set; }
        public double PhaseDividerRatio { get; set; } // -1 = none, 0..1 = vertical line

        public LiveGraph()
        {
            PrimaryColor = Theme.C_DownStroke;
            SecondaryColor = Theme.C_UpStroke;
            BorderColor = Color.FromArgb(0xB0, 0x4C, 0xC2, 0xFF);
            GridColor = Color.FromArgb(0x28, 0x4C, 0xC2, 0xFF);
            BackgroundColor = Theme.C_GraphBg;
            ShowSecondary = false;
            SecondaryDashed = true;
            ShowGrid = true;
            AutoScale = true;
            CompactSparkline = false;
            FixedMaxValue = 100.0;
            CurrentCeiling = 10.0;
            FillUnderSecondary = false;
            PhaseDividerRatio = -1.0;
            ClipToBounds = true;
            Reset(60);
        }

        public void Reset(int maxPoints)
        {
            _maxPoints = Math.Max(10, maxPoints);
            _primary.Clear();
            _secondary.Clear();
            for (int i = 0; i < _maxPoints; i++)
            {
                _primary.Add(0.0);
                _secondary.Add(0.0);
            }
            _tickCounter = 0;
            PhaseDividerRatio = -1.0;
            InvalidateVisual();
        }

        public void Push(double primaryVal, double secondaryVal)
        {
            if (double.IsNaN(primaryVal) || double.IsInfinity(primaryVal) || primaryVal < 0) primaryVal = 0;
            if (double.IsNaN(secondaryVal) || double.IsInfinity(secondaryVal) || secondaryVal < 0) secondaryVal = 0;

            _primary.Add(primaryVal);
            if (_primary.Count > _maxPoints) _primary.RemoveAt(0);

            _secondary.Add(secondaryVal);
            if (_secondary.Count > _maxPoints) _secondary.RemoveAt(0);

            _tickCounter++;
            InvalidateVisual();
        }

        public void SetSeries(IList<double> primarySeries, IList<double> secondarySeries, double dividerRatio)
        {
            _primary.Clear();
            _secondary.Clear();
            if (primarySeries != null)
            {
                for (int i = 0; i < primarySeries.Count; i++)
                    _primary.Add(Math.Max(0.0, primarySeries[i]));
            }
            if (secondarySeries != null)
            {
                for (int i = 0; i < secondarySeries.Count; i++)
                    _secondary.Add(Math.Max(0.0, secondarySeries[i]));
            }
            PhaseDividerRatio = dividerRatio;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 2 || h <= 2) return;

            Rect full = new Rect(0, 0, w, h);

            // Background
            SolidColorBrush bg = new SolidColorBrush(BackgroundColor);
            bg.Freeze();
            dc.DrawRectangle(bg, null, full);

            // Calculate ceiling
            double rawMax = 0.0;
            for (int i = 0; i < _primary.Count; i++)
                if (_primary[i] > rawMax) rawMax = _primary[i];
            if (ShowSecondary)
            {
                for (int i = 0; i < _secondary.Count; i++)
                    if (_secondary[i] > rawMax) rawMax = _secondary[i];
            }

            double ceiling = AutoScale ? Theme.NiceCeilingMbps(rawMax) : Math.Max(1.0, FixedMaxValue);
            CurrentCeiling = ceiling;

            // Scrolling Task-Manager Grid
            if (ShowGrid && !CompactSparkline)
            {
                Pen gridPen = new Pen(new SolidColorBrush(GridColor), 1.0);
                gridPen.Freeze();

                int rows = 8;
                for (int r = 1; r < rows; r++)
                {
                    double y = Math.Round(h * r / rows) + 0.5;
                    dc.DrawLine(gridPen, new Point(0, y), new Point(w, y));
                }

                int cols = 12;
                double colStep = w / cols;
                double shift = (_tickCounter % Math.Max(1, _maxPoints / cols)) * (w / Math.Max(1, _maxPoints - 1));
                for (int c = 0; c <= cols + 1; c++)
                {
                    double x = Math.Round(c * colStep - shift) + 0.5;
                    if (x > 1 && x < w - 1)
                        dc.DrawLine(gridPen, new Point(x, 0), new Point(x, h));
                }
            }

            // Optional Phase Divider (e.g., Download -> Upload during SpeedTest)
            if (PhaseDividerRatio > 0.02 && PhaseDividerRatio < 0.98)
            {
                double dx = Math.Round(w * PhaseDividerRatio) + 0.5;
                Pen divPen = new Pen(new SolidColorBrush(Color.FromArgb(0x70, 0xA4, 0xAC, 0xBA)), 1.0);
                divPen.DashStyle = new DashStyle(new double[] { 4, 4 }, 0);
                divPen.Freeze();
                dc.DrawLine(divPen, new Point(dx, 0), new Point(dx, h));
            }

            // Draw Secondary First (if filled) or Primary First
            if (ShowSecondary && FillUnderSecondary && _secondary.Count >= 2)
                DrawSeries(dc, _secondary, w, h, ceiling, SecondaryColor, true, SecondaryDashed, CompactSparkline ? 1.0 : 1.8);

            if (_primary.Count >= 2)
                DrawSeries(dc, _primary, w, h, ceiling, PrimaryColor, true, false, CompactSparkline ? 1.2 : 1.9);

            if (ShowSecondary && !FillUnderSecondary && _secondary.Count >= 2)
                DrawSeries(dc, _secondary, w, h, ceiling, SecondaryColor, false, SecondaryDashed, CompactSparkline ? 0.9 : 1.5);

            // Overlay horizontal reference value labels inside non-compact graph
            if (!CompactSparkline && !string.IsNullOrEmpty(TopRightUnitLabel))
            {
                DrawTag(dc, TopRightUnitLabel, w - 8, 5, TextAlignment.Right, Color.FromArgb(0xD0, 0xD2, 0xDA, 0xE6));
            }
            if (!CompactSparkline && !string.IsNullOrEmpty(BottomLeftLabel))
            {
                DrawTag(dc, BottomLeftLabel, 7, h - 18, TextAlignment.Left, Color.FromArgb(0x95, 0xA4, 0xAC, 0xBA));
            }
            if (!CompactSparkline && !string.IsNullOrEmpty(BottomRightLabel))
            {
                DrawTag(dc, BottomRightLabel, w - 8, h - 18, TextAlignment.Right, Color.FromArgb(0x95, 0xA4, 0xAC, 0xBA));
            }

            // Crisp outer border like Task Manager
            Pen bPen = new Pen(new SolidColorBrush(BorderColor), CompactSparkline ? 1.0 : 1.2);
            bPen.Freeze();
            dc.DrawRectangle(null, bPen, new Rect(0.5, 0.5, w - 1.0, h - 1.0));
        }

        private void DrawSeries(DrawingContext dc, List<double> values, double w, double h, double ceiling, Color strokeCol, bool fill, bool dashed, double thickness)
        {
            int count = values.Count;
            if (count < 2) return;

            double padTop = CompactSparkline ? 2.0 : 8.0;
            double usableH = Math.Max(1.0, h - padTop - 1.0);
            double xStep = w / (count - 1);

            StreamGeometry lineGeo = new StreamGeometry();
            using (StreamGeometryContext ctx = lineGeo.Open())
            {
                for (int i = 0; i < count; i++)
                {
                    double ratio = Math.Min(1.0, Math.Max(0.0, values[i] / ceiling));
                    double x = i * xStep;
                    double y = h - 1.0 - (ratio * usableH);
                    if (i == 0) ctx.BeginFigure(new Point(x, y), false, false);
                    else ctx.LineTo(new Point(x, y), true, true);
                }
            }
            lineGeo.Freeze();

            if (fill)
            {
                StreamGeometry fillGeo = new StreamGeometry();
                using (StreamGeometryContext ctx = fillGeo.Open())
                {
                    ctx.BeginFigure(new Point(0, h), true, true);
                    for (int i = 0; i < count; i++)
                    {
                        double ratio = Math.Min(1.0, Math.Max(0.0, values[i] / ceiling));
                        double x = i * xStep;
                        double y = h - 1.0 - (ratio * usableH);
                        ctx.LineTo(new Point(x, y), true, false);
                    }
                    ctx.LineTo(new Point(w, h), true, false);
                }
                fillGeo.Freeze();

                LinearGradientBrush fillBrush = new LinearGradientBrush(
                    Color.FromArgb(CompactSparkline ? (byte)0x48 : (byte)0x5C, strokeCol.R, strokeCol.G, strokeCol.B),
                    Color.FromArgb(0x0A, strokeCol.R, strokeCol.G, strokeCol.B),
                    new Point(0, 0), new Point(0, 1));
                fillBrush.Freeze();
                dc.DrawGeometry(fillBrush, null, fillGeo);
            }

            Pen strokePen = new Pen(new SolidColorBrush(strokeCol), thickness);
            strokePen.LineJoin = PenLineJoin.Round;
            if (dashed) strokePen.DashStyle = new DashStyle(new double[] { 4, 3 }, 0);
            strokePen.Freeze();
            dc.DrawGeometry(null, strokePen, lineGeo);
        }

        private void DrawTag(DrawingContext dc, string text, double x, double y, TextAlignment align, Color col)
        {
            double ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            FormattedText ft = new FormattedText(
                text,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(Theme.UiFont, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal),
                10.5,
                new SolidColorBrush(col),
                ppd);
            double drawX = align == TextAlignment.Right ? x - ft.Width : x;
            dc.DrawText(ft, new Point(drawX, y));
        }
    }

    /// <summary>
    /// Smooth radial arc speedometer gauge for SpeedTest Max hero view.
    /// </summary>
    public class SpeedGauge : FrameworkElement
    {
        private double _value = 0.0;
        private double _peak = 0.0;
        private double _scaleMax = 100.0;
        private Color _arcColor = Theme.C_DownStroke;
        private string _phaseText = "SIAP TEST";
        private string _subText = "Mbps";
        private string _altText = "≈ 0.00 MB/s";
        private string _peakUnit = "Mbps";

        public void Update(double valueMbps, double peakMbps, Color arcColor, string phaseText, string subText)
        {
            Update(valueMbps, peakMbps, arcColor, phaseText, subText, false);
        }

        public void Update(double valueMbps, double peakMbps, Color arcColor, string phaseText, string subText, bool useMegaBytes)
        {
            double vMbps = Math.Max(0.0, valueMbps);
            double pMbps = Math.Max(0.0, peakMbps);
            _value = useMegaBytes ? (vMbps / 8.0) : vMbps;
            _peak = useMegaBytes ? (pMbps / 8.0) : pMbps;
            _arcColor = arcColor;
            _phaseText = phaseText ?? "";
            _subText = subText ?? (useMegaBytes ? "MB/s" : "Mbps");
            _peakUnit = useMegaBytes ? "MB/s" : "Mbps";
            _altText = useMegaBytes
                ? string.Format("≈ {0:F2} Mbps", vMbps)
                : string.Format("≈ {0:F2} MB/s", vMbps / 8.0);

            double top = Math.Max(_value, _peak);
            double[] scales = useMegaBytes
                ? new double[] { 1, 2, 5, 10, 15, 25, 50, 100, 250, 500 }
                : new double[] { 10, 25, 50, 100, 250, 500, 1000, 2500 };
            _scaleMax = scales[scales.Length - 1];
            for (int i = 0; i < scales.Length; i++)
            {
                if (top <= scales[i] * 0.92)
                {
                    _scaleMax = scales[i];
                    break;
                }
            }
            if (top > _scaleMax) _scaleMax = Math.Ceiling(top / 100.0) * 100.0;

            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 40 || h < 40) return;

            double size = Math.Min(w, h);
            double ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double cx = w / 2.0;
            double cy = h * 0.54;
            double radius = size * 0.40;
            double thick = Math.Max(10.0, size * 0.068);

            // Arc spans 240 degrees: from 150 deg (bottom-left) clockwise to 390 deg (bottom-right)
            double startDeg = 150.0;
            double sweepDeg = 240.0;

            // Track background
            DrawArc(dc, cx, cy, radius, startDeg, sweepDeg, Color.FromRgb(0x2D, 0x32, 0x3E), thick);

            // Subtle tick marks
            int ticks = 8;
            Pen tickPen = new Pen(new SolidColorBrush(Color.FromArgb(0x55, 0xA4, 0xAC, 0xBA)), 1.3);
            tickPen.Freeze();
            for (int i = 0; i <= ticks; i++)
            {
                double ang = (startDeg + (sweepDeg * i / ticks)) * Math.PI / 180.0;
                double r1 = radius - thick * 0.72;
                double r2 = radius - thick * 1.12;
                dc.DrawLine(tickPen,
                    new Point(cx + r1 * Math.Cos(ang), cy + r1 * Math.Sin(ang)),
                    new Point(cx + r2 * Math.Cos(ang), cy + r2 * Math.Sin(ang)));

                if (i == 0 || i == 4 || i == 8)
                {
                    double labelVal = (_scaleMax * i) / ticks;
                    double rLbl = radius - thick * 1.58;
                    string sLbl = labelVal >= 1000 ? string.Format("{0:0.#}G", labelVal / 1000.0) : string.Format("{0:0.#}", labelVal);
                    FormattedText ftTick = new FormattedText(sLbl, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(Theme.UiFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                        9.0, Theme.B_TextMuted, ppd);
                    dc.DrawText(ftTick, new Point(cx + rLbl * Math.Cos(ang) - ftTick.Width / 2.0, cy + rLbl * Math.Sin(ang) - ftTick.Height / 2.0));
                }
            }

            // Active progress arc (soft glow + solid crisp arc)
            double valRatio = Math.Min(1.0, Math.Max(0.0, _value / _scaleMax));
            if (valRatio > 0.002)
            {
                double activeSweep = sweepDeg * valRatio;
                DrawArc(dc, cx, cy, radius, startDeg, activeSweep, Color.FromArgb(0x38, _arcColor.R, _arcColor.G, _arcColor.B), thick + 8.0);
                DrawArc(dc, cx, cy, radius, startDeg, activeSweep, _arcColor, thick);
            }

            // Peak marker dot
            double peakRatio = Math.Min(1.0, Math.Max(0.0, _peak / _scaleMax));
            if (peakRatio > 0.01)
            {
                double pAng = (startDeg + sweepDeg * peakRatio) * Math.PI / 180.0;
                Point pt = new Point(cx + radius * Math.Cos(pAng), cy + radius * Math.Sin(pAng));
                dc.DrawEllipse(Brushes.White, new Pen(new SolidColorBrush(_arcColor), 2.0), pt, 4.5, 4.5);
            }

            // Center Phase text
            FormattedText ftPhase = new FormattedText(_phaseText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(Theme.UiFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                10.5, new SolidColorBrush(_arcColor), ppd);
            dc.DrawText(ftPhase, new Point(cx - ftPhase.Width / 2.0, cy - radius * 0.44));

            // Center Value readout
            string valStr = _value >= 100 ? string.Format("{0:F1}", _value) : string.Format("{0:F2}", _value);
            FormattedText ftVal = new FormattedText(valStr, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(Theme.DisplayFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                Math.Max(25.0, size * 0.16), Theme.B_TextPrimary, ppd);
            dc.DrawText(ftVal, new Point(cx - ftVal.Width / 2.0, cy - ftVal.Height * 0.48));

            // Unit + converted readout
            FormattedText ftUnit = new FormattedText(_subText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(Theme.UiFont, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal),
                11.8, Theme.B_TextSecondary, ppd);
            dc.DrawText(ftUnit, new Point(cx - ftUnit.Width / 2.0, cy + ftVal.Height * 0.46));

            FormattedText ftMbs = new FormattedText(_altText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(Theme.MonoFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                10.2, Theme.B_TextMuted, ppd);
            dc.DrawText(ftMbs, new Point(cx - ftMbs.Width / 2.0, cy + ftVal.Height * 0.46 + 18.0));

            if (_peak > 0.005)
            {
                string pk = string.Format("PEAK {0:F2} {1}", _peak, _peakUnit);
                FormattedText ftPk = new FormattedText(pk, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(Theme.UiFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                    10.0, Theme.B_Amber, ppd);
                dc.DrawText(ftPk, new Point(cx - ftPk.Width / 2.0, cy + radius * 0.68));
            }
        }

        private void DrawArc(DrawingContext dc, double cx, double cy, double radius, double startDeg, double sweepDeg, Color col, double thickness)
        {
            if (sweepDeg <= 0.1) return;
            if (sweepDeg >= 359.9) sweepDeg = 359.9;

            double rStart = startDeg * Math.PI / 180.0;
            double rEnd = (startDeg + sweepDeg) * Math.PI / 180.0;
            Point p1 = new Point(cx + radius * Math.Cos(rStart), cy + radius * Math.Sin(rStart));
            Point p2 = new Point(cx + radius * Math.Cos(rEnd), cy + radius * Math.Sin(rEnd));
            bool isLarge = sweepDeg > 180.0;

            StreamGeometry geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(p1, false, false);
                ctx.ArcTo(p2, new Size(radius, radius), 0, isLarge, SweepDirection.Clockwise, true, true);
            }
            geo.Freeze();

            Pen pen = new Pen(new SolidColorBrush(col), thickness);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }
}
