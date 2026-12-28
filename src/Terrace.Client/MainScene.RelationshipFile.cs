using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One observer projection supplies the cover, its newest source and both action quotes.
    // The full statement and checks stay closed until the user chooses the connection.
    private void RenderNetworkFile(RelationshipNetworkView.Node contact, bool opened)
    {
        ClearChildren(_networkInspector);
        ClearChildren(_networkIndex);
        _networkIndex.Visible = !opened;
        _networkInspector.Visible = opened;
        var card = opened ? _networkInspector : _networkIndex;
        if (contact is null)
        {
            PressPrint(card, "network-register-photo", 156);
            EditorialLabel(card, BiographyText("FIELD NOTES", "ЖУРНАЛ СВЕДЕНИЙ"), 27, Sheet);
            BoldLabel(card, _networkNodes.Count == 0
                ? BiographyText("No contacts on file yet.", "Пока нет записей о контактах.")
                : RelationshipUi("network.empty"), 20, new Color("efc58d"));
            OverviewLabel(card, _networkNodes.Count == 0
                ? BiographyText("A shared stand, public encounter or personal report can put a contact on the map.",
                    "На карте появятся соседи по трибуне, участники встреч и группы, о которых есть сведения.")
                : BiographyText("Check the spelling or clear the tier and source filters.",
                    "Проверьте название или сбросьте фильтры по тиру и источнику."), 19, Sheet);
            if (_networkNodes.Count == 0 && _icebergSubjectId != null)
                RoomLink(card, BiographyText("Browse group dossiers", "Открыть досье групп"), () =>
                    ReadPaper(_relationshipDesk, "dossier")).Name = "iceberg-browse-dossiers";
            if (_networkNodes.Count > 0)
                RoomLink(card, BiographyText("Clear filters", "Сбросить фильтры"), () =>
                {
                    _networkTier.Select(0);
                    _networkDepth.Select(0);
                    _networkSearch.Text = "";
                    ApplyNetworkFilters();
                    _networkSearch.GrabFocus();
                }).Name = "iceberg-clear-filters";
            return;
        }
        var id = new OrganizationId(Guid.Parse(contact.Id));
        var view = _simulator.ViewIceberg(GetSelectedOrganization().Id, id);
        var photo = Panel(card, PaperStyle(Ink, Ink, 12, 9), 1f);
        var mount = photo.GetParent<Control>();
        mount.CustomMinimumSize = new Vector2(0, 94);
        PrintPhoto(mount, (Texture2D)TerraceKitArt.Crop("ref13", new Rect2(496,180,839,341))
            ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"), .35f, .5f);
        photo.Alignment = BoxContainer.AlignmentMode.Center;
        var top = Columns(photo, 9);
        top.Name = "iceberg-dossier-heading";
        ClubPrint(top, _world.Clubs[_world.Organizations[id].ClubId], 53);
        var file = ColumnBody(top);
        file.AddThemeConstantOverride("separation", 2);
        var title = EditorialLabel(file, contact.Title, 29, Sheet);
        title.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        BoldLabel(file, BiographyText("Tier", "Тир") + "   " + contact.TierLabel, 20, new Color("ffda91"));
        var slip = DocumentSurface(card, "archive_folder", Sheet, 1, 13, 9);
        slip.Name = "iceberg-evidence-strip";
        slip.AddThemeConstantOverride("separation", 4);
        var confidence = view.Tier.Visible == RelationshipTier.Unknown
            ? Ui("iceberg-insufficient", view.Tier.Inputs.Evidence, _simulator.TierPolicy.MinimumEvidence)
            : Ui("iceberg-confidence", Ui(view.Tier.Confidence switch
            {
                TierConfidence.Low => "iceberg-confidence-low",
                TierConfidence.Moderate => "iceberg-confidence-moderate",
                _ => "iceberg-confidence-high"
            }), view.Tier.Inputs.Evidence);
        BoldLabel(slip, confidence, 17, Burgundy).Name = "iceberg-confidence";
        Rule(slip, RuleInk, 1);
        var layer = _mapLayer ?? contact.Layer;
        var claim = view.Claims.Where(c => (c.Status == ClaimStatus.Confirmed) ==
            (layer == RelationshipNetworkView.Depth.Confirmed)).OrderByDescending(c => c.LearnedOn).FirstOrDefault();
        var record = layer switch
        {
            RelationshipNetworkView.Depth.Public => view.AboveSurface.OrderByDescending(item => item.Date).FirstOrDefault(),
            RelationshipNetworkView.Depth.Confirmed => view.BelowSurface.OrderByDescending(item => item.Date).FirstOrDefault(),
            _ => null
        };
        var detail = string.Empty;
        if (record != null && (layer == RelationshipNetworkView.Depth.Public ||
            claim == null || record.Date >= claim.LearnedOn))
        {
            var date = record.Date.HasValue ? LongDate(record.Date.Value) : BiographyText("undated", "без даты");
            BoldLabel(slip, IcebergEvidenceBasis(record) + " · " + date, 17, Ink).Name = "relationship-evidence-source";
            detail = IcebergEvidenceWording(record);
            claim = null;
        }
        else if (claim != null)
        {
            var report = claim.EvidenceDetails.OrderByDescending(item => item.Date).FirstOrDefault();
            var origin = report == null ? RelationshipUi("network.unverified") : RelationshipUi($"claims.method-{report.Method}");
            BoldLabel(slip, origin + " · " + LongDate(report?.Date ?? claim.LearnedOn), 17, Ink).Name = "relationship-claim-source";
            detail = IcebergClaimLabel(claim.Status) + " · " + IcebergClaimStatement(claim.LeadId, claim.Statement);
        }
        if (detail.Length > 0)
        {
            var quote = EditorialLabel(slip, detail, 18, Ink);
            quote.Name = "iceberg-latest-note";
            quote.MaxLinesVisible = 4;
            quote.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            quote.TooltipText = detail;
            quote.MouseFilter = MouseFilterEnum.Pass;
        }
        if (opened && view.AboveSurface.FirstOrDefault(e => e.WordingKey == "leader") is { } leader)
            OverviewLabel(slip, IcebergEvidenceWording(leader), 17, MutedInk);
        var navigation = Columns(slip, 8);
        var open = RoomLink(navigation, opened ? BiographyText("Dossier", "Досье") : BiographyText("Read file", "Читать дело"), () =>
        {
            if (opened) ReadContactPaper(contact.Id, "dossier");
            else ChooseRelationshipNetworkNode(contact.Id);
        });
        open.Name = opened ? "iceberg-dossier-open" : "iceberg-file-" + contact.Id;
        open.TooltipText = contact.Title;
        var history = RoomLink(navigation, BiographyText("Sources", "Источники"),
            () => ReadContactPaper(contact.Id, "chronicle", claim?.Id, record));
        history.Name = "iceberg-source-open";
        if (opened)
        {
            _returnToIceberg = RoomLink(navigation, BiographyText("← Map", "← Карта"), ReturnToIceberg, false);
            _returnToIceberg.Name = "relationship-network-back";
            _returnToIceberg.ActionMode = BaseButton.ActionModeEnum.Press;
            _returnToIceberg.TooltipText = BiographyText("Return to the full map (Esc)", "Вернуться к полной карте (Esc)");
        }
        var balance = GetSelectedOrganization().Cash;
        BoldLabel(card, BiographyText("TERMS   /   Till ", "УСЛОВИЯ   /   Касса ") + Money(balance), 18, new Color("efc58d"));
        var options = Columns(card, 9);
        void Terms(bool inquiry, string label, decimal cost, string consequence, string unavailable)
        {
            var column = ColumnBody(options);
            column.AddThemeConstantOverride("separation", 3);
            var button = RoomLink(column, label + " · " + Money(cost), () =>
                ReadContactPaper(contact.Id, "dossier", action: inquiry ? _inquiryButton : _meetingButton));
            button.ThemeTypeVariation = TerraceDesign.DeskLink;
            button.Name = inquiry ? "iceberg-review-inquiry" : "iceberg-review-meeting";
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.Disabled = unavailable != null;
            var reason = ContactReason(unavailable, inquiry);
            var caption = reason ?? consequence + "  " + BiographyText("Left ", "Остаток ") + Money(balance - cost);
            button.AccessibilityDescription = button.TooltipText = caption;
            OverviewLabel(column, caption, 17, reason != null ? new Color("eab697") : Sheet);
        }
        var noLead = view.InquiryUnavailableReason == $"Your contacts have nothing new to say about {view.SubjectName}.";
        Terms(true, BiographyText("Inquiries", "Справки"), RelationshipIcebergPolicy.InquiryCost,
            BiographyText("Private lead to verify.", "Сведения на проверку."), noLead ? RelationshipUi("action.no-new-lead") : view.InquiryUnavailableReason);
        Terms(false, BiographyText("Meeting", "Встреча"), RelationshipIcebergPolicy.MeetingCost,
            BiographyText("Public record and trust.", "Публичная запись и доверие."), view.MeetingUnavailableReason);
    }

    private void ReadContactPaper(string id, string page, KnowledgeClaimId? claim = null, IcebergEntry record = null, Button action = null)
    {
        if (!_filteredContacts.Any(entry => entry.Id == id)) return;
        ChooseRelationshipNetworkNode(id);
        if (_networkList.Visible) _networkList.GrabFocus();
        else _networkChart.GrabFocus();
        if (claim != null)
        {
            _selectedClaimId = claim;
            _claimConfidence.Select(0);
            _claimSearch.Text = "";
            RefreshDossierClaims();
        }
        ReadPaper(_relationshipDesk, page);
        if (_reading != _relationshipDesk || _readingKey != page) return;
        // A direct jump to a dated source should expose its text immediately.
        EndSheetTurn();
        // A meeting or inquiry may change the projection while the chart is hidden.
        var chart = _networkChart;
        _putBack.Push(() => Callable.From(() =>
        {
            if (IsInstanceValid(chart) && chart == _networkChart && chart.IsInsideTree()) RefreshRelationshipNetwork();
        }).CallDeferred());
        Control focus = action;
        if (page == "chronicle")
        {
            if (_timelineFilter.Text.Length > 0)
            {
                _timelineFilter.Text = "";
                FillTimeline(_relationshipDossier);
            }
            focus = claim != null ? _icebergClaimList : _relationshipTimeline;
            if (claim == null && record?.Date is { } date)
            {
                var wording = IcebergEvidenceWording(record) + " · " + IcebergEvidenceBasis(record);
                var target = LongDate(date) + "   /   " + wording;
                var row = Enumerable.Range(0, _relationshipTimeline.ItemCount).FirstOrDefault(index =>
                    record.Record is { } requested ? _timelineRecords.TryGetValue(index,out var idAtRow) && idAtRow==requested
                        : _relationshipTimeline.GetItemMetadata(index).AsString() == target, -1);
                // Include a dated source whose translated wording differs from the index.
                if (row < 0)
                {
                    row = _relationshipTimeline.AddItem($"{FormatDate(date)}    /    {wording}");
                    _relationshipTimeline.SetItemMetadata(row, target);
                    _relationshipTimeline.SetItemTooltip(row, wording);
                    if (record.Record is { } proof) _timelineRecords[row]=proof;
                }
                _relationshipTimeline.Select(row);
                SelectTimeline(row);
            }
            else if (claim == null)
            {
                focus = _mapLayer == RelationshipNetworkView.Depth.Public ? _icebergAbove : _icebergBelow;
                focus.FocusMode = FocusModeEnum.Click;
            }
        }
        if (focus != null) FocusContactPaper(page, focus);
    }

    private async void FocusContactPaper(string page, Control focus)
    {
        // A reparented FoldableContainer exposes its children after the next layout.
        var tree = GetTree();
        for (int pass = 0; pass < 3; pass++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(focus) || !IsInsideTree() || _reading != _relationshipDesk || _readingKey != page) return;
            if (!focus.IsVisibleInTree()) continue;
            if (!focus.HasFocus() && !_relationshipDesk.Pages[page].Button.HasFocus()) return;
            if (!focus.HasFocus()) focus.GrabFocus();
            if (focus is ItemList list) list.EnsureCurrentIsVisible();
            _campaignScroll.EnsureControlVisible(focus);
            var wording = focus == _relationshipTimeline ? _timelineDetail : focus == _icebergClaimList ? _icebergClaimDetails : null;
            if (wording != null && wording.IsVisibleInTree() &&
                wording.GetGlobalRect().End.Y - focus.GlobalPosition.Y < _campaignScroll.Size.Y)
                _campaignScroll.EnsureControlVisible(wording);
        }
    }
}
