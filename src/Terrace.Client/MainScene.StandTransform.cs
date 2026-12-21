using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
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
            if (!HasSelectedLayer || CutLocked(_selectedLayer)) return;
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
            if (CutLocked(_selectedLayer)) { RefreshStandTransforms(); return; }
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
        RefreshLinkedCuts();
        var locked = CutLocked(_selectedLayer);
        _layerVisibility.Disabled = layer is null || locked;
        _layerVisibility.Text = layer?.Hidden == true ? (_russian ? "Показать слой" : "Show layer") : (_russian ? "Скрыть слой" : "Hide layer");
        _turnStandLayer.Disabled = locked || layer is null || sector is null || layer.Width > sector.Rows || layer.Height > sector.Columns;
        _turnStandLayer.TooltipText = layer is null ? (_russian ? "Выберите слой" : "Select a layer")
            : locked ? LockedReason : _turnStandLayer.Disabled ? (_russian ? "После поворота слой выйдет за границы сектора" : "The rotated layer would not fit this sector")
            : (_russian ? $"Текущий угол {layer.QuarterTurns * 90}°" : $"Current angle {layer.QuarterTurns * 90}°");
        var together=ActiveLinkedCuts();
        _turnStandLayer.Text=together.Length>0
            ? BiographyText("Turn set 90°","Группу на 90°")
            : BiographyText("Turn 90°","Повернуть на 90°");
        if (together.Length>0)
        {
            var reason=BatchProblem(together,"turn");
            if (reason==null && sector!=null)
            {
                var extent=LinkedBounds(_draftLayers,together).Size;
                if (extent.X>sector.Rows || extent.Y>sector.Columns)
                    reason=BiographyText("The rotated set would not fit this sector.",
                        "После поворота группа выйдет за границы сектора.");
            }
            SetAvailability(_turnStandLayer,reason);
            _turnStandLayer.TooltipText=reason ?? BiographyText("Rotate all marked layers around their common frame.",
                "Повернуть все отмеченные слои в общей рамке.");
        }
        _standLayerOpacity.Disabled = layer is null || locked;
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

    // Pins belong to the editing desk, never to the saved print or the coverage calculation.
    private readonly HashSet<Guid> _linkedCuts = new(), _lockedCuts = new();
    private Button _linkCut, _pinCut, _clearCuts;
    private readonly Dictionary<string, Button> _batchTools = new();
    private string LockedReason => BiographyText("Unlock the layer first", "Сначала снимите замок");
    private bool CutLocked(int index) => index >= 0 && index < _draftLayers.Count
        && _draftLayers[index].LayerId is Guid id && _lockedCuts.Contains(id);
    private bool ChangesLockedCut(LayerDraftStep step)
    {
        if (_lockedCuts.Count == 0) return false;
        for (int i = 0; i < _draftLayers.Count; i++)
        {
            if (!CutLocked(i)) continue;
            var pinned = Array.IndexOf(step.Layers, _draftLayers[i]);
            if (pinned < 0) return true;
            // Undo must respect the same barrier as drag reorder. Adding or removing
            // an unrelated cut before the pin is fine if no surviving cut crosses it.
            for (int j = 0; j < _draftLayers.Count; j++)
            {
                if (j == i || _draftLayers[j].LayerId is not Guid id) continue;
                int other = Array.FindIndex(step.Layers, cut => cut.LayerId == id);
                if (other >= 0 && (j < i) != (other < pinned)) return true;
            }
        }
        return false;
    }

    private void BuildLinkedCuts(Container board)
    {
        var row = new HFlowContainer();
        board.AddChild(row);
        void Toggle(HashSet<Guid> ids)
        {
            if (!HasSelectedLayer || _draftLayers[_selectedLayer].LayerId is not Guid id) return;
            if (!ids.Add(id)) ids.Remove(id);
            _coalescedEdit = null;
            ShowDesign();
        }
        _linkCut = AddButton(row, "", () => Toggle(_linkedCuts));
        _linkCut.Name = "design-link";
        _linkCut.TooltipText = _linkCut.AccessibilityDescription = BiographyText(
            "Mark two or more layers. Drag one by its body or use the arrow keys to move them together.",
            "Отметьте несколько слоёв. Перетащите один из них за середину или двигайте всю группу стрелками.");
        _pinCut = AddButton(row, "", () => Toggle(_lockedCuts));
        _pinCut.Name = "design-lock";
        _clearCuts = AddButton(row, BiographyText("Clear group", "Разгруппировать"), () => { _linkedCuts.Clear(); _coalescedEdit = null; ShowDesign(); });
        _clearCuts.Name = "design-unlink";
        foreach (var (action, label) in new[] {
            ("left", BiographyText("Left", "Влево")), ("right", BiographyText("Right", "Вправо")),
            ("up", BiographyText("Up", "Вверх")), ("down", BiographyText("Down", "Вниз")),
            ("flip", BiographyText("Reflect", "Отразить")), ("copy", BiographyText("Copy set", "Копия набора")),
            ("ink", BiographyText("Apply ink", "Нанести цвет")),
            ("across", BiographyText("Space across","Распределить по ширине")),
            ("downward", BiographyText("Space vertically","Распределить по высоте")) })
        {
            var button = AddButton(row, label, () => ApplyBatch(action));
            button.Name = "design-batch-" + action;
            _batchTools[action] = button;
        }
        _batchInk = CultureEnum<DesignColour>(row, WorkshopUi("colour"), WorkshopColour);
        _batchInk.Name = "design-batch-colour";
    }

    private OptionButton _batchInk;
    private int[] BatchIndices()
    {
        var marked = Enumerable.Range(0, _draftLayers.Count)
            .Where(i => _draftLayers[i].LayerId is Guid id && _linkedCuts.Contains(id)).ToArray();
        return marked.Length > 0 || !HasSelectedLayer ? marked : new[] { _selectedLayer };
    }

    private void RefreshLinkedCuts()
    {
        if (_linkCut is null) return;
        var ids = BatchIndices();
        bool marked = HasSelectedLayer && _draftLayers[_selectedLayer].LayerId is Guid key && _linkedCuts.Contains(key);
        _linkCut.Disabled = _pinCut.Disabled = !HasSelectedLayer;
        _linkCut.Text = marked ? BiographyText("Unmark", "Убрать из группы") : BiographyText("Mark", "В группу");
        _pinCut.Text = CutLocked(_selectedLayer) ? BiographyText("Unlock", "Снять замок") : BiographyText("Lock", "Закрепить");
        _clearCuts.Visible = ids.Any(i => _draftLayers[i].LayerId is Guid id && _linkedCuts.Contains(id));
        _clearCuts.Text = BiographyText($"Clear group ({ids.Length})", $"Разгруппировать ({ids.Length})");
        foreach (var (action, button) in _batchTools)
            SetAvailability(button, BatchProblem(ids, action));
    }

    private string BatchProblem(int[] ids, string action)
    {
        if (ids.Length == 0 || DesignSector() is not { } sector) return WorkshopUi("select-layer-first");
        if (ids.Any(CutLocked)) return LockedReason;
        if (ids.Any(i => _draftLayers[i].Hidden))
            return BiographyText("Show hidden layers in the set first.","Сначала покажите скрытые слои в группе.");
        if (action == "copy" && ids.Length + _draftLayers.Count > StandDesignCatalog.MaximumLayers)
            return WorkshopUi("layers-full", StandDesignCatalog.MaximumLayers);
        foreach (var i in ids)
        {
            var layer = _draftLayers[i];
            if (!LayerSound(layer, sector) || (action switch
            {
                "left" => layer.Column == 0, "right" => layer.Column + layer.Width >= sector.Columns,
                "up" => layer.Row == 0, "down" => layer.Row + layer.Height >= sector.Rows, _ => false
            })) return WorkshopUi("align-no-room");
        }
        if (action is "across" or "downward")
        {
            if (ids.Length < 2) return BiographyText("Mark at least two layers.","Включите в группу хотя бы два слоя.");
            var layout = SpacedCuts(ids,sector,action == "across");
            if (layout == null) return WorkshopUi("align-no-room");
            if (layout.SequenceEqual(ids.Select(i => _draftLayers[i]))) return WorkshopUi("align-already");
        }
        return null;
    }

    private int[] ActiveLinkedCuts()
    {
        if (!HasSelectedLayer || _linkedCuts.Count < 2 ||
            _draftLayers[_selectedLayer].LayerId is not Guid id || !_linkedCuts.Contains(id))
            return Array.Empty<int>();
        var ids = BatchIndices();
        return ids.Length > 1 ? ids : Array.Empty<int>();
    }

    private static Rect2I LinkedBounds(IReadOnlyList<DesignElement> layers, int[] ids)
    {
        int left = ids.Min(i => layers[i].Column), top = ids.Min(i => layers[i].Row);
        return new Rect2I(left, top, ids.Max(i => layers[i].Column + layers[i].Width) - left,
            ids.Max(i => layers[i].Row + layers[i].Height) - top);
    }

    // True consumes the input even on a blocked move. Do not fall back to moving
    // the anchor alone just because another member is hidden, pinned or at the edge.
    private bool TryMoveLinked(Vector2I target, StandSector sector, bool pointer)
    {
        var ids = ActiveLinkedCuts();
        if (ids.Length == 0) return false;
        if (BatchProblem(ids, "move") is { } reason)
        {
            _statusLabel.Text = reason;
            return true;
        }

        // BoxProposed is absolute in the original pointer frame. Always derive every
        // position from that same snapshot, including the trip back to the start.
        IReadOnlyList<DesignElement> basis = pointer && _gestureBefore != null
            ? _gestureBefore.Layers : _draftLayers;
        var anchor = basis[_selectedLayer];
        var bounds = LinkedBounds(basis, ids);
        int Offset(int origin, int extent, int limit, int delta)
        {
            int next = Math.Clamp(origin + delta, 0, limit - extent);
            if (_snapToGuide.ButtonPressed)
                next = CutSpacing.Snap(origin, next, extent, limit, SafeInset);
            return next - origin;
        }
        int dx = Offset(bounds.Position.X, bounds.Size.X, sector.Columns, target.X - anchor.Column);
        int dy = Offset(bounds.Position.Y, bounds.Size.Y, sector.Rows, target.Y - anchor.Row);
        if (_draftLayers[_selectedLayer].Column == anchor.Column + dx &&
            _draftLayers[_selectedLayer].Row == anchor.Row + dy) return true;

        if (pointer) _gestureBefore ??= new LayerDraftStep(_draftLayers.ToArray(), _selectedLayer, "move");
        else RecordCoalescedEdit("linked-move", "move");
        foreach (int i in ids)
        {
            var cut = basis[i];
            _draftLayers[i] = cut with { Column = cut.Column + dx, Row = cut.Row + dy };
        }
        if (!pointer) DropEmptyStep();
        ReadLayer(_selectedLayer);
        ShowDesign();
        return true;
    }

    private DesignElement[] SpacedCuts(int[] ids, StandSector sector, bool across)
    {
        var cuts = ids.Select(i => _draftLayers[i]).ToArray();
        var offsets = CutSpacing.Spread(cuts.Select(c => across ? (c.Column,c.Width) : (c.Row,c.Height)).ToArray(),
            across ? sector.Columns : sector.Rows,SafeInset);
        return offsets == null ? null : cuts.Select((cut,i) => across
            ? cut with { Column = offsets[i] } : cut with { Row = offsets[i] }).ToArray();
    }

    private void ApplyBatch(string action)
    {
        var ids = BatchIndices();
        if (BatchProblem(ids, action) is not null) return;
        var axis = ids.Min(i => _draftLayers[i].Column) + ids.Max(i => _draftLayers[i].Column + _draftLayers[i].Width);
        var next = action is "across" or "downward" ? SpacedCuts(ids,DesignSector(),action == "across") : ids.Select(i => {
            var cut = _draftLayers[i];
            return action switch
            {
                "left" => cut with { Column = cut.Column - 1 }, "right" => cut with { Column = cut.Column + 1 },
                "up" => cut with { Row = cut.Row - 1 }, "down" => cut with { Row = cut.Row + 1 },
                "flip" => cut with { Column = axis - cut.Column - cut.Width, Mirrored = !cut.Mirrored },
                "copy" => cut with { LayerId = Guid.NewGuid() },
                _ => cut with { Colour = DraftEnum<DesignColour>(_batchInk) }
            };
        }).ToArray();
        if (next.SequenceEqual(ids.Select(i => _draftLayers[i]))) return;
        RecordLayerEdit(action == "copy" ? "add" : action is "flip" or "ink" ? "replace" : "move");
        if (action == "copy")
        {
            _linkedCuts.Clear();
            _draftLayers.AddRange(next);
            foreach (var cut in next) _linkedCuts.Add(cut.LayerId.Value);
            _selectedLayer = _draftLayers.Count - 1;
        }
        else for (int j = 0; j < ids.Length; j++) _draftLayers[ids[j]] = next[j];
        if (HasSelectedLayer) ReadLayer(_selectedLayer);
        ShowDesign();
    }

    private void RotateStandLayer()
    {
        if (_selectedLayer < 0 || _selectedLayer >= _draftLayers.Count) return;
        if (CutLocked(_selectedLayer)) return;
        var layer = _draftLayers[_selectedLayer];
        var sector = StandDesignCatalog.FindSector(DraftField(_designSector));
        if (sector is null || layer.Width > sector.Rows || layer.Height > sector.Columns) return;
        var ids=ActiveLinkedCuts();
        if (ids.Length>0)
        {
            if (BatchProblem(ids,"turn")!=null) return;
            var bounds=LinkedBounds(_draftLayers,ids);
            if (bounds.Size.X>sector.Rows || bounds.Size.Y>sector.Columns) return;
            int x=Math.Min(bounds.Position.X,sector.Columns-bounds.Size.Y);
            int y=Math.Min(bounds.Position.Y,sector.Rows-bounds.Size.X);
            var proposed=ids.Select(i=>
            {
                var piece=_draftLayers[i];
                return piece with
                {
                    Column=x+bounds.End.Y-piece.Row-piece.Height,
                    Row=y+piece.Column-bounds.Position.X,
                    QuarterTurns=(piece.QuarterTurns+(piece.Mirrored ? 3 : 1))%4,
                    Width=piece.Height, Height=piece.Width
                };
            }).ToArray();
            if (proposed.Any(p=>!LayerSound(p,sector))) return;
            RecordLayerEdit("rotate");
            for (int j=0;j<ids.Length;j++) _draftLayers[ids[j]]=proposed[j];
            ReadLayer(_selectedLayer);
            ShowDesign();
            return;
        }
        RecordLayerEdit("rotate");
        _draftLayers[_selectedLayer] = layer with
        {
            QuarterTurns = (layer.QuarterTurns + (layer.Mirrored ? 3 : 1)) % 4,
            Width = layer.Height,
            Height = layer.Width,
            Row = Math.Clamp(layer.Row, 0, sector.Rows - layer.Width),
            Column = Math.Clamp(layer.Column, 0, sector.Columns - layer.Height)
        };
        ReadLayer(_selectedLayer);
        ShowDesign();
    }
}
