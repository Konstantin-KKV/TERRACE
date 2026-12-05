using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Label _assemblyDeciders, _assemblyPolicyTitle, _assemblyRecordDate;
    private Label _assemblyQuestionStatus;
    private HFlowContainer _assemblyPortraits;
    private VBoxContainer _assemblyRoll, _decisionReceipt;
    private FoldableContainer _assemblyParticipants, _assemblyAdministration;
    private Control _assemblySignedFile;

    private VBoxContainer BuildAssemblyAdministration(VBoxContainer room)
    {
        _assemblyAdministration = new FoldableContainer
        {
            Name = "assembly-administration", Folded = true, Title = BiographyText(
                "Constitution, leadership and membership", "Устав, руководство и состав")
        };
        StyleRegisterCover(_assemblyAdministration);
        room.AddChild(_assemblyAdministration);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _assemblyAdministration.AddChild(body);
        return body;
    }

    private void OpenAssemblyAdministration() => _assemblyAdministration.Folded = false;

    private void BuildAssemblyFront(VBoxContainer room)
    {
        var spread = new HBoxContainer { Name = "assembly-front", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 10);
        room.AddChild(spread);
        var table = DocumentSurface(spread, "panel_dark", new Color("1e201f"), 1.85f, 9, 8);
        EditorialLabel(table, Ui("assembly-title").ToUpper(UiCulture), 34, Sheet);
        var photo = TerraceKitArt.Crop("ref05", new Rect2(209, 154, 1034, 277));
        var art = (Texture2D)photo ?? GD.Load<Texture2D>("res://art/room-informal.jpg");
        var plate = TerraceKitArt.Plate(art, "council-meeting-photo", 384);
        plate.MouseFilter = MouseFilterEnum.Ignore;
        plate.AccessibilityName = BiographyText("Assembly room illustration", "Иллюстрация зала собрания");
        table.AddChild(plate);
        _assemblyPortraits = new HFlowContainer { Name = "assembly-front-people", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _assemblyPortraits.AddThemeConstantOverride("h_separation", 15);
        _assemblyPortraits.AddThemeConstantOverride("v_separation", 6);
        table.AddChild(_assemblyPortraits);

        var docket = DocumentSurface(spread, "document", new Color("e6decb"), 1f, 18, 14);
        docket.Name = "council-agenda";
        BoldLabel(docket, BiographyText("ON THE TABLE", "НА ОБСУЖДЕНИИ"), 17, Burgundy);
        _assemblyPolicyTitle = EditorialLabel(docket, string.Empty, 27, Ink);
        _assemblyPolicyTitle.Name = "council-question";
        _assemblyRecordDate = OverviewLabel(docket, string.Empty, 17, MutedInk);
        Rule(docket, Ink, 1);
        BoldLabel(docket, BiographyText("Who decides", "Кто решает"), 17, MutedInk);
        _assemblyDeciders = OverviewLabel(docket, string.Empty, 19, Ink);
        _assemblyDeciders.Name = "council-decision-rule";
        _assemblyQuestionStatus = OverviewLabel(docket, string.Empty, 16, MutedInk);
        _assemblyQuestionStatus.Name = "council-declared-count";
        _policyButtons = new VBoxContainer { Name = "council-next-actions", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        docket.AddChild(_policyButtons);
        _consultReason = OverviewLabel(docket, string.Empty, 16, MutedInk);

        _decisionReceipt = new VBoxContainer { Name = "council-last-decision" };
        docket.AddChild(_decisionReceipt);

        _assemblyParticipants = new FoldableContainer { Name = "assembly-participants", Title = string.Empty, Folded = true };
        StyleRegisterCover(_assemblyParticipants);
        room.AddChild(_assemblyParticipants);
        var records = DocumentSurface(_assemblyParticipants, "archive_folder", Sheet, 1, 16, 11);
        _assemblyRoll = new VBoxContainer { Name = "council-table", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        records.AddChild(_assemblyRoll);
        _assemblyQuestion = DocumentSurface(room, "document", Sheet, 1, 16, 11);
        _assemblySignedFile = _assemblyQuestion.GetParent<Control>();
    }

    private void ShowLastCouncilDecision(Organization organization, bool show)
    {
        ClearChildren(_decisionReceipt);
        _decisionReceipt.Visible = false;
        if (!show) return;
        var settled = _world.PolicyDisputes.Where(q => q.OrganizationId == organization.Id
            && q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId.HasValue)
            .OrderByDescending(q => q.SettledOn).FirstOrDefault();
        if (settled?.SettledPosition is not { } position || settled.SettledOn is not { } day
            || settled.SettledHistoryId is not { } record || _simulator.HistoryTextFor(record, organization.Id) is null) return;
        _decisionReceipt.Visible = true;
        Rule(_decisionReceipt, Burgundy, 2);
        BoldLabel(_decisionReceipt, BiographyText("LAST SIGNED DECISION", "ПОСЛЕДНЕЕ РЕШЕНИЕ") + " · " + OverviewDate(day), 16, Burgundy);
        EditorialLabel(_decisionReceipt, PolicyPositionTitle(settled.PolicyId, position, settled.Label(position)), 23, Ink);
        var career = _world.Career;
        if (career?.Duties?.Any(d => d.Kind == CareerDutyKind.TableQuestion && d.Group == organization.Id && d.Subject == settled.Id.Value) == true)
        {
            var author = career.CharacterId;
            var proposer = BiographyText("Motion by ", "Вопрос внёс участник · ") + CharacterName(author);
            if (organization.Members.ContainsKey(author))
                RoomLink(_decisionReceipt, proposer, () => OpenMemberProfile(author)).Name = "council-proposer-profile";
            else OverviewLabel(_decisionReceipt, proposer, 17, Ink);
            var issue = _world.FanzineIssues.Where(i => i.OrganizationId == organization.Id && i.EditorId == author && i.PublishedOn > day)
                .OrderBy(i => i.PublishedOn).FirstOrDefault();
            if (issue is not null)
            {
                OverviewLabel(_decisionReceipt, BiographyText("Separate print order", "Отдельный заказ в печать") + " · " + OverviewDate(issue.PublishedOn), 16, MutedInk);
                RoomLink(_decisionReceipt, issue.Title, () => OpenPrintedFanzine(issue.Id)).Name = "council-later-edition";
            }
        }
        RoomLink(_decisionReceipt, Ui("assembly-open-minutes"), () => OpenArchiveRecord(record)).Name = "council-signed-record";
    }

    private Button _memberSignedMotion;
    private EventId? _shownSignedMotion;

    private void ShowMemberSignedMotion(CharacterId member, Organization organization)
    {
        if (_memberSignedMotion is not null) _memberSignedMotion.Visible = false;
        _shownSignedMotion = null;
        if (_world.Career is not { } career || career.CharacterId != member || career.Duties is null) return;
        var proposed = career.Duties.Where(d => d.Kind == CareerDutyKind.TableQuestion && d.Group == organization.Id)
            .Select(d => d.Subject).ToHashSet();
        if (proposed.Count == 0) return;
        var question = _world.PolicyDisputes.Where(q => q.OrganizationId == organization.Id && proposed.Contains(q.Id.Value)
            && q.Status == PolicyDisputeStatus.Settled && q.SettledHistoryId.HasValue)
            .OrderByDescending(q => q.SettledOn).FirstOrDefault();
        if (question?.SettledHistoryId is not { } record || _simulator.HistoryTextFor(record, organization.Id) is null) return;
        _shownSignedMotion = record;
        if (_memberSignedMotion is null)
        {
            _memberSignedMotion = RoomLink(_memberProfile.GetParent<Container>(), "", () =>
            {
                if (_shownSignedMotion is { } id) OpenArchiveRecord(id);
            });
            _memberSignedMotion.Name = "assembly-member-signed-motion";
            _memberSignedMotion.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _memberSignedMotion.Alignment = HorizontalAlignment.Left;
            _memberSignedMotion.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        _memberSignedMotion.Text = BiographyText("Filed motion", "Внесённый вопрос") + " · " + PolicyTitle(question.PolicyId, question.Title);
        _memberSignedMotion.Visible = true;
    }

    private Button DocketAction(string label, string id, Action action)
    {
        var button = AddButton(_policyButtons, label, action);
        button.Name = id;
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.Alignment = HorizontalAlignment.Left;
        if (_policyButtons.GetChildCount() == 1) PrimaryStyle(button);
        return button;
    }

    private void RenderAssemblyDocket(Organization organization, GovernanceView view, PolicyDispute policy,
        PolicyDisputeView dispute, IReadOnlyDictionary<CharacterId, DeclaredStance> stances)
    {
        _assemblyPolicyTitle.Text = dispute is null ? Ui("assembly-no-dispute") : PolicyTitle(policy.PolicyId, dispute.Title);
        _assemblyRecordDate.Visible = dispute is not null;
        if (dispute is not null) _assemblyRecordDate.Text = BiographyText($"Raised {MatchDate(dispute.RaisedOn)}", $"Внесено {MatchDate(dispute.RaisedOn)}");
        ShowLastCouncilDecision(organization, dispute is null);
        _assemblyDeciders.Text = DecidersText(organization, view.Deciders);
        _assemblyQuestionStatus.Visible = dispute is not null;
        _assemblyQuestionStatus.Text = dispute is null ? string.Empty : BiographyText(
            $"{stances.Count} of {view.Authority.Count} voting members have declared a position.",
            $"Позицию заявили {stances.Count} из {view.Authority.Count} голосующих.");
        _assemblyParticipants.Title = BiographyText($"Participants and declared positions  ·  voting members: {view.Authority.Count}",
            $"Участники и заявленные позиции  ·  с правом голоса: {view.Authority.Count}");
        ClearChildren(_assemblyPortraits);
        var voters = view.Authority.ToDictionary(item => item.CharacterId);
        var people = view.Authority.Select(item => item.CharacterId)
            .Concat(organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value) && !voters.ContainsKey(entry.Key))
                .OrderBy(entry => CharacterName(entry.Key), StringComparer.CurrentCulture).Select(entry => entry.Key));
        foreach (var id in people.Take(4))
        {
            var person = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
            person.AddThemeConstantOverride("separation", 7);
            _assemblyPortraits.AddChild(person);
            AddCareerPortrait(person, _world.Characters[id], 80);
            var label = new VBoxContainer { CustomMinimumSize = new Vector2(Mathf.Clamp(_editorialFont.GetStringSize(CharacterName(id), fontSize: 21).X + 28, 155, 215), 0) };
            person.AddChild(label);
            var name = AddButton(label, CharacterName(id), () => OpenMemberProfile(id));
            name.Name = $"council-member-{id.Value}";
            name.Flat = true;
            name.AddThemeFontOverride("font", _editorialFont);
            name.AddThemeFontSizeOverride("font_size", 21);
            name.AddThemeColorOverride("font_color", Sheet);
            name.AddThemeColorOverride("font_hover_color", Colors.White);
            name.AddThemeColorOverride("font_focus_color", Colors.White);
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            name.Alignment = HorizontalAlignment.Left;
            name.AccessibilityDescription = BiographyText("Open supporter profile", "Открыть личное дело");
            var standing = voters.TryGetValue(id, out var seat)
                ? seat.HoldsOffice ? BiographyText("Leader in office", "Действующий руководитель") : MembershipStatusLabel(seat.Status)
                : MembershipStatusLabel(organization.Members[id]) + BiographyText(" · no vote", " · без права голоса");
            OverviewLabel(label, standing, 15, new Color("d3cbbb")).Name = "assembly-standing";
            if (dispute is not null && seat is not null)
            {
                var response = stances.TryGetValue(id, out var stated) ? stated.Position switch
                {
                    PolicyPosition.For => BiographyText("Declared for", "Позиция — за"),
                    PolicyPosition.Against => BiographyText("Declared against", "Позиция — против"),
                    _ => BiographyText("Declared undecided", "Позиция — пока не определена")
                } : BiographyText("No declaration", "Нет заявления");
                OverviewLabel(label, response, 16, Sheet).Name = "assembly-declared-position";
            }
        }
    }
}
