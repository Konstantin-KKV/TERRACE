using System;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private LineEdit _cutName;
    private Guid? _namedCut;
    private Vector2? _layerPointer;

    private void BuildLayerName(Container settings)
    {
        var line = _cutName = new LineEdit
        {
            Name = "design-layer-name",
            PlaceholderText = BiographyText("Layer name","Название слоя"),
            MaxLength = StandDesignGeometry.MaximumLayerName,
            CustomMinimumSize = new Vector2(220,44),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClearButtonEnabled = true, Visible = false
        };
        settings.AddChild(line);
        line.AccessibilityName = line.PlaceholderText;
        line.TooltipText = line.AccessibilityDescription = BiographyText(
            "Optional layer name. Clear it to restore the automatic label. The name stays off the print.",
            "Имя слоя не печатается. Очистите поле, чтобы вернуть автоматическую подпись.");
        foreach (var style in new[] { "normal", "read_only" })
            TerracePresentation.UseStyle(line,style,TerraceDesign.FlatStyle(TerraceDesign.Base,TerraceDesign.Rule,9,6));
        line.AddThemeColorOverride("font_color",TerraceDesign.Text);
        line.AddThemeColorOverride("font_placeholder_color",TerraceDesign.Muted);
        line.AddThemeColorOverride("font_uneditable_color",TerraceDesign.Muted);
        void Commit(string raw)
        {
            if (!HasSelectedLayer || CutLocked(_selectedLayer)) return;
            var layer = _draftLayers[_selectedLayer];
            if (_namedCut == null || layer.LayerId != _namedCut) return;
            var name = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
            if (!StandDesignGeometry.ValidLayerName(name))
            {
                line.Text = layer.LayerName ?? "";
                _statusLabel.Text = BiographyText("Use a single line of printable characters.",
                    "Введите имя в одну строку без служебных знаков.");
                return;
            }
            if (name == layer.LayerName) return;
            RecordCoalescedEdit("layer-name","edit");
            _draftLayers[_selectedLayer] = layer with { LayerName = name };
            DropEmptyStep();
            ShowDesign();
        }
        line.TextChanged += Commit;
        line.FocusExited += () =>
        {
            if (line != _cutName || !line.IsInsideTree() || !HasSelectedLayer ||
                _namedCut != _draftLayers[_selectedLayer].LayerId) return;
            // Paste followed immediately by Enter can precede the deferred TextChanged signal.
            Commit(line.Text);
            _coalescedEdit = null;
            line.Text = _draftLayers[_selectedLayer].LayerName ?? "";
        };
        line.TextSubmitted += _ => _designLayerList.GrabFocus();
    }

    private void SyncLayerName(DesignElement cut)
    {
        if (_cutName == null) return;
        _cutName.Visible = cut != null;
        if (!_cutName.HasFocus() || _namedCut != cut?.LayerId)
            _cutName.Text = cut?.LayerName ?? "";
        _namedCut = cut?.LayerId;
        _cutName.Editable = _namedCut.HasValue && !CutLocked(_selectedLayer);
    }

    private bool MayMoveCut(int source, int destination)
    {
        if (source < 0 || destination < 0 || source >= _draftLayers.Count ||
            destination >= _draftLayers.Count || source == destination) return false;
        for (int i = Math.Min(source,destination); i <= Math.Max(source,destination); i++)
            if (CutLocked(i)) return false;
        return true;
    }

    private void ReorderCut(int source, int destination)
    {
        if (!MayMoveCut(source,destination)) return;
        var cut = _draftLayers[source];
        RecordLayerEdit("order");
        _draftLayers.RemoveAt(source);
        _draftLayers.Insert(destination,cut);
        ReadLayer(destination);
        ShowDesign();
    }

    private void BindLayerDrag(ItemList list)
    {
        list.AccessibilityDescription = BiographyText(
            "Drag a layer onto a different row or use the raise and lower buttons. Locked layers stay in place.",
            "Перетащите слой на другую строку или воспользуйтесь стрелками. Закреплённые слои остаются на месте.");
        // Accept only this list's current cut. Recheck the stable ID and locks at
        // release in case the draft or selection changed during a drag.
        int source = -1;
        string token = null;
        Variant Start(Vector2 pointer)
        {
            source = list.GetItemAtPosition(pointer,true);
            token = null;
            if (source < 0 || source >= _draftLayers.Count || CutLocked(source) ||
                _draftLayers[source].LayerId is not Guid id) return default;
            token = $"layer:{list.GetInstanceId()}:{id:N}";
            var slip = new Button { Text = list.GetItemText(source), Icon = list.GetItemIcon(source),
                MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(180,46) };
            list.SetDragPreview(slip);
            return token;
        }
        // Godot may sample the desktop cursor for drop callbacks. The latest
        // viewport event also works for forwarded input and scaled windows.
        int Destination(Vector2 pointer)
        {
            if (_layerPointer is Vector2 last)
                pointer = list.GetGlobalTransformWithCanvas().AffineInverse() * last;
            return list.GetItemAtPosition(pointer,true);
        }
        bool Accept(Vector2 pointer, Variant data)
        {
            if (token == null || data.VariantType != Variant.Type.String || data.AsString() != token ||
                !MayMoveCut(source,Destination(pointer))) return false;
            return _draftLayers[source].LayerId is Guid id && token == $"layer:{list.GetInstanceId()}:{id:N}";
        }
        void Drop(Vector2 pointer, Variant data)
        {
            if (!Accept(pointer,data)) return;
            token = null;
            ReorderCut(source,Destination(pointer));
            list.GrabFocus();
        }
        list.SetDragForwarding(Callable.From<Vector2,Variant>(Start),
            Callable.From<Vector2,Variant,bool>(Accept),Callable.From<Vector2,Variant>(Drop));
    }
}
