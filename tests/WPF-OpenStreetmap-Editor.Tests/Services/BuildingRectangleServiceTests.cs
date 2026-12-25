using WPF_OpenStreetmap_Editor.Models;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class BuildingRectangleServiceTests {
    private const double MeterTolerance = 1e-6;

    [Fact]
    public void TryCreateRectangle_HorizontalEdgeAndPointerNorth_ReturnsPerpendicularRectangle() {
        var first = new GeoPoint(10, 50);
        var frame = LocalMetricFrame.Create(first);
        var second = frame.Unproject(new LocalPoint(20, 0));
        var pointer = frame.Unproject(new LocalPoint(7, 5));

        var created = BuildingRectangleService.TryCreateRectangle(first, second, pointer, out var rectangle);

        Assert.True(created);
        Assert.Equal(5, rectangle.Length);
        Assert.Equal(first, rectangle[0]);
        Assert.Equal(second, rectangle[1]);
        Assert.Equal(first, rectangle[4]);
        AssertLocal(frame.Project(rectangle[2]), new LocalPoint(20, 5));
        AssertLocal(frame.Project(rectangle[3]), new LocalPoint(0, 5));
    }

    [Fact]
    public void TryCreateRectangle_PointerSouth_UsesSignedDepth() {
        var first = new GeoPoint(10, 50);
        var frame = LocalMetricFrame.Create(first);
        var second = frame.Unproject(new LocalPoint(20, 0));
        var pointer = frame.Unproject(new LocalPoint(12, -6));

        var created = BuildingRectangleService.TryCreateRectangle(first, second, pointer, out var rectangle);

        Assert.True(created);
        AssertLocal(frame.Project(rectangle[2]), new LocalPoint(20, -6));
        AssertLocal(frame.Project(rectangle[3]), new LocalPoint(0, -6));
    }

    [Fact]
    public void TryCreateRectangle_PointerParallelToEdge_KeepsDepthConstant() {
        var first = new GeoPoint(10, 50);
        var frame = LocalMetricFrame.Create(first);
        var second = frame.Unproject(new LocalPoint(20, 0));
        var leftPointer = frame.Unproject(new LocalPoint(-30, 4));
        var rightPointer = frame.Unproject(new LocalPoint(90, 4));

        Assert.True(BuildingRectangleService.TryCreateRectangle(first, second, leftPointer, out var leftRectangle));
        Assert.True(BuildingRectangleService.TryCreateRectangle(first, second, rightPointer, out var rightRectangle));

        AssertLocal(frame.Project(leftRectangle[2]), frame.Project(rightRectangle[2]));
        AssertLocal(frame.Project(leftRectangle[3]), frame.Project(rightRectangle[3]));
    }

    [Fact]
    public void TryCreateRectangle_RotatedEdge_BuildsOrthogonalSidesWithEqualLength() {
        var first = new GeoPoint(10, 50);
        var frame = LocalMetricFrame.Create(first);
        var second = frame.Unproject(new LocalPoint(6, 8));
        // Midpoint of the edge shifted 6 m along its left normal (-0.8, 0.6).
        var pointer = frame.Unproject(new LocalPoint(-1.8, 7.6));

        var created = BuildingRectangleService.TryCreateRectangle(first, second, pointer, out var rectangle);

        Assert.True(created);
        var a = frame.Project(rectangle[0]);
        var b = frame.Project(rectangle[1]);
        var c = frame.Project(rectangle[2]);
        var d = frame.Project(rectangle[3]);

        var edge = new LocalPoint(b.X - a.X, b.Y - a.Y);
        var side = new LocalPoint(d.X - a.X, d.Y - a.Y);
        Assert.Equal(0, edge.X * side.X + edge.Y * side.Y, MeterTolerance);
        Assert.Equal(Length(side), Length(new LocalPoint(c.X - b.X, c.Y - b.Y)), MeterTolerance);
        AssertLocal(new LocalPoint(c.X - d.X, c.Y - d.Y), edge);

        // Pointer sits 6 m to the left of the edge, so the rectangle side must also be 6 m long.
        Assert.Equal(6, Length(side), MeterTolerance);
    }

    [Fact]
    public void TryCreateRectangle_DegenerateInputs_ReturnFalse() {
        var first = new GeoPoint(10, 50);
        var frame = LocalMetricFrame.Create(first);
        var second = frame.Unproject(new LocalPoint(20, 0));
        var pointer = frame.Unproject(new LocalPoint(7, 5));

        Assert.False(BuildingRectangleService.TryCreateRectangle(first, first, pointer, out var identical));
        Assert.Empty(identical);

        var shortSecond = frame.Unproject(new LocalPoint(BuildingRectangleService.MinimumDimensionMeters / 2, 0));
        Assert.False(BuildingRectangleService.TryCreateRectangle(first, shortSecond, pointer, out var shortEdge));
        Assert.Empty(shortEdge);

        var collinearPointer = frame.Unproject(new LocalPoint(10, 0));
        Assert.False(BuildingRectangleService.TryCreateRectangle(first, second, collinearPointer, out var flat));
        Assert.Empty(flat);

        Assert.False(BuildingRectangleService.TryCreateRectangle(new GeoPoint(double.NaN, 0), second, pointer, out var invalid));
        Assert.Empty(invalid);
    }

    private static void AssertLocal(LocalPoint actual, LocalPoint expected) {
        Assert.Equal(expected.X, actual.X, MeterTolerance);
        Assert.Equal(expected.Y, actual.Y, MeterTolerance);
    }

    private static double Length(LocalPoint vector) => Math.Sqrt(vector.X * vector.X + vector.Y * vector.Y);
}
