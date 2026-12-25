using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Controls;

public sealed class SeasonalAnimationLayer : FrameworkElement {
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(50);
    private static readonly ChineseNewYearBlessingStyle[] ChineseNewYearBlessingStyles = [
        new("福", new Typeface(new FontFamily("Microsoft YaHei, SimHei, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal)),
        new("福", new Typeface(new FontFamily("KaiTi, STKaiti, SimSun"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)),
        new("福", new Typeface(new FontFamily("PMingLiU, MingLiU, Microsoft JhengHei, SimSun"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)),
        new("福", new Typeface(new FontFamily("DFKai-SB, KaiTi, SimSun"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal))
    ];

    private readonly SeasonalAnimationField _field = new();
    private readonly DispatcherTimer _timer;
    private SeasonalEventKind _eventKind = SeasonalEventKind.None;
    private bool _isLoaded;

    public SeasonalAnimationLayer() {
        IsHitTestVisible = false;
        ClipToBounds = true;
        _timer = new DispatcherTimer(DispatcherPriority.Render) {
            Interval = FrameInterval
        };
        _timer.Tick += (_, _) => {
            _field.Advance(FrameInterval.TotalSeconds);
            InvalidateVisual();
        };
        Loaded += (_, _) => {
            _isLoaded = true;
            UpdateAnimationState();
        };
        Unloaded += (_, _) => {
            _isLoaded = false;
            UpdateAnimationState();
        };
        SizeChanged += (_, _) => {
            ConfigureField();
            InvalidateVisual();
        };
    }

    public SeasonalEventKind EventKind {
        get => _eventKind;
        set {
            if (_eventKind == value) {
                return;
            }

            _eventKind = value;
            ConfigureField();
            UpdateAnimationState();
            InvalidateVisual();
        }
    }

    private void UpdateAnimationState() {
        if (_isLoaded && _eventKind != SeasonalEventKind.None) {
            _timer.Start();
        } else {
            _timer.Stop();
        }
    }

    private void ConfigureField() {
        _field.Configure(ActualWidth, ActualHeight, _eventKind);
    }

    protected override void OnRender(DrawingContext drawingContext) {
        base.OnRender(drawingContext);
        if (_eventKind == SeasonalEventKind.None || ActualWidth <= 0 || ActualHeight <= 0) {
            return;
        }

        if (_field.EventKind != _eventKind ||
            Math.Abs(_field.Width - ActualWidth) > 0.5 ||
            Math.Abs(_field.Height - ActualHeight) > 0.5) {
            ConfigureField();
        }

        var (primaryBrushKey, secondaryBrushKey) = GetBrushResourceKeys(_eventKind);
        var primaryBrush = ResolveBrush(primaryBrushKey);
        var secondaryBrush = ResolveBrush(secondaryBrushKey);
        var primaryPen = new Pen(primaryBrush, 1.4) {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        var secondaryPen = new Pen(secondaryBrush, 1.4) {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        var pixelsPerDip = _eventKind == SeasonalEventKind.ChineseNewYear
            ? VisualTreeHelper.GetDpi(this).PixelsPerDip
            : 1;

        foreach (var particle in _field.Particles) {
            var opacity = ComputeOpacity(particle.Y, ActualHeight);
            if (opacity <= 0.01) {
                continue;
            }

            drawingContext.PushOpacity(opacity);
            switch (particle.Kind) {
                case SeasonalParticleKind.Star:
                    DrawStar(drawingContext, particle, primaryBrush);
                    break;
                case SeasonalParticleKind.Blessing:
                    DrawChineseNewYearBlessing(drawingContext, particle, primaryBrush, pixelsPerDip);
                    break;
                case SeasonalParticleKind.Snowflake:
                    DrawSnowflake(drawingContext, particle, primaryBrush, primaryPen);
                    break;
                case SeasonalParticleKind.Lantern:
                    DrawLantern(drawingContext, particle, secondaryBrush, secondaryPen);
                    break;
            }
            drawingContext.Pop();
        }
    }

    internal static (string PrimaryBrushKey, string SecondaryBrushKey) GetBrushResourceKeys(SeasonalEventKind eventKind) {
        return eventKind == SeasonalEventKind.ChineseNewYear
            ? (ThemeService.ChineseNewYearAccentBrushKey, ThemeService.ChineseNewYearAccentBrushKey)
            : ("Theme.AccentBrush", "Theme.SelectionBrush");
    }

    internal static IReadOnlyList<ChineseNewYearBlessingStyle> GetChineseNewYearBlessingStyles() {
        return ChineseNewYearBlessingStyles;
    }

    private Brush ResolveBrush(string resourceKey) {
        return TryFindResource(resourceKey) as Brush ?? SystemColors.ControlTextBrush;
    }

    private static double ComputeOpacity(double y, double height) {
        if (height <= 0) {
            return 0;
        }

        var edgeDistance = Math.Min(y, height - y);
        return Math.Clamp(edgeDistance / 40, 0, 1) * 0.55;
    }

    private static void DrawStar(DrawingContext drawingContext, SeasonalParticle particle, Brush brush) {
        var pulse = 0.82 + 0.18 * Math.Sin(particle.Phase * 2);
        var radiusX = particle.Size * pulse;
        var radiusY = particle.Size * (1.64 - pulse * 0.64);
        var mid = Math.Min(radiusX, radiusY) / 3;
        var x = particle.X;
        var y = particle.Y;

        var geometry = new StreamGeometry();
        using (var context = geometry.Open()) {
            context.BeginFigure(new Point(x - radiusX, y), true, true);
            context.LineTo(new Point(x - mid, y - mid), false, false);
            context.LineTo(new Point(x, y - radiusY), false, false);
            context.LineTo(new Point(x + mid, y - mid), false, false);
            context.LineTo(new Point(x + radiusX, y), false, false);
            context.LineTo(new Point(x + mid, y + mid), false, false);
            context.LineTo(new Point(x, y + radiusY), false, false);
            context.LineTo(new Point(x - mid, y + mid), false, false);
        }
        geometry.Freeze();
        drawingContext.DrawGeometry(brush, null, geometry);
    }

    private static void DrawChineseNewYearBlessing(
        DrawingContext drawingContext,
        SeasonalParticle particle,
        Brush brush,
        double pixelsPerDip) {
        var style = ChineseNewYearBlessingStyles[Math.Abs(particle.Variant) % ChineseNewYearBlessingStyles.Length];
        var text = new FormattedText(
            style.Glyph,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            style.Typeface,
            particle.Size * 1.45,
            brush,
            pixelsPerDip);
        var origin = new Point(particle.X - text.Width / 2, particle.Y - text.Height / 2);
        drawingContext.DrawText(text, origin);
    }

    private static void DrawSnowflake(DrawingContext drawingContext, SeasonalParticle particle, Brush brush, Pen pen) {
        var radius = particle.Size * 0.8;
        var center = new Point(particle.X, particle.Y);
        for (var i = 0; i < 3; i++) {
            var angle = particle.Phase + i * Math.PI / 3;
            var dx = Math.Cos(angle) * radius;
            var dy = Math.Sin(angle) * radius;
            drawingContext.DrawLine(pen, new Point(center.X - dx, center.Y - dy), new Point(center.X + dx, center.Y + dy));
        }

        drawingContext.DrawEllipse(brush, null, center, 1.6, 1.6);
    }

    private static void DrawLantern(DrawingContext drawingContext, SeasonalParticle particle, Brush brush, Pen pen) {
        var radiusX = particle.Size * 0.55;
        var radiusY = particle.Size * 0.7;
        var center = new Point(particle.X, particle.Y);
        drawingContext.DrawEllipse(brush, null, center, radiusX, radiusY);
        drawingContext.DrawLine(pen, new Point(center.X, center.Y - radiusY), new Point(center.X, center.Y - radiusY - 4));
        drawingContext.DrawLine(pen, new Point(center.X, center.Y + radiusY), new Point(center.X, center.Y + radiusY + 5));
    }
}

internal sealed record ChineseNewYearBlessingStyle(string Glyph, Typeface Typeface);
