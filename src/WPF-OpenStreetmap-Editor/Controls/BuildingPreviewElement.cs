using System.Windows;
using System.Windows.Media;
using WPF_OpenStreetmap_Editor.Models;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Controls;

/// <summary>
/// Building-tool overlay state in document coordinates: the committed base edge, the live
/// perpendicular rectangle once both edge corners exist, and the snap target under the pointer.
/// </summary>
public sealed record BuildingPreview(
    GeoPoint FirstCorner,
    GeoPoint? SecondCorner,
    GeoPoint? PointerPoint,
    IReadOnlyList<GeoPoint> Rectangle,
    SnapTarget? Snap);

/// <summary>Draws the building tool's base edge, live rectangle and snap indicator above the vector layer.</summary>
public sealed class BuildingPreviewElement : FrameworkElement {
    private readonly OverlayPens _pens = new();
    private BuildingPreview? _preview;
    private GeoViewportProjection _projection;

    public BuildingPreviewElement() {
        IsHitTestVisible = false;
    }

    public void Update(BuildingPreview? preview, GeoViewportProjection projection) {
        var wasVisible = _preview is not null;
        _preview = preview;
        _projection = projection;
        if (wasVisible || preview is not null) InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext) {
        base.OnRender(drawingContext);
        if (_preview is not { } preview) return;

        _pens.Ensure(this);
        if (preview.SecondCorner is { } second) {
            drawingContext.DrawLine(_pens.Solid, _projection.GeoToScreen(preview.FirstCorner), _projection.GeoToScreen(second));
            if (preview.Rectangle.Count >= 4) DrawRectangle(drawingContext, preview.Rectangle);
        } else if (preview.PointerPoint is { } pointer) {
            drawingContext.DrawLine(_pens.Dashed, _projection.GeoToScreen(preview.FirstCorner), _projection.GeoToScreen(pointer));
        }

        if (preview.Snap is { } snap) _pens.DrawSnapIndicator(drawingContext, snap, _projection);
    }

    private void DrawRectangle(DrawingContext drawingContext, IReadOnlyList<GeoPoint> rectangle) {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open()) {
            context.BeginFigure(_projection.GeoToScreen(rectangle[0]), isFilled: true, isClosed: true);
            for (var i = 1; i < rectangle.Count - 1; i++) {
                context.LineTo(_projection.GeoToScreen(rectangle[i]), true, false);
            }
        }
        geometry.Freeze();
        drawingContext.DrawGeometry(_pens.Fill, _pens.Dashed, geometry);
    }
}
