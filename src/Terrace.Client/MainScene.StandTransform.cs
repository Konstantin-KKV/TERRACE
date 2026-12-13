using System;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Button _turnStandLayer, _layerVisibility;
    private OptionButton _standLayerOpacity;

    private void BuildStandTransforms(Container parent)
    {
        _layerVisibility = AddButton(parent, string.Empty, () =>
        {
            if (!HasSelectedLayer) return;
            var current = _draftLayers[_selectedLayer];
            RecordLayerEdit("visibility");
            _draftLayers[_selectedLayer] = current with { Hidden = !current.Hidden };
            ShowDesign();
        });
        _layerVisibility.Name = "design-layer-visibility";
        _turnStandLayer = AddButton(parent, _russian ? "Повернуть на 90°" : "Turn 90°", RotateStandLayer);
        _turnStandLayer.Name = "design-layer-rotate";
        _standLayerOpacity = new OptionButton
        {
            Name = "design-layer-opacity",
            AccessibilityName = _russian ? "Плотность заполнения слоя" : "Layer coverage",
            TooltipText = _russian ? "Доля мест, занятых материалом слоя" : "Share of supporter positions covered by this layer"
        };
        foreach (var coverage in new[] { 0, 25, 50, 75, 100 })
            _standLayerOpacity.AddItem(CoverageLabel(coverage), coverage);
        parent.AddChild(_standLayerOpacity);
        _standLayerOpacity.ItemSelected += index =>
        {
            if (_selectedLayer < 0 || _selectedLayer >= _draftLayers.Count) return;
            var prior = _draftLayers[_selectedLayer];
            var transparency = 100 - _standLayerOpacity.GetItemId((int)index);
            if (prior.TransparencyPercent == transparency) return;
            RecordLayerEdit("coverage");
            _draftLayers[_selectedLayer] = prior with { TransparencyPercent = transparency };
            ShowDesign();
        };
    }

    private string CoverageLabel(int coverage) =>
        _russian ? $"Заполнение {coverage} %" : $"Coverage {coverage}%";

    private void RefreshStandTransforms()
    {
        if (_turnStandLayer is null) return;
        var layer = _selectedLayer >= 0 && _selectedLayer < _draftLayers.Count ? _draftLayers[_selectedLayer] : null;
        var sector = StandDesignCatalog.FindSector(DraftField(_designSector));
        _layerVisibility.Disabled = layer is null;
        _layerVisibility.Text = layer?.Hidden == true ? (_russian ? "Показать слой" : "Show layer") : (_russian ? "Скрыть слой" : "Hide layer");
        _turnStandLayer.Disabled = layer is null || sector is null || layer.Width > sector.Rows || layer.Height > sector.Columns;
        _turnStandLayer.TooltipText = layer is null ? (_russian ? "Выберите слой" : "Select a layer")
            : _turnStandLayer.Disabled ? (_russian ? "После поворота слой выйдет за границы сектора" : "The rotated layer would not fit this sector")
            : (_russian ? $"Текущий угол {layer.QuarterTurns * 90}°" : $"Current angle {layer.QuarterTurns * 90}°");
        _standLayerOpacity.Disabled = layer is null;
        var coverage = 100 - (layer?.TransparencyPercent ?? 0);
        // Saves and data-driven drafts may use intermediate percentages.
        if (_standLayerOpacity.ItemCount > 5)
            _standLayerOpacity.RemoveItem(5);
        var index = _standLayerOpacity.GetItemIndex(coverage);
        if (index < 0)
        {
            _standLayerOpacity.AddItem(CoverageLabel(coverage), coverage);
            index = _standLayerOpacity.ItemCount - 1;
        }
        _standLayerOpacity.Select(index);
    }

    private void RotateStandLayer()
    {
        if (_selectedLayer < 0 || _selectedLayer >= _draftLayers.Count) return;
        var layer = _draftLayers[_selectedLayer];
        var sector = StandDesignCatalog.FindSector(DraftField(_designSector));
        if (sector is null || layer.Width > sector.Rows || layer.Height > sector.Columns) return;
        RecordLayerEdit("rotate");
        _draftLayers[_selectedLayer] = layer with
        {
            QuarterTurns = (layer.QuarterTurns + 1) % 4,
            Width = layer.Height,
            Height = layer.Width,
            Row = Math.Clamp(layer.Row, 0, sector.Rows - layer.Width),
            Column = Math.Clamp(layer.Column, 0, sector.Columns - layer.Height)
        };
        ReadLayer(_selectedLayer);
        ShowDesign();
    }
}
