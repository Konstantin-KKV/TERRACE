using Godot;
using Terrace.Core;
using System.Linq;

public partial class MainScene
{
    private FoldableContainer _newsFold;
    private VBoxContainer _newsColumns;
    private EventId? _newsPinned;

    private void ShowInNewsDesk(EventId id)
    {
        if (_simulator.PublishedNewsItem(GetSelectedOrganization().Id, id) is null) return;
        if (_readingKey == "archive") CloseReading();
        _newsPinned = id;
        ReadPaper(_accounts, "newspaper");
        RevealNewsArticle();
    }

    private void RevealNewsArticle()
    {
        if (_newsColumns.FindChild("news-record-*", false, false) is not Button headline) return;
        headline.GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }

    private void BuildNewsDesk(VBoxContainer records)
    {
        _newsFold = new FoldableContainer
        {
            Name = "news-desk", Folded = true,
            Title = _russian ? "Газета трибуны" : "The terrace paper"
        };
        records.AddChild(_newsFold);
        _newsColumns = new VBoxContainer { Name = "news-edition" };
        _newsFold.AddChild(_newsColumns);
        _newsFold.FoldingChanged += folded => { if (!folded) RefreshNewsDesk(); };
    }

    private void RefreshNewsDesk()
    {
        if (_newsFold is null || _newsFold.Folded) return;
        ClearChildren(_newsColumns);
        var observer = GetSelectedOrganization().Id;
        var clipping = _newsPinned is { } id ? _simulator.PublishedNewsItem(observer, id) : null;
        var mast = new HBoxContainer { Name = "news-masthead" };
        _newsColumns.AddChild(mast);
        PressName(mast, _russian ? "С ТРИБУН" : "FROM THE STANDS", _russian ? 74 : 52);
        var dispatch = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        mast.AddChild(dispatch);
        var runningTitle = BoldLabel(dispatch, clipping is null
            ? BiographyText("TERRACE   /   CHRONICLE", "TERRACE   /   ХРОНИКА")
            : BiographyText("ARCHIVE   /   CLIPPING", "АРХИВ   /   ВЫРЕЗКА"), 18, Ink);
        runningTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        runningTitle.AddThemeFontOverride("font", _figureFont);
        Rule(dispatch, Ink, 2);
        var dateLine = OverviewLabel(dispatch, MatchDate(clipping?.Date ?? _world.CurrentDate), 18, Burgundy);
        dateLine.HorizontalAlignment = HorizontalAlignment.Right;
        dateLine.Name = "news-date";
        dateLine.AutowrapMode = TextServer.AutowrapMode.Off;
        dateLine.AddThemeFontOverride("font", _figureFont);
        dateLine.VerticalAlignment = VerticalAlignment.Center;
        Rule(_newsColumns, Ink, 6);
        Rule(_newsColumns, Ink, 1);
        // An archived article has its own date and cannot acquire later quotes,
        // fixtures or today's headline just because it was opened from history.
        var news = clipping is null ? _simulator.PublicNews(observer).ToArray() : new[] { clipping };
        if (clipping != null)
        {
            var recent = RoomLink(mast, BiographyText("Latest edition", "Свежий выпуск"), () =>
            {
                _newsPinned = null;
                ReadPaper(_accounts, "newspaper");
                RevealNewsArticle();
            });
            recent.Name = "news-return-to-current";
            recent.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
        // Illustrate only the already-published lead. The same issue keeps its plate
        // until another story leads, regardless of which observer has opened the desk.
        var photo = PressPrint(_newsColumns, "news-terrace-print", 225);
        var leadType = news.FirstOrDefault()?.Type;
        photo.Texture = (leadType switch
        {
            "FixtureResult" or WorldState.SeasonCompletedHistoryType => TerraceKitArt.Photo("world_ground_gate"),
            "LeadershipSuccession" or "ClubOwnershipChanged" or "OpenMeetingHeld"
                => PhaseSixArt.Environment("meeting-room"),
            "InternationalProgramAgreed" or "InternationalProgramResolved" or "DepotServiceDisrupted"
                => TerraceKitArt.Photo("world_station_hall"),
            "BranchFounded" or "OrganizationSplit" => PhaseSixArt.Environment("01-basement"),
            "CommunityEventResolved" or "CommunityTraditionEstablished" => PhaseSixArt.Environment("gallery"),
            _ => null
        }) ?? photo.Texture;
        EventId? selected = null;
        if (clipping == null)
        {
            selected = PrintOfficialDesk(_newsColumns,observer);
            PrintSharedReports(_newsColumns);
        }
        OfficialPressFile editorial = null;
        if (news.Length == 0)
            OverviewLabel(_newsColumns, _russian ? "Публичных сообщений пока нет." : "No public dispatches yet.", 19, MutedInk);
        bool lead = true;
        foreach (var article in news)
        {
            var date = MatchDate(article.Date);
            var rubrik = BoldLabel(_newsColumns, date + "   /   " + ArchiveKind(article.Type).ToUpper(UiCulture), 17, Burgundy);
            rubrik.AddThemeFontOverride("font", _figureFont);
            if (article.Id != selected && article.Type is "ChoreographyOutcome" or "ChantPerformance" or "CommunityEventResolved"
                && (editorial ??= new OfficialPressFile(_world)).Find(article.Id) is { Question: true } shortage)
                EditorialLabel(_newsColumns, BiographyText("Opinion   /   ", "Мнение   /   ") + QuestionFromPaper(shortage), 20, Ink);
            var letter = PrintedLetter(article);
            var title = letter is null ? ArchiveText(article) : OfficialHeading(letter);
            var headline = RoomLink(_newsColumns, title, () => OpenArchiveRecord(article.Id));
            headline.AddThemeFontOverride("font", _editorialFont);
            headline.AddThemeFontSizeOverride("font_size", lead ? 32 : 22);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var rest = state == "normal";
                var style = PaperStyle(rest ? Colors.Transparent : new Color("e1d3b8"), Burgundy, 8, 6);
                style.SetBorderWidthAll(0);
                if (!rest) style.BorderWidthLeft = 4;
                TerracePresentation.UseStyle(headline, state, style);
                headline.AddThemeColorOverride(rest ? "font_color" : "font_" + state + "_color", rest ? Ink : Burgundy);
            }
            headline.AddThemeColorOverride("font_focus_color", Burgundy);
            headline.Name = $"news-record-{article.Id.Value:N}";
            headline.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            headline.Alignment = HorizontalAlignment.Left;
            headline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            if (letter != null) OverviewLabel(_newsColumns, OfficialDetails(letter), 19, Ink);
            Rule(_newsColumns, TerracePresentation.Rule, 1);
            if (lead && clipping == null) PrintOtherStands();
            lead = false;
        }
        if (news.Length == 0) PrintOtherStands();
    }

    // Keep an attributed public quote separate from the dated news feed. In particular,
    // a group's statement about money is its statement, never a peek at its actual books.
    private void PrintOtherStands()
    {
        var ours = GetSelectedOrganization();
        var next = _simulator.UpcomingMatchdays(ours.Id)
            .FirstOrDefault(f => f.HomeClubId == ours.ClubId || f.AwayClubId == ours.ClubId);
        var opponent = next == null ? null : next.HomeClubId == ours.ClubId
            ? _world.Clubs[next.AwayClubId] : _world.Clubs[next.HomeClubId];
        var subjects = _world.Organizations.Values.Where(g => g.Id != ours.Id
                && (g.ClubId == ours.ClubId || g.ClubId == opponent?.Id))
            .OrderBy(g => g.ClubId == ours.ClubId ? 0 : 1).ThenBy(g => g.Name, System.StringComparer.Ordinal)
            .DistinctBy(g => g.ClubId)
            .Select(g => (Group: g, Note: PublicCityNote(g)))
            .Where(item => item.Note != null).ToArray();
        if (subjects.Length == 0) return;
        var row = Columns(_newsColumns, 24);
        row.Name = "news-other-stands";
        foreach (var (group, note) in subjects)
        {
            var column = ColumnBody(row);
            var shared = group.ClubId == ours.ClubId;
            var title = shared ? BiographyText("ON OUR STAND", "НА НАШЕЙ ТРИБУНЕ")
                : BiographyText("NEXT OPPONENT", "У СОПЕРНИКА") + "   /   " + OverviewDate(next.Date);
            BoldLabel(column, title, 17, Burgundy).AddThemeFontOverride("font", _figureFont);
            var link = RoomLink(column, group.Name, () => OpenRelationshipsFor(group.Id));
            link.Name = "news-dossier-" + group.Id.Value.ToString("N");
            link.Icon = ClubBadge(group.ClubId);
            link.AddThemeConstantOverride("icon_max_width", 26);
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.Alignment = HorizontalAlignment.Left;
            var source = IcebergEvidenceBasis(note) + (note.Date is { } date ? "   /   " + MatchDate(date) : "");
            OverviewLabel(column, source, 17, MutedInk);
            var statement = IcebergEvidenceWording(note);
            var prefix = group.Name + ": ";
            if (statement.StartsWith(prefix, System.StringComparison.Ordinal)) statement = statement[prefix.Length..];
            EditorialLabel(column, statement, 21, Ink);
        }
        Rule(_newsColumns, Ink, 2);
    }

}
