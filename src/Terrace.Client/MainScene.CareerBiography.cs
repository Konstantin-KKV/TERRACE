using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private const int CareerBiographyRecordLimit = 12;
    private const int PassportStampLimit = 4;

    /// <summary>
    /// The supporter's passport as a document of its own: a heavy spine, the holder and attendance figures on the left page and
    /// the latest stamps, newest first, on the right. Every figure and stamp comes from <see cref="CampaignSimulator.IndividualPassport"/>;
    /// booked trips are counted only as tickets for matches still to come, never as stamps.
    /// </summary>
    private void BuildCareerPassport(PersonalCareer career, Character character, PassportView passport)
    {
        var cover = new PanelContainer { Name = "career-passport", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var style = PaperStyle(new Color("ece4d2"), Ink, 24, 18);
        style.BorderWidthLeft = 8;
        TerracePresentation.UseStyle(cover, "panel", style);
        _careerMode.AddChild(cover);
        var pages = new HBoxContainer();
        pages.AddThemeConstantOverride("separation", 26);
        cover.AddChild(pages);

        var holder = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        holder.AddThemeConstantOverride("separation", 6);
        pages.AddChild(holder);
        DesignKitPreview.AddPortrait(holder, character.Id, 80);
        CareerKicker(holder, BiographyText("Supporter passport", "Паспорт болельщика"), Burgundy);
        EditorialLabel(holder, character.Name, 27, Ink);
        var figures = new GridContainer { Name = "career-passport-figures", Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        figures.AddThemeConstantOverride("h_separation", 16);
        holder.AddChild(figures);
        ConditionFigure(figures, $"{passport.Matches}", CareerUi("figure-matches"), wrap: false);
        ConditionFigure(figures, $"{passport.HomeMatches}", CareerUi("home"), wrap: false);
        ConditionFigure(figures, $"{passport.AwayMatches}", CareerUi("away"), wrap: false);
        ConditionFigure(figures, $"{passport.Grounds.Count}", CareerUi("figure-grounds"), wrap: false);

        var firsts = new List<string>();
        if (passport.FirstMatch is { } first)
            firsts.Add(BiographyText($"First stamp {LongDate(first)}", $"Первый штамп: {LongDate(first)}"));
        if (passport.FirstAwayMatch is { } firstAway)
            firsts.Add(BiographyText($"first away {LongDate(firstAway)}", $"первый выезд: {LongDate(firstAway)}"));
        if (firsts.Count > 0) OverviewLabel(holder, string.Join(" · ", firsts), 18, MutedInk);
        if (passport.Cities.Count > 0)
            FieldLine(holder, BiographyText("Cities", "Города"), string.Join(", ", passport.Cities.Select(AtlasCityLabel)));
        if (passport.Countries.Count > 1)
            FieldLine(holder, BiographyText("Countries", "Страны"), string.Join(", ", passport.Countries));
        var toCome = career.Trips.Count(trip => trip.Result is null);
        if (toCome > 0)
            BoldLabel(holder, BiographyText($"Tickets for matches to come: {toCome}", $"Билеты на предстоящие матчи: {toCome}"), 18, Ink)
                .Name = "career-passport-tickets";

        pages.AddChild(new ColorRect { Color = RuleInk, CustomMinimumSize = new Vector2(1, 0), MouseFilter = Control.MouseFilterEnum.Ignore });

        var stamps = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        stamps.AddThemeConstantOverride("separation", 8);
        pages.AddChild(stamps);
        CareerKicker(stamps, BiographyText("Latest stamps", "Последние штампы"), MutedInk);
        if (passport.Entries.Count == 0)
        {
            OverviewLabel(stamps, BiographyText("No stamps yet. A stamp is added when attendance at a match is recorded.",
                "Штампов пока нет. Штамп ставится, когда записано посещение матча."), 19, MutedInk);
            return;
        }

        var sheet = new HFlowContainer { Name = "career-passport-stamps", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sheet.AddThemeConstantOverride("h_separation", 10);
        sheet.AddThemeConstantOverride("v_separation", 10);
        stamps.AddChild(sheet);
        var latest = Enumerable.Reverse(passport.Entries).Take(PassportStampLimit).ToList();
        for (var index = 0; index < latest.Count; index++)
            PassportStamp(sheet, latest[index], index);
        var earlier = passport.Entries.Count - latest.Count;
        if (earlier > 0)
            OverviewLabel(stamps, BiographyText($"Earlier stamps ({earlier}) are in the personal record below.",
                $"Более ранние штампы ({earlier}) — в личных записях ниже."), 17, MutedInk);
    }

    /// <summary>One stamp: date and side in stamp violet, the match, the ground and city, and with whom the supporter went.</summary>
    private void PassportStamp(HFlowContainer sheet, PassportEntry entry, int index)
    {
        var stamp = new PanelContainer { Name = $"career-passport-stamp-{index}", CustomMinimumSize = new Vector2(250, 0) };
        var border = new StyleBoxFlat
        {
            DrawCenter = false, BorderColor = StampViolet,
            ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8
        };
        border.SetBorderWidthAll(2);
        border.SetCornerRadiusAll(6);
        stamp.AddThemeStyleboxOverride("panel", border);
        sheet.AddChild(stamp);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 2);
        stamp.AddChild(body);

        var side = CareerUi(entry.Venue == MatchdayVenue.Away ? "away" : "home");
        var head = OverviewLabel(body, $"{LongDate(entry.Date)} · {side}".ToUpper(UiCulture), 16, StampViolet);
        head.AutowrapMode = TextServer.AutowrapMode.Off;
        var match = _world.Fixtures.FirstOrDefault(item => item.Id == entry.FixtureId) is { } fixture ? FixtureLabel(fixture) : entry.Match;
        BoldLabel(body, entry.Score is { } score ? $"{match} {score}" : match, 18, Ink);
        OverviewLabel(body, $"{entry.Ground}, {AtlasCityLabel(entry.City)}" + (entry.Country is { } country ? " · " + (_russian && country == "Russia" ? "Россия" : country) : string.Empty),
            17, MutedInk);
        var company = entry.OrganizationId is null
            ? BiographyText("Independently", "Самостоятельно")
            : BiographyText($"With {entry.With}", $"С группой «{entry.With}»");
        if (entry.OrganizationId is not null && entry.Party > 1)
            company += BiographyText($" · {entry.Party} members", $" · {entry.Party} чел.");
        OverviewLabel(body, company, 17, MutedInk);
    }

    /// <summary>
    /// The biography folds out of the bottom of the personal record: the history the supporter can read about themselves, each
    /// entry dated in full and with its source. It is built only when first opened, so large careers do not slow the diary.
    /// </summary>
    private void BuildCareerBiography(VBoxContainer register, PersonalCareer career, Character character)
    {
        Rule(register, RuleInk, 1);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        register.AddChild(head);
        var toggle = new Button
        {
            Text = BiographyText("Biography", "Биография"), Name = "career-biography",
            ToggleMode = true, Alignment = HorizontalAlignment.Left, SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        StyleBiographyToggle(toggle);
        head.AddChild(toggle);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        body.AddThemeConstantOverride("separation", 6);
        register.AddChild(body);

        var id = career.CharacterId;
        const int gutter = 176;

        var place = character.Locality
            ?? (_world.Clubs.TryGetValue(character.ClubAffinity, out var club) ? club.City : null);
        RecordLine(body, BiographyText("Began", "Начало"),
            place is null ? LongDate(career.StartedOn) : $"{place}, {LongDate(career.StartedOn)}", Ink, gutter: gutter);

        var groups = _world.Organizations.Values.Where(item => item.Members.TryGetValue(id, out var membership)
                && WorldState.IsCurrentMember(membership))
            .OrderBy(item => item.Name, StringComparer.Ordinal).ToList();
        if (groups.Count == 0)
            RecordLine(body, BiographyText("Groups", "Группы"), BiographyText("Not on any register.", "Ни в одной группе."), Ink, gutter: gutter);
        foreach (var group in groups)
        {
            var role = MembershipStatusLabel(group.Members[id]);
            if (group.LeaderId == id) role += BiographyText(" · holds office", " · занимает должность");
            RecordLine(body, group.Name, role, Ink, gutter: gutter);
        }

        Rule(body, RuleInk, 1);
        BoldLabel(body, BiographyText("On the record", "В записях"), 19, Ink);

        toggle.Toggled += opened =>
        {
            body.Visible = opened;
            if (!opened || body.HasNode("biography-history")) return;
            var events = new VBoxContainer { Name = "biography-history" };
            events.AddThemeConstantOverride("separation", 6);
            body.AddChild(events);
            var count = 1 + career.Activities.Count + career.Commitments.Count
                + career.Trips.Count + career.Trips.Count(trip => trip.OutcomeId.HasValue);
            var visible = _simulator.PersonalHistory(id);

            foreach (var record in visible.Take(CareerBiographyRecordLimit))
                RecordLine(events, LongDate(record.Date),
                    $"{BiographyRecordText(record, career)} ({BiographyProvenance(record.Provenance)})", Ink, gutter: gutter);

            if (count > visible.Count)
                OverviewLabel(events, BiographyText("Some entries are unavailable in this profile.",
                    "Часть записей недоступна в этой биографии."), 17, MutedInk);
            if (visible.Count > CareerBiographyRecordLimit)
                OverviewLabel(events, BiographyText($"Showing the last {CareerBiographyRecordLimit} entries.",
                    $"Показаны последние {CareerBiographyRecordLimit} записей."), 17, MutedInk);
        };
    }

    /// <summary>A fold on paper: underlined when closed; marked by a bar at the left edge, not only by colour, when open.</summary>
    private static void StyleBiographyToggle(Button toggle)
    {
        var closed = PaperStyle(Sheet, Ink, 12, 6);
        closed.SetBorderWidthAll(0);
        closed.BorderWidthBottom = 2;
        var hover = PaperStyle(new Color("e2d7c6"), Ink, 12, 6);
        hover.SetBorderWidthAll(0);
        hover.BorderWidthBottom = 2;
        var open = PaperStyle(new Color("ece4d2"), Ink, 12, 6);
        open.SetBorderWidthAll(0);
        open.BorderWidthLeft = 5;
        open.BorderWidthBottom = 2;
        toggle.AddThemeStyleboxOverride("normal", closed);
        toggle.AddThemeStyleboxOverride("hover", hover);
        toggle.AddThemeStyleboxOverride("pressed", open);
        toggle.AddThemeStyleboxOverride("hover_pressed", open);
        toggle.AddThemeColorOverride("font_pressed_color", Ink);
        toggle.AddThemeColorOverride("font_hover_pressed_color", Ink);
        toggle.AddThemeFontSizeOverride("font_size", 20);
    }

    private string BiographyRecordText(HistoricalEvent record, PersonalCareer career)
    {
        if (record.Id == career.StartedId)
            return BiographyText("Personal career opened.", "Личная карьера началась.");
        if (career.Activities.FirstOrDefault(item => item.RecordId == record.Id) is { } activity)
            return $"{CareerUi($"activity-{activity.Kind}")} · {CareerUi("hours-short", activity.Hours)}";
        if (career.Commitments.Any(item => item.RecordId == record.Id && item.Kind == CareerCommitmentKind.ReturnToActivity))
            return BiographyText("Returned to active supporter life.", "Возвращение к делам группы.");
        if (career.Trips.FirstOrDefault(item => item.BookedId == record.Id) is { } trip)
            return CareerUi("offer-booked", CareerUi($"travel-{trip.Travel}"));
        return record.Description;
    }

    private string BiographyProvenance(DataProvenance provenance) => _russian
        ? provenance switch
        {
            DataProvenance.Fictional => "вымышлено",
            DataProvenance.Verified => "проверено",
            DataProvenance.Simulated => "смоделировано",
            _ => "не проверено"
        }
        : ProvenanceLabel(provenance);

    private string BiographyText(string english, string russian) => _russian ? russian : english;
}
