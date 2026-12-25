using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using WPF_OpenStreetmap_Editor.Controls;
using WPF_OpenStreetmap_Editor.Models;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor;

/// <summary>
/// Building rectangle tool: two clicks define one building edge and the pointer's perpendicular
/// distance from that edge stretches the rectangle, like JOSM's building plugin.
/// </summary>
public partial class MainWindow {
    private GeoPoint? _buildingFirstCorner;
    private GeoPoint? _buildingSecondCorner;
    private SnapTarget? _buildingSnap;
    private GeoPoint? _buildingPointerGeo;

    private void BuildingTool_Click(object sender, RoutedEventArgs e) => SetEditorMode(EditorMode.BuildBuilding);

    private void HandleBuildingMouseDown(Point position, int clickCount) {
        if (clickCount >= 2) return;

        EnsureDocument();
        UpdateBuildingHover(position);
        if (_buildingFirstCorner is null) {
            if (!TryResolveSnapPoint(_buildingSnap, position, out var firstCorner)) return;

            _buildingFirstCorner = firstCorner;
            UpdateBuildingPreviewLayer();
            return;
        }

        if (_buildingSecondCorner is null) {
            if (!TryResolveSnapPoint(_buildingSnap, position, out var secondCorner)) return;

            var frame = LocalMetricFrame.Create(_buildingFirstCorner.Value);
            var edge = frame.GetDelta(_buildingFirstCorner.Value, secondCorner);
            if (Math.Sqrt(edge.X * edge.X + edge.Y * edge.Y) < BuildingRectangleService.MinimumDimensionMeters) return;

            _buildingSecondCorner = secondCorner;
            _buildingSnap = null;
            UpdateBuildingPreviewLayer();
            return;
        }

        if (_buildingPointerGeo is { } pointer &&
            BuildingRectangleService.TryCreateRectangle(
                _buildingFirstCorner.Value,
                _buildingSecondCorner.Value,
                pointer,
                out var rectangle)) {
            CommitBuildingRectangle(rectangle);
        }
    }

    private void UpdateBuildingHover(Point position) {
        if (_document is null) {
            ClearBuildingHover();
            return;
        }

        var projection = CreateViewportProjection();
        _buildingPointerGeo = projection.ScreenToGeo(position);
        _buildingSnap = _buildingSecondCorner is null
            ? DrawSnapService.FindSnapTarget(GetInteractionCandidates(), position, projection)
            : null;
        Cursor = Cursors.Cross;
        _viewModel.MeasurementStatus = L.GetString("Main.Measure.BuildingHint");
        if (_hoveredFeature is not null || _hoveredVertex is not null) {
            _hoveredFeature = null;
            _hoveredVertex = null;
            UpdateVectorLayer();
        } else {
            UpdateBuildingPreviewLayer();
        }
    }

    private void ClearBuildingHover() {
        if (_buildingSnap is null && _buildingPointerGeo is null) return;

        _buildingSnap = null;
        _buildingPointerGeo = null;
        UpdateBuildingPreviewLayer();
    }

    private bool RemoveLastBuildingCorner() {
        if (_buildingSecondCorner is not null) {
            _buildingSecondCorner = null;
        } else if (_buildingFirstCorner is not null) {
            _buildingFirstCorner = null;
        } else {
            return false;
        }

        UpdateBuildingHover(Mouse.GetPosition(MapViewport));
        UpdateDocumentUi();
        return true;
    }

    private void FinishBuildingRectangle() {
        GeoPoint[]? rectangle = null;
        if (_buildingFirstCorner is { } first &&
            _buildingSecondCorner is { } second &&
            _buildingPointerGeo is { } pointer &&
            BuildingRectangleService.TryCreateRectangle(first, second, pointer, out var built)) {
            rectangle = built;
        }

        if (rectangle is null) {
            ResetBuildingTool();
            return;
        }

        CommitBuildingRectangle(rectangle);
    }

    private void CommitBuildingRectangle(IReadOnlyList<GeoPoint> rectangle) {
        var feature = new MapFeature {
            GeometryType = MapGeometryType.Polygon,
            Parts = [new List<GeoPoint>(rectangle)],
            Attributes = new Dictionary<string, string>(StringComparer.Ordinal) {
                ["building"] = "yes"
            }
        };
        ResetBuildingTool();
        if (!Editor.Execute(new AddFeatureCommand(feature))) {
            UpdateDocumentUi();
            return;
        }

        SetSelectedFeatures([feature]);
        RefreshFeatureList();
        UpdateVectorLayer();
        UpdateDocumentUi();
    }

    private void CancelBuildingRectangle() {
        if (_buildingFirstCorner is null &&
            _buildingSecondCorner is null &&
            _buildingSnap is null &&
            _buildingPointerGeo is null) {
            return;
        }

        ResetBuildingTool();
        UpdateDocumentUi();
    }

    private void ResetBuildingTool() {
        _buildingFirstCorner = null;
        _buildingSecondCorner = null;
        _buildingSnap = null;
        _buildingPointerGeo = null;
        UpdateBuildingPreviewLayer();
    }

    private void UpdateBuildingPreviewLayer() {
        BuildingPreviewLayer?.Update(CreateBuildingPreview(), CreateViewportProjection());
    }

    private BuildingPreview? CreateBuildingPreview() {
        if (_editorMode != EditorMode.BuildBuilding || _buildingFirstCorner is not { } first) return null;

        if (_buildingSecondCorner is not { } second) {
            return new BuildingPreview(first, null, _buildingSnap?.Point ?? _buildingPointerGeo, [], _buildingSnap);
        }

        IReadOnlyList<GeoPoint> rectangle = _buildingPointerGeo is { } pointer &&
            BuildingRectangleService.TryCreateRectangle(first, second, pointer, out var built)
                ? built
                : [];
        return new BuildingPreview(first, second, _buildingPointerGeo, rectangle, null);
    }
}
