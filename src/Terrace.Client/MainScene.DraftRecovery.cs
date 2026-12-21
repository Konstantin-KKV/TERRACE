using System;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;

public partial class MainScene
{
    private Button _recoverDraft;
    private WorkshopOrigin _recoveryRead;
    private WorkshopDraft _lastCheckpoint;

    private string WorkFolder => ProjectSettings.GlobalizePath(StudyFolder + "workshop-v1");

    private WorkshopOrigin DraftOwner() => new(_saveSlot, _world.RandomSeed,
        GetSelectedOrganization().Id.Value, _editedDesign?.Value,
        _editedDesign is { } id ? _simulator.GetStandDesign(id).Latest.Number : 0);

    private bool WorkbenchClean()
    {
        if (_gestureBefore != null || _layerUndo.Count != 0 || _layerRedo.Count != 0 ||
            _linkedCuts.Count != 0 || _lockedCuts.Count != 0) return false;
        return _editedDesign is { } id
            ? SavedStandMatchesDraft(_simulator.GetStandDesign(id))
            : _draftLayers.Count == 0 && _designName.Text.Length == 0 && DraftAuthor()==null;
    }

    private void BuildDraftRecovery(Container parent)
    {
        _recoverDraft = AddButton(parent,"",RecoverDraft);
        _recoverDraft.Name = "design-recover";
        _recoverDraft.Visible = false;
        _recoverDraft.CustomMinimumSize = new Vector2(0,44);
        _recoverDraft.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _recoverDraft.AddThemeFontSizeOverride("font_size",18);
        _recoveryRead = null;
    }

    private void PresentDraftRecovery()
    {
        if (_recoverDraft == null) return;
        var origin = DraftOwner();
        if (_recoveryRead != origin)
        {
            _recoveryRead = origin;
            _lastCheckpoint = null;
            try { _lastCheckpoint = WorkshopDraft.Read(WorkFolder,origin); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _statusLabel.Text = BiographyText("Could not read the local draft.","Не удалось прочитать местный черновик.");
            }
        }
        var copy = _lastCheckpoint;
        _recoverDraft.Visible = copy != null && WorkbenchClean() &&
            (origin.Design is null || copy.Title == _designName.Text) &&
            (copy.Locked.Length > 0 || copy.Linked.Length > 0 || copy.Sector != DraftField(_designSector) ||
                !StandDesignGeometry.SameArtwork(copy.Layers,_draftLayers));
        if (!_recoverDraft.Visible) return;
        var caption = string.IsNullOrWhiteSpace(copy.Title)
            ? BiographyText("Untitled","Без названия") : copy.Title;
        var source = origin.Design == null ? "" : $"   /   r{origin.Revision}";
        _recoverDraft.Text = BiographyText("Recover draft","Восстановить черновик") + "\n" + FormatDate(copy.EditedOn) + source;
        _recoverDraft.AccessibilityDescription = _recoverDraft.TooltipText =
            caption + source + "   ·   " + BiographyText($"Layers: {copy.Layers.Length}. Resume without saving or paying.",
                $"Слоёв: {copy.Layers.Length}. Продолжить без сохранения версии и оплаты.");
    }

    private void RecoverDraft()
    {
        if (!_recoverDraft.Visible || !WorkbenchClean() || _lastCheckpoint is not { } copy || DraftOwner() != copy.Origin ||
            (_editedDesign != null && copy.Title != _designName.Text)) return;
        SetDraftField(_designSector,copy.Sector);
        if (_editedDesign==null) FillDraftAuthors(GetSelectedOrganization(),copy.Signatory);
        _designName.Text = copy.Title;
        _draftLayers.Clear();
        _draftLayers.AddRange(copy.Layers);
        _lockedCuts.UnionWith(copy.Locked);
        _linkedCuts.UnionWith(copy.Linked);
        _selectedLayer = copy.Selected;
        if (HasSelectedLayer) ReadLayer(_selectedLayer);
        ShowDesign();
        _designCanvas.GrabFocus();
        _statusLabel.Text = BiographyText("Draft recovered locally. Save when ready to create a revision.",
            "Черновик восстановлен. Сохраните его, когда будете готовы создать версию.");
    }

    private void CheckpointDraft()
    {
        // The layout can refresh for every pointer position. Only a finished
        // gesture enters local recovery, following the same boundary as Undo.
        if (_gestureBefore != null || _draftLayers.Count == 0 || WorkbenchClean()) return;
        Guid[] Marks(System.Collections.Generic.HashSet<Guid> marked) => _draftLayers
            .Where(item => item.LayerId is Guid id && marked.Contains(id))
            .Select(item => item.LayerId.Value).ToArray();
        var copy = new WorkshopDraft(DraftOwner(),_world.CurrentDate,_designName.Text,DraftField(_designSector),
            _draftLayers.ToArray(),_selectedLayer,Marks(_lockedCuts),Marks(_linkedCuts)) { Signatory = DraftAuthor()?.Value };
        if (_lastCheckpoint != null && copy.SameContent(_lastCheckpoint)) return;
        try
        {
            if (copy.Checkpoint(WorkFolder)) _lastCheckpoint = copy;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _statusLabel.Text = BiographyText("Could not save local recovery. Keep the editor open or save a revision.",
                "Не удалось записать черновик. Оставьте редактор открытым или сохраните версию.");
        }
    }

    private void RetireCheckpoint(WorkshopOrigin key)
    {
        if (_lastCheckpoint?.Origin != key) return;
        _lastCheckpoint = null;
        try { WorkshopDraft.Retire(WorkFolder,key); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("Workshop checkpoint retirement failed after saving.");
        }
    }
}
