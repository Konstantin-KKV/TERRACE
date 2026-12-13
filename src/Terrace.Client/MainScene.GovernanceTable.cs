using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Label _assemblyDeciders, _assemblyPolicyTitle, _assemblyRecordDate;
    private Label _assemblyQuestionStatus, _assemblyBallot;
    private Button _assemblyRollLink;
    private HBoxContainer _assemblyPortraits;
    private Label _assemblyRollHeading, _assemblyAgendaCaption, _assemblyActionCaption;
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
        spread.AddThemeConstantOverride("separation", 9);
        room.AddChild(spread);
        var table = DocumentSurface(spread, "panel_dark", new Color("1e201f"), 1.65f, 9, 8);
        table.AddThemeConstantOverride("separation", 0);
        // Keep the entire art-only band and put the campaign's own contact prints along its lower edge.
        var art = OS.GetCmdlineUserArgs().Contains("--hq-shipped-art") ? null :
            PhaseSixArt.Environment("meeting-room") ?? TerraceKitArt.Crop("ref05", new Rect2(209, 154, 1034, 277));
        art ??= GD.Load<Texture2D>("res://art/room-informal.jpg");
        var stage = new Control { CustomMinimumSize = new Vector2(0, 272), MouseFilter = MouseFilterEnum.Ignore };
        table.AddChild(stage);
        var plate = TerraceKitArt.Plate(art, "council-meeting-photo");
        stage.AddChild(plate);
        plate.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        plate.AccessibilityName = BiographyText("Illustration of the meeting table", "Иллюстрация стола собрания");
        var sign = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(8, 8) };
        TerracePresentation.UseStyle(sign, "panel", PaperStyle(new Color("22231f"), new Color("665f4e"), 10, 2));
        stage.AddChild(sign);
        var signTitle = EditorialLabel(sign, Ui("assembly-title").ToUpper(UiCulture), 31, Sheet);
        signTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        var apron = new MarginContainer();
        apron.AddThemeConstantOverride("margin_top", -24);
        apron.AddThemeConstantOverride("margin_left", 9);
        apron.AddThemeConstantOverride("margin_right", 9);
        table.AddChild(apron);
        var rail = new ScrollContainer
        {
            Name = "assembly-roster-rail", FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        apron.AddChild(rail);
        _assemblyPortraits = new HBoxContainer { Name = "assembly-front-people", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _assemblyPortraits.AddThemeConstantOverride("separation", 12);
        rail.AddChild(_assemblyPortraits);

        var docket = DocumentSurface(spread, "document", new Color("e6decb"), 1f, 18, 12);
        docket.Name = "council-agenda";
        docket.AddThemeConstantOverride("separation", 5);
        _assemblyAgendaCaption = BoldLabel(docket, string.Empty, 17, Burgundy);
        _assemblyPolicyTitle = EditorialLabel(docket, string.Empty, 31, Ink);
        _assemblyPolicyTitle.Name = "council-question";
        _assemblyRecordDate = OverviewLabel(docket, string.Empty, 16, MutedInk);
        Rule(docket, Ink, 2);
        _assemblyRollHeading = BoldLabel(docket, string.Empty, 19, Burgundy);
        _assemblyRollHeading.Name = "council-eligibility";
        _assemblyDeciders = OverviewLabel(docket, string.Empty, 20, Ink);
        _assemblyDeciders.Name = "council-decision-rule";
        _assemblyQuestionStatus = OverviewLabel(docket, string.Empty, 18, Ink);
        _assemblyQuestionStatus.Name = "council-declared-count";
        _assemblyBallot = OverviewLabel(docket, string.Empty, 17, Burgundy);
        _assemblyBallot.Name = "council-recorded-ballot";
        _assemblyRollLink = RoomLink(docket, BiographyText("Read the roll", "Открыть список участников"), ReadAssemblyRoll);
        _assemblyRollLink.Name = "council-open-roll";
        _assemblyRollLink.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        var strip = DocumentSurface(room, "document", Sheet, 1, 16, 8);
        strip.Name = "assembly-decision-strip";
        var actionLine = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actionLine.AddThemeConstantOverride("separation", 14);
        strip.AddChild(actionLine);
        _assemblyActionCaption = BoldLabel(actionLine, string.Empty, 18, Burgundy);
        _assemblyActionCaption.CustomMinimumSize = new Vector2(128, 0);
        _assemblyActionCaption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _policyButtons = new VBoxContainer { Name = "council-next-actions", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actionLine.AddChild(_policyButtons);
        _consultReason = OverviewLabel(strip, string.Empty, 16, MutedInk);
        _decisionReceipt = new VBoxContainer { Name = "council-last-decision" };
        strip.AddChild(_decisionReceipt);

        _assemblyParticipants = new FoldableContainer { Name = "assembly-participants", Title = string.Empty, Folded = true };
        StyleRegisterCover(_assemblyParticipants);
        room.AddChild(_assemblyParticipants);
        var records = DocumentSurface(_assemblyParticipants, "archive_folder", Sheet, 1, 16, 11);
        var returnToQuestion = RoomLink(records, BiographyText("Back to the agenda", "Вернуться к повестке"), () =>
        {
            _assemblyParticipants.Folded = true;
            _assemblyRollLink.GrabFocus();
            _campaignScroll.EnsureControlVisible(_assemblyRollLink);
        });
        returnToQuestion.Name = "council-return-to-question";
        returnToQuestion.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _assemblyRoll = new VBoxContainer { Name = "council-table", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        records.AddChild(_assemblyRoll);
        _assemblyQuestion = DocumentSurface(room, "document", Sheet, 1, 16, 11);
        _assemblySignedFile = _assemblyQuestion.GetParent<Control>();
    }

    private void ReadAssemblyRoll()
    {
        _assemblyParticipants.Folded = false;
        var back = _assemblyParticipants.FindChild("council-return-to-question", true, false) as Button;
        if (back is null) return;
        back.GrabFocus();
        _campaignScroll.EnsureControlVisible(back);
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
        else button.Flat = true;
        return button;
    }

    private void RenderAssemblyDocket(Organization organization, GovernanceView view, PolicyDispute policy,
        PolicyDisputeView dispute, IReadOnlyDictionary<CharacterId, DeclaredStance> stances)
    {
        _assemblyAgendaCaption.Text = BiographyText("MEETING AGENDA", "ПОВЕСТКА СОБРАНИЯ") + " · " + OverviewDate(_world.CurrentDate);
        _assemblyActionCaption.Text = dispute is null ? BiographyText("New business", "Внести вопрос") : BiographyText("On this question", "По этому вопросу");
        _assemblyPolicyTitle.Text = dispute is null ? BiographyText("No open question", "Открытых вопросов нет") : PolicyTitle(policy.PolicyId, dispute.Title);
        _assemblyRecordDate.Visible = dispute is not null;
        if (dispute is not null) _assemblyRecordDate.Text = BiographyText($"Raised {MatchDate(dispute.RaisedOn)}", $"Внесено {MatchDate(dispute.RaisedOn)}");
        ShowLastCouncilDecision(organization, dispute is null);
        _assemblyRollHeading.Text = GovernanceLabel(organization.Governance);
        if (view.SettlementVotesRequired is { } required)
            _assemblyRollHeading.Text += BiographyText($" · {required} of {view.BallotSeats.Count} votes", $" · голосов для решения: {required} из {view.BallotSeats.Count}");
        _assemblyDeciders.Text = organization.Governance switch
        {
            GovernanceKind.Democratic => BiographyText("Voting members decide by a majority.", "Решает большинство участников с правом голоса."),
            GovernanceKind.CollectiveCouncil => BiographyText("A settlement needs two thirds of the council seats.", "Для соглашения нужны две трети голосов совета."),
            _ => DecidersText(organization, view.Deciders)
        };
        _assemblyDeciders.TooltipText = DecidersText(organization, view.Deciders);
        _assemblyDeciders.MouseFilter = MouseFilterEnum.Pass;
        _assemblyQuestionStatus.Visible = dispute is not null;
        _assemblyQuestionStatus.Text = dispute is null ? string.Empty : BiographyText(
            $"Declarations on file: {stances.Count} of {view.Authority.Count} full members.",
            $"Позицию заявили {stances.Count} из {view.Authority.Count} полноправных участников.");
        var filed = policy is null ? null : _world.Career?.Duties?.LastOrDefault(duty => duty.Kind == CareerDutyKind.CouncilBallot
            && duty.Group == organization.Id && duty.Subject == policy.Id.Value && duty.Ballot is not null);
        _assemblyBallot.Visible = filed is not null && _simulator.HistoryTextFor(filed.Record, organization.Id) is not null;
        if (_assemblyBallot.Visible && filed?.Ballot is { } ballot)
            _assemblyBallot.Text = BiographyText(
                $"Ballot filed {MatchDate(filed.Day)} · For {ballot.For} · Against {ballot.Against} · Abstained {ballot.Abstentions}",
                $"Голосование {MatchDate(filed.Day)} · За {ballot.For} · Против {ballot.Against} · Воздержались {ballot.Abstentions}");
        _assemblyParticipants.Title = BiographyText($"Participants and declared positions  ·  ballot seats: {view.BallotSeats.Count}",
            $"Участники и заявленные позиции  ·  с правом голоса: {view.BallotSeats.Count}");
        ClearChildren(_assemblyPortraits);
        var voters = view.Authority.ToDictionary(item => item.CharacterId);
        var people = view.Authority.Select(item => item.CharacterId)
            .Concat(organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value) && !voters.ContainsKey(entry.Key))
                .OrderBy(entry => CharacterName(entry.Key), StringComparer.CurrentCulture).Select(entry => entry.Key));
        foreach (var id in people)
        {
            var person = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
            person.AccessibilityName = CharacterName(id);
            person.SetMeta("seat_member", id.Value.ToString());
            person.SetMeta("may_vote", view.BallotSeats.Contains(id));
            person.AddThemeConstantOverride("separation", 7);
            _assemblyPortraits.AddChild(person);
            var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
            TerracePresentation.UseStyle(frame, "panel", (StyleBox)TerraceKitArt.Skin("photo_frame", 6) ?? PaperStyle(Sheet, RuleInk, 5, 5));
            person.AddChild(frame);
            AddCareerPortrait(frame, _world.Characters[id], 104);
            var longName = CharacterName(id).Length > 30;
            var label = new VBoxContainer { CustomMinimumSize = new Vector2(longName ? 300 : 165, 0), SizeFlagsVertical = SizeFlags.ShrinkEnd };
            person.AddChild(label);
            var name = AddButton(label, CharacterName(id), () => OpenMemberProfile(id));
            name.Name = $"council-member-{id.Value}";
            name.Flat = true;
            name.TooltipText = CharacterName(id);
            name.AccessibilityName = CharacterName(id);
            name.AddThemeFontOverride("font", _editorialFont);
            name.AddThemeFontSizeOverride("font_size", longName ? 21 : 23);
            name.AddThemeColorOverride("font_color", Sheet);
            name.AddThemeColorOverride("font_hover_color", Colors.White);
            name.AddThemeColorOverride("font_focus_color", Colors.White);
            name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            name.Alignment = HorizontalAlignment.Left;
            name.AccessibilityDescription = BiographyText("Open supporter profile", "Открыть личное дело");
            voters.TryGetValue(id, out var seat);
            var standing = seat?.HoldsOffice == true ? BiographyText("Group leader", "Руководитель") : MembershipStatusLabel(organization.Members[id]);
            standing += view.BallotSeats.Contains(id) ? BiographyText(" · voting seat", " · с голосом") :
                organization.Governance == GovernanceKind.SingleLeader && organization.LeaderId == id
                    ? BiographyText(" · decides by office", " · решает по должности") : BiographyText(" · no ballot seat", " · без права голоса");
            OverviewLabel(label, standing, 16, new Color("d3cbbb")).Name = "assembly-standing";
            if (dispute is not null && seat is not null)
            {
                var response = stances.TryGetValue(id, out var stated) ? stated.Position switch
                {
                    PolicyPosition.For => BiographyText("Declared for", "Позиция — за"),
                    PolicyPosition.Against => BiographyText("Declared against", "Позиция — против"),
                    _ => BiographyText("Declared undecided", "Позиция — пока не определена")
                } : BiographyText("No declaration", "Нет заявления");
                var note = OverviewLabel(label, response, 17, new Color("eccfa9"));
                note.Name = "assembly-declared-position";
                if (stated is not null)
                {
                    note.MouseFilter = MouseFilterEnum.Pass;
                    note.TooltipText = BiographyText("Declared on ", "Заявление от ") + MatchDate(stated.DeclaredOn);
                }
            }
        }
    }
}
