using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace CopilotPulse;

internal sealed class ModelDonutChart : FrameworkElement
{
    private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");
    private ModelSpendSummary? summary;
    private bool hideAmounts;
    private int hoveredIndex = -1;
    private readonly List<(double StartDeg, double SweepDeg, ModelSpendItem Item)> slices = new();
    internal event Action? Clicked;

    internal ModelDonutChart()
    {
        Width = 168;
        Height = 168;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += (_, e) => { if (Clicked != null) { e.Handled = true; Clicked.Invoke(); } };
        MouseLeave += (_, _) =>
        {
            if (hoveredIndex != -1) { hoveredIndex = -1; ToolTip = null; InvalidateVisual(); }
        };
    }

    internal void SetData(ModelSpendSummary? value, bool hide)
    {
        summary = value;
        hideAmounts = hide;
        hoveredIndex = -1;
        slices.Clear();
        if (value != null && value.Items.Count > 0)
        {
            double angle = -90.0;
            double totalShare = 0;
            foreach (var item in value.Items) totalShare += Math.Max(0, item.SharePercent);
            if (totalShare <= 0) totalShare = 100.0;
            for (int i = 0; i < value.Items.Count; i++)
            {
                var item = value.Items[i];
                double sweep = Math.Max(0, item.SharePercent) / totalShare * 360.0;
                if (sweep > 0.2)
                {
                    slices.Add((angle, sweep, item));
                    angle += sweep;
                }
            }
        }
        InvalidateVisual();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (slices.Count == 0) return;
        Point pt = e.GetPosition(this);
        double cx = ActualWidth / 2.0, cy = ActualHeight / 2.0;
        double dx = pt.X - cx, dy = pt.Y - cy;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double size = Math.Min(ActualWidth, ActualHeight);
        bool compact = size <= 115;
        double outer = size / 2.0 - (compact ? 4 : 8);
        double inner = outer * (compact ? 0.66 : 0.65);
        int next = -1;
        if (dist >= inner && dist <= outer + 4)
        {
            double deg = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            while (deg < -90.0) deg += 360.0;
            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                if (deg >= s.StartDeg && deg <= s.StartDeg + s.SweepDeg) { next = i; break; }
            }
        }
        if (next != hoveredIndex)
        {
            hoveredIndex = next;
            if (hoveredIndex >= 0)
            {
                var item = slices[hoveredIndex].Item;
                string costText = hideAmounts ? "••••" : item.Cost.ToString("C2", Us);
                ToolTip = $"{item.Name} · {costText} ({item.SharePercent:0.0}%)";
            }
            else
            {
                ToolTip = null;
            }
            InvalidateVisual();
        }
    }

    private static Color AdjustLuminance(Color c, double delta, byte alpha) =>
        Color.FromArgb(
            alpha,
            (byte)Math.Clamp(c.R + 255 * delta, 0, 255),
            (byte)Math.Clamp(c.G + 255 * delta, 0, 255),
            (byte)Math.Clamp(c.B + 255 * delta, 0, 255));

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 24) return;
        bool compact = size <= 115;
        var center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
        double outerR = size / 2.0 - (compact ? 4 : 8);
        double innerR = outerR * (compact ? 0.66 : 0.65);
        double ringMidR = (outerR + innerR) / 2.0;
        double thickness = outerR - innerR;

        var edgeColor = ((SolidColorBrush)SkinTheme.Resolve(SkinTheme.Current.Edge)).Color;
        var trackPen = new Pen(new SolidColorBrush(Color.FromArgb(48, edgeColor.R, edgeColor.G, edgeColor.B)), thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        trackPen.Freeze();
        dc.DrawEllipse(null, trackPen, center, ringMidR, ringMidR);

        // Inner watch-dial chamber
        var chamberGrad = new RadialGradientBrush(Color.FromArgb(88, 4, 10, 14), Color.FromArgb(30, 16, 28, 34));
        chamberGrad.Freeze();
        var chamberPen = new Pen(new SolidColorBrush(Color.FromArgb(95, edgeColor.R, edgeColor.G, edgeColor.B)), 0.8);
        chamberPen.Freeze();
        dc.DrawEllipse(chamberGrad, chamberPen, center, Math.Max(4, innerR - 1.0), Math.Max(4, innerR - 1.0));

        if (slices.Count == 1)
        {
            var baseCol = ((SolidColorBrush)SkinTheme.Resolve(slices[0].Item.ColorHex)).Color;
            var bloomPen = new Pen(new SolidColorBrush(Color.FromArgb(hoveredIndex == 0 ? (byte)68 : (byte)34, baseCol.R, baseCol.G, baseCol.B)), thickness + (hoveredIndex == 0 ? 8.0 : 5.0));
            bloomPen.Freeze();
            dc.DrawEllipse(null, bloomPen, center, ringMidR + (hoveredIndex == 0 ? 1.5 : 0), ringMidR + (hoveredIndex == 0 ? 1.5 : 0));

            var grad = new LinearGradientBrush(AdjustLuminance(baseCol, 0.18, 255), AdjustLuminance(baseCol, -0.10, 255), new Point(0, 0), new Point(1, 1));
            grad.Freeze();
            var pen = new Pen(grad, hoveredIndex == 0 ? thickness + 3.5 : thickness);
            pen.Freeze();
            dc.DrawEllipse(null, pen, center, ringMidR, ringMidR);
        }
        else
        {
            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                bool useRound = s.SweepDeg >= 10.0;
                double capInsetDeg = useRound ? (thickness * 0.5 / Math.Max(8.0, ringMidR)) * (180.0 / Math.PI) : 0.0;
                double gap = slices.Count > 1 ? (useRound ? 2.4 : 1.6) : 0.0;
                double sweep = Math.Max(0.8, s.SweepDeg - gap - capInsetDeg * 2.0);
                double start = s.StartDeg + gap / 2.0 + capInsetDeg;
                bool isHovered = hoveredIndex == i;
                byte alpha = hoveredIndex >= 0 && !isHovered ? (byte)85 : (byte)255;
                double r = isHovered ? ringMidR + 1.8 : ringMidR;
                double w = isHovered ? thickness + 3.2 : thickness;
                var cap = useRound ? PenLineCap.Round : PenLineCap.Flat;
                var geo = CreateArcGeometry(center, r, start, sweep);
                var baseCol = ((SolidColorBrush)SkinTheme.Resolve(s.Item.ColorHex)).Color;

                var bloomPen = new Pen(new SolidColorBrush(Color.FromArgb(isHovered ? (byte)68 : (byte)34, baseCol.R, baseCol.G, baseCol.B)), w + (isHovered ? 8.0 : 5.0)) { StartLineCap = cap, EndLineCap = cap };
                bloomPen.Freeze();
                dc.DrawGeometry(null, bloomPen, geo);

                var grad = new LinearGradientBrush(AdjustLuminance(baseCol, 0.18, alpha), AdjustLuminance(baseCol, -0.10, alpha), new Point(0, 0), new Point(1, 1));
                grad.Freeze();
                var pen = new Pen(grad, w) { StartLineCap = cap, EndLineCap = cap };
                pen.Freeze();
                dc.DrawGeometry(null, pen, geo);
            }
        }

        // Subtle outer glass specular rim
        var rimPen = new Pen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), 0.8);
        rimPen.Freeze();
        dc.DrawEllipse(null, rimPen, center, outerR, outerR);

        string topText;
        string bottomText;
        if (hoveredIndex >= 0 && hoveredIndex < slices.Count)
        {
            var item = slices[hoveredIndex].Item;
            if (compact)
            {
                topText = $"{item.SharePercent:0.0}%";
                bottomText = item.Name;
            }
            else
            {
                topText = hideAmounts ? "••••" : item.Cost.ToString("C2", Us);
                bottomText = $"{item.Name} · {item.SharePercent:0.0}%";
            }
        }
        else if (summary != null)
        {
            topText = hideAmounts ? "••••" : summary.AttributedTotal.ToString("C2", Us);
            bottomText = summary.CoveragePercent.HasValue
                ? (summary.PriorDay
                    ? (compact ? $"T-1 · {summary.CoveragePercent.Value:0}%" : $"T-1 · {summary.CoveragePercent.Value:0.#}%")
                    : (compact ? $"{summary.CoveragePercent.Value:0.0}%" : UiText.T($"覆盖 {summary.CoveragePercent.Value:0.0}%", $"{summary.CoveragePercent.Value:0.0}% cov.")))
                : (summary.PriorDay ? "T-1" : UiText.T("前日归因", "Prior-day"));
        }
        else
        {
            topText = "—";
            bottomText = UiText.T("无数据", "No data");
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var subTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        double centerFont = size <= 90 ? 9.5 : compact ? 11.5 : 15;
        double subFont = size <= 90 ? 7.5 : compact ? 8.5 : 10;
        var mainFmt = new FormattedText(topText, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, centerFont, SkinTheme.Resolve(SkinTheme.Current.Text), dpi)
        {
            MaxTextWidth = innerR * 1.88,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };
        var subBrush = SkinTheme.Resolve(hoveredIndex >= 0 ? SkinTheme.Current.Muted : SkinTheme.Current.Accent);
        var subFmt = new FormattedText(bottomText, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, subTypeface, subFont, subBrush, dpi)
        {
            MaxTextWidth = innerR * 1.85,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center
        };

        double totalTextHeight = mainFmt.Height + 2 + subFmt.Height;
        double topY = center.Y - totalTextHeight / 2.0;
        dc.DrawText(mainFmt, new Point(center.X - mainFmt.MaxTextWidth / 2.0, topY));
        dc.DrawText(subFmt, new Point(center.X - subFmt.MaxTextWidth / 2.0, topY + mainFmt.Height + 2));
    }

    private static StreamGeometry CreateArcGeometry(Point center, double radius, double startDeg, double sweepDeg)
    {
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = (startDeg + sweepDeg) * Math.PI / 180.0;
        var p1 = new Point(center.X + radius * Math.Cos(startRad), center.Y + radius * Math.Sin(startRad));
        var p2 = new Point(center.X + radius * Math.Cos(endRad), center.Y + radius * Math.Sin(endRad));
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(p1, false, false);
            ctx.ArcTo(p2, new Size(radius, radius), 0, sweepDeg > 180.0, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        return geo;
    }
}
