using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private PanelContainer _orderBench;
    private Label _orderProofTitle;
    private Label _orderCuts;
    private Label _orderNotice;

    private void BuildOrderBench()
    {
        _orderBench = new PanelContainer { Name = "workshop-order-proof" };
        var desk = TerraceDesign.Binding("panel_dark", 16, 11, TerraceDesign.Panel, TerraceDesign.Rule);
        TerracePresentation.UseStyle(_orderBench, "panel", desk);
        _choreographySection.AddChild(_orderBench);
        var row = Columns(_orderBench, 24);
        _choreoGrid.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(_choreoGrid);
        var terms = ColumnBody(row);
        TerraceDesign.Space.Stack(terms, 4);
        _orderProofTitle = HomeOrderLine(terms, "order-proof-title", 20, TerraceDesign.Focus);
        _orderProofTitle.AddThemeFontOverride("font", _displayFont);
        _choreoDetails.AddThemeColorOverride("font_color", TerraceDesign.Text);
        terms.AddChild(_choreoDetails);
        _orderCuts = HomeOrderLine(terms, "order-proof-cuts", 18, TerraceDesign.Text);
        _orderNotice = HomeOrderLine(terms, "order-proof-reason", 18, TerraceDesign.Focus);
        foreach (var picker in new[] { _matchdayPicker, _choreoLayoutSelector, _choreoPartnerSelector })
        {
            picker.GetPopup().AllowSearch = true;
            if (picker == _matchdayPicker) continue;
            picker.FitToLongestItem = false;
            picker.ClipText = true;
            picker.CustomMinimumSize = new Vector2(picker == _choreoLayoutSelector ? 315 : 255, 0);
        }
    }

    private string CutLabel(IReadOnlyDictionary<DesignMaterial,int> cells) =>
        string.Join("  ·  ", cells.OrderBy(m => m.Key).Select(m => $"{WorkshopDesignMaterial(m.Key)} × {m.Value}"));

    private string LotState(PrintMaterialLot lot)
    {
        if (lot.Ready) return lot.Custody switch
        {
            PrintCustody.Reserved => BiographyText("Reserved", "В резерве"),
            PrintCustody.Retained => BiographyText("Retained", "На хранении"),
            _ => BiographyText("Used", "Израсходовано")
        };
        var due = MatchDate(lot.ReadyOn);
        return lot.Custody == PrintCustody.Retained
            ? BiographyText($"Printing · Retained from {due}", $"Печать · На хранении с {due}")
            : BiographyText($"Reserved · printing until {due}", $"В резерве · печать до {due}");
    }

    private void BindOrderBench(Organization group, Fixture game, ChoreographyPreview quote, Choreography paid)
    {
        _orderBench.Visible = true;
        _choreoGrid.Visible = quote != null || paid != null;
        _choreoPreview.Visible = !string.IsNullOrWhiteSpace(_choreoPreview.Text);
        _orderProofTitle.Text = paid?.Cancellation != null ? BiographyText("WITHDRAWN", "ПОКАЗ ОТМЕНЁН")
            : paid != null ? BiographyText("PAID ORDER", "ОПЛАЧЕННЫЙ ЗАКАЗ")
            : BiographyText("BEFORE PAYMENT", "ДО ОПЛАТЫ");
        _orderCuts.Text = string.Empty;
        _orderNotice.Text = quote == null ? "" : _choreoCommit.AccessibilityDescription;
        _orderNotice.Visible = _orderNotice.Text.Length > 0;
        if (paid != null)
        {
            if (_simulator.PrintMaterialsFor(group.Id, game.Id) is { } lot)
                _orderCuts.Text = LotState(lot) + "   /   " + CutLabel(lot.Cells);
        }
        else if (quote?.Layout.Design is { } drawing)
        {
            var revision = _simulator.GetStandDesign(drawing.DesignId).Revisions.Single(r => r.Number == drawing.Revision);
            var estimate = _simulator.EstimateStandDesign(group.Id, drawing.SectorId, revision.Layers);
            _orderCuts.Text = BiographyText("Included in the quote", "Входит в смету") + "   /   " + CutLabel(estimate.MaterialCells);
            _orderProofTitle.Text += "   /   " + WorkshopSector(StandDesignCatalog.FindSector(drawing.SectorId)).ToUpper(UiCulture) +
                "   /   " + PreparationTime(drawing.PreparationDays).ToUpper(UiCulture);
        }
        _orderCuts.Visible = _orderCuts.Text.Length > 0;
        foreach (var picker in new[] { _choreoLayoutSelector, _choreoPartnerSelector })
        {
            picker.TooltipText = picker.Text;
            for (var i = 0; i < picker.ItemCount; i++) picker.SetItemTooltip(i, picker.GetItemText(i));
        }
    }
}
