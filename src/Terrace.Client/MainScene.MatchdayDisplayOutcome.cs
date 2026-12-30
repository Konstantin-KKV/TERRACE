using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string DisplaySignature(DisplayByline credit) =>
        BiographyText("Design · ","Эскиз · ")+CharacterName(credit.Artist)+
        (credit.Stripe is {} by ? BiographyText("   /   Stripe · ","   /   Полоса · ")+CharacterName(by) : "");

    private ReceiptPaper FiledDesignedDisplay(OrganizationId observer, VisibleHistoryEntry record)
    {
        var order = _world.Choreographies.FirstOrDefault(d => d.Involves(observer) && d.Design is not null
            && (d.ConfirmationHistoryId == record.Id || d.Outcome?.HistoryId == record.Id));
        var byline=record.Type=="ChoreographyOutcome" ? _simulator.PublishedArtwork(observer,record.Id) : null;
        if (order?.Design is not { } terms)
            return byline==null ? null : new ReceiptPaper("art-credit",
                BiographyText("Stand artwork","Оформление трибуны"),byline.Title+"   /   r1\n"+DisplaySignature(byline));
        var design = _simulator.GetStandDesign(terms.DesignId);
        var revision = design.Revisions.Single(r => r.Number == terms.Revision);
        var sector = StandDesignCatalog.FindSector(terms.SectorId);
        var sectorName = sector is null ? revision.SectorLabel : WorkshopSector(sector);
        var edition = BiographyText($"Revision {terms.Revision}", $"Версия {terms.Revision}");
        var heading = $"{design.Name} · {edition} · {sectorName}";
        if (order.Edition is { } editionOrder)
            heading += "\n" + EditionName(editionOrder.Programme) + "  +" + Money(editionOrder.Cost) + "   /   " + ProgrammeStatus(order);
        if (order.ConfirmationHistoryId == record.Id)
        {
            var paid = order.Partner is { } partner && partner.OrganizationId == observer ? partner.Cost : order.Cost;
            var termsLine = BiographyText($"Paid {Money(paid)} · Required holders: {order.MinimumParticipants}",
                $"Оплачено {Money(paid)} · нужно держателей: {order.MinimumParticipants}");
            return new ReceiptPaper("order", BiographyText("Paid workshop order", "Оплаченный заказ мастерской"), heading + "\n" + termsLine);
        }
        if(byline!=null) heading+="\n"+DisplaySignature(byline);
        var actual = order.Outcome!;
        var attendance = BiographyText($"{actual.Participants} took part · {order.MinimumParticipants} needed",
            $"Участвовали: {actual.Participants} · по плану: {order.MinimumParticipants}");
        var quality = actual.Quality is { } grade
            ? "\n" + DisplayGrade(terms.EstimatedQuality, actual.Participants, order.MinimumParticipants, grade, true) : string.Empty;
        return new ReceiptPaper("match-report", BiographyText("Stand display report", "Ведомость оформления трибуны"),
            heading + "\n" + ResultLabel(actual.Result) + " · " + attendance + quality);
    }

    private void BuildPlayedDisplay(Container parent, OrganizationId observer, Fixture fixture, Choreography display,
        ChoreographyDesignTerms terms, ChoreographyOutcome outcome)
    {
        var design = _simulator.GetStandDesign(terms.DesignId);
        var revision = design.Revisions.Single(r => r.Number == terms.Revision);
        var sector = StandDesignCatalog.FindSector(terms.SectorId);
        var sectorName = sector is null ? revision.SectorLabel : WorkshopSector(sector);
        var spread = new HBoxContainer { Name = "home-display-result", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 6);
        parent.AddChild(spread);
        spread.SetMeta("display_id", display.Id.Value.ToString("N"));
        spread.SetMeta("fixture_id", fixture.Id.Value.ToString("N"));
        spread.SetMeta("design_id", design.Id.Value.ToString("N"));
        spread.SetMeta("revision", terms.Revision);
        spread.SetMeta("sector_id", terms.SectorId);
        var proof = DocumentSurface(spread, "panel_dark", new Color("292b28"), 1.18f, 18, 12);
        var result = DocumentSurface(spread, "receipt", Sheet, 1, 18, 12);
        var imprint = new HBoxContainer { Name = "home-display-imprint", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        proof.AddChild(imprint);
        ClubPrint(imprint, _world.Clubs[_world.Organizations[observer].ClubId], 49);
        var approval = BoldLabel(imprint, BiographyText("APPROVED ARTWORK", "УТВЕРЖДЁННЫЙ ЭСКИЗ") + "  ·  " +
            MatchDate(display.ConfirmedOn), 18, Sheet);
        approval.Name = "display-approval-stamp";
        approval.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        approval.VerticalAlignment = VerticalAlignment.Center;
        EditorialLabel(proof, design.Name, 33, Sheet).Name = "home-display-design";
        var edition = BiographyText($"Revision {terms.Revision}  ·  {sectorName}", $"Версия {terms.Revision}  ·  {sectorName}");
        OverviewLabel(proof, edition, 18, Sheet).Name = "home-display-revision";
        if(_simulator.PublishedArtwork(observer,outcome.HistoryId) is {} byline)
            OverviewLabel(proof,DisplaySignature(byline),17,Sheet).Name="display-signature";
        var print = new StandSectionProof { Name = "home-display-approved-proof", Palette = CultureCellColour, PrintFont = _displayFont,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        proof.AddChild(print);
        var cells = StandDesignGeometry.Compose(revision.Rows, revision.Columns, revision.Layers);
        print.ShowPattern(display.Pattern, (r, c) => cells[r,c] < 0 ? null
            : StandLetter.At(revision.Layers[cells[r,c]], r, c),
            (r, c) => cells[r,c] < 0 ? null : revision.Layers[cells[r,c]].Material,
            (r, c) => cells[r,c] < 0 ? null : revision.Layers[cells[r,c]].Kind);
        OverviewLabel(proof, BiographyText($"Required holders: {display.MinimumParticipants} · estimated quality {terms.EstimatedQuality}/100",
            $"По плану нужно держателей: {display.MinimumParticipants} · оценка качества {terms.EstimatedQuality}/100"), 16, Sheet)
            .Name = "home-display-plan";

        var register = BoldLabel(result, BiographyText("MATCHDAY REGISTER", "ВЕДОМОСТЬ МАТЧА") + "  ·  " + MatchDate(outcome.ResolvedOn), 18, Burgundy);
        register.AddThemeFontOverride("font", _figureFont);
        Rule(result, Burgundy, 2);
        var status = ResultLabel(outcome.Result);
        var registered = observer == display.OrganizationId ? outcome.OrganizerParticipants : outcome.PartnerParticipants;
        if (registered.Count > 0)
        {
            var crew = new HBoxContainer { Name = "display-contact-strip" };
            crew.AddThemeConstantOverride("separation", 4);
            result.AddChild(crew);
            foreach (var member in registered.Take(6))
            {
                if (!_world.Characters.TryGetValue(member, out var participant)) continue;
                var face = new TextureRect { CustomMinimumSize = new Vector2(55, 62),
                    Texture = SupporterMark(member), TooltipText = participant.Name,
                    AccessibilityName = participant.Name, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
                crew.AddChild(face);
            }
        }
        var statusInk = outcome.Result == ChoreographyResult.Complete ? Ink : Burgundy;
        EditorialLabel(result, char.ToUpper(status[0], UiCulture) + status[1..], 31, statusInk).Name = "home-display-outcome";
        Rule(result, statusInk, 2);
        var tally = new HFlowContainer { Name = "home-display-count", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TooltipText = BiographyText("Tally against the required number of holders", "Счёт участников относительно необходимого числа") };
        tally.AddThemeConstantOverride("h_separation", 6);
        result.AddChild(tally);
        for (var index = 0; index < display.MinimumParticipants; index++)
        {
            var present = index < outcome.Participants;
            var mark = new PanelContainer { CustomMinimumSize = new Vector2(23, 18), MouseFilter = MouseFilterEnum.Ignore };
            var ink = new StyleBoxFlat { BgColor = present ? Ink : new Color(0,0,0,0), BorderColor = present ? Ink : Burgundy };
            ink.SetBorderWidthAll(2);
            TerracePresentation.UseStyle(mark, "panel", ink);
            tally.AddChild(mark);
        }
        var totals = BiographyText($"{outcome.Participants} took part", $"Участвовали: {outcome.Participants}");
        if (outcome.Quality is { } quality)
            totals += "\n" + DisplayGrade(terms.EstimatedQuality, outcome.Participants, display.MinimumParticipants, quality, true);
        var counted = BoldLabel(result, totals, 19, Ink);
        counted.Name = "home-display-attendance";
        counted.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        counted.TooltipText = GradeExplanation();
        counted.SetMeta("participants", outcome.Participants);
        if (outcome.Quality is { } grade) counted.SetMeta("quality", grade);
        // The hearing belongs to the organizer. Supporting a repeat in the
        // hearing does not make someone a holder at this match or the artist.
        if (observer == display.OrganizationId &&
            _world.LastReview(observer, fixture.Id, revision.HistoryId) is { Reprint: not null } vote)
        {
            var minutes = vote.Entry().Id;
            var link = RoomLink(result, BiographyText("Repeat vote", "Голосование за повтор") + " · " +
                MatchDate(vote.Day), () => OpenArchiveRecord(minutes));
            link.Name = "home-display-repeat";
            link.SetMeta("history_id", minutes.Value.ToString("N"));
            link.TooltipText = HearingLine(vote);
        }
        var shortfall = display.MinimumParticipants - outcome.Participants;
        if (shortfall > 0) OverviewLabel(result, BiographyText($"Short of the plan by {shortfall}.", $"До плана не хватило: {shortfall}."), 17, Burgundy);
        if (outcome.OrganizerParticipants.Count > 0)
            OverviewLabel(result, OrganizationName(display.OrganizationId) + " · " + Names(outcome.OrganizerParticipants), 17, Ink);
        if (display.Partner is { } partner && outcome.PartnerParticipants.Count > 0)
            OverviewLabel(result, OrganizationName(partner.OrganizationId) + " · " + Names(outcome.PartnerParticipants), 17, Ink);
        foreach (var (eventId, name, text) in new[] {
            (display.ConfirmationHistoryId, "home-display-original-order", BiographyText("Open the paid order", "Открыть оплаченный заказ")),
            (outcome.HistoryId, "home-display-outcome-record", BiographyText("Open the match report", "Открыть запись матча")) })
        {
            if (_simulator.HistoryTextFor(eventId, observer) is null) continue;
            var link = RoomLink(result, text, () => OpenArchiveRecord(eventId));
            link.Name = name;
            link.SetMeta("history_id", eventId.Value.ToString("N"));
        }
    }
}
