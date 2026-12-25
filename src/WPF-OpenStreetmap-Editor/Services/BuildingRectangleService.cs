using WPF_OpenStreetmap_Editor.Models;

namespace WPF_OpenStreetmap_Editor.Services;

/// <summary>
/// Builds building footprints from the edge through the first two corners and the pointer's
/// perpendicular distance from that edge, matching the JOSM building plugin interaction.
/// </summary>
internal static class BuildingRectangleService {
    internal const double MinimumDimensionMeters = 0.01;

    public static bool TryCreateRectangle(
        GeoPoint firstCorner,
        GeoPoint secondCorner,
        GeoPoint pointer,
        out GeoPoint[] rectangle) {
        rectangle = [];
        if (!firstCorner.IsValid || !secondCorner.IsValid || !pointer.IsValid) return false;

        var frame = LocalMetricFrame.Create(firstCorner);
        var first = frame.Project(firstCorner);
        var second = frame.Project(secondCorner);
        var edgeX = second.X - first.X;
        var edgeY = second.Y - first.Y;
        var edgeLength = Math.Sqrt(edgeX * edgeX + edgeY * edgeY);
        if (edgeLength < MinimumDimensionMeters) return false;

        var target = frame.Project(pointer);
        var depth = ((target.X - first.X) * -edgeY + (target.Y - first.Y) * edgeX) / edgeLength;
        if (Math.Abs(depth) < MinimumDimensionMeters) return false;

        var normalX = -edgeY / edgeLength;
        var normalY = edgeX / edgeLength;
        var third = frame.Unproject(new LocalPoint(second.X + normalX * depth, second.Y + normalY * depth));
        var fourth = frame.Unproject(new LocalPoint(first.X + normalX * depth, first.Y + normalY * depth));
        rectangle = [firstCorner, secondCorner, third, fourth, firstCorner];
        return true;
    }
}
