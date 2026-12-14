using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OrganizationId? _albumGroup;
    private FixtureId? _albumMark;
    private bool _albumAway;
    private ReadingDesk _collectionBook;

    private void OpenVisit(FixtureId id)
    {
        _albumGroup = GetSelectedOrganization().Id;
        _albumMark = id;
        _albumAway = false;
        ShowWorkspace(Workspace.Museum);
        ReadPaper(_collectionBook, "visits");
    }

    private void BuildVisitAlbum(VBoxContainer album)
    {
        var group = GetSelectedOrganization();
        if (_albumGroup != group.Id)
        {
            _albumGroup = group.Id;
            _albumMark = null;
            _albumAway = false;
        }
        var passport = _simulator.OrganizationPassport(group.Id);
        GroupColours(album, group, "album-knit", BiographyText(
            $"{passport.HomeMatches} home   /   {passport.AwayMatches} away   /   {passport.Grounds.Count} grounds",
            $"Дома {passport.HomeMatches}   /   Выезды {passport.AwayMatches}   /   Стадионы {passport.Grounds.Count}"));
        var spread = Columns(album, 12);
        var index = DocumentSurface(spread, "document", Sheet, .79f);
        var leaf = ColumnBody(spread, 1.56f);
        var choice = new CheckButton { Name = "album-away", Text = BiographyText("Away only", "Только выезды"), ButtonPressed = _albumAway };
        choice.AddThemeColorOverride("font_color", Ink);
        choice.AddThemeColorOverride("font_pressed_color", Burgundy);
        index.AddChild(choice);
        var list = NewList(348);
        list.Name = "album-index";
        StyleRegisterIndex(list);
        index.AddChild(list);
        var entries = Array.Empty<PassportEntry>();
        void Select(int slot)
        {
            ClearChildren(leaf);
            if (slot < 0 || slot >= entries.Length)
            {
                var place = WorldPhotograph(leaf, "album-first-ground", "world_ground_gate", 1, 200,
                    BiographyText("Attendance", "Посещения"), _albumAway ? BiographyText("No away trips yet", "Выездов пока нет")
                    : BiographyText("Your first match", "Первый матч группы"));
                OverviewLabel(place, BiographyText("A visit is filed when someone from the group attends.",
                    "Запись появится, когда кто-нибудь из группы побывает на матче."), 19, Sheet);
                FixtureSlips(leaf, _simulator.UpcomingMatchdays(group.Id).Where(game =>
                    !_albumAway || _simulator.MatchdayVenueFor(group.Id, game.Id) == MatchdayVenue.Away),
                    "album-plan-", fixture => OpenMatchday(fixture));
                return;
            }
            var visit = entries[slot];
            _albumMark = visit.FixtureId;
            var photo = WorldPhotograph(leaf, "album-photo", visit.Venue == MatchdayVenue.Away
                ? "world_station_platform" : "stadium_mountain_ground", 1, 236, MatchDate(visit.Date), AtlasCityLabel(visit.City));
            OverviewLabel(photo, visit.Ground, 18, Sheet);
            VisitStub(leaf, visit, () => OpenMatchday(visit.FixtureId), "album-open-match", Ui("nav-matchday"));
        }
        void Populate()
        {
            entries = passport.Entries.Where(item => !_albumAway || item.Venue == MatchdayVenue.Away).Reverse().ToArray();
            list.Clear();
            list.Visible = entries.Length != 0;
            foreach (var item in entries)
            {
                int row = list.AddItem($"{OverviewDate(item.Date)}   {AtlasCityLabel(item.City)}   {item.Score}");
                list.SetItemTooltip(row, WorkshopMatch(item.FixtureId, item.Match) + "   /   " + item.Ground);
            }
            int selected = Math.Max(0, Array.FindIndex(entries, e => e.FixtureId == _albumMark));
            if (list.Visible)
            {
                list.Select(selected);
                list.EnsureCurrentIsVisible();
            }
            Select(selected);
        }
        list.ItemSelected += row => { PresentationAudio.Play(PresentationAudio.Cue.Stamp); Select((int)row); };
        choice.Toggled += away => { _albumAway = away; Populate(); };
        Populate();
    }

    private void VisitStub(Container parent, PassportEntry mark, Action action, string key, string link)
    {
        var stub = DocumentSurface(parent, "ticket", new Color("dfd0b6"), 1, 19, 14);
        stub.Name = key + "-stub";
        var row = Columns(stub, 16);
        var description = ColumnBody(row, 2.4f);
        var end = ColumnBody(row);
        var side = CareerUi(mark.Venue == MatchdayVenue.Away ? "away" : "home");
        BoldLabel(description, (side + "    /    " + MatchDate(mark.Date)).ToUpper(UiCulture), 18, Burgundy);
        Rule(description, Ink, 2);
        EditorialLabel(description, WorkshopMatch(mark.FixtureId, mark.Match), 29, Ink);
        OverviewLabel(description, mark.Ground + "   /   " + AtlasCityLabel(mark.City), 18, Ink);
        var score = EditorialLabel(end, mark.Score ?? "—", 41, StampViolet);
        score.Rotation = -.045f;
        OverviewLabel(end, BiographyText($"Group attendance  {mark.Party}", $"От группы  {mark.Party}"), 17, Ink);
        var open = SeasonLink(stub, link, key, action);
        open.SetMeta("fixture_id", mark.FixtureId.Value.ToString());
    }

    private VBoxContainer _contactsRecord;

    private void PrintContacts(RelationshipIcebergView view)
    {
        ClearChildren(_contactsRecord);
        if (view == null) return;
        var group = _world.Organizations[view.SubjectId];
        GroupColours(_contactsRecord, group, "contact-knit", TierName(view.Tier.Visible) + "   /   " + _world.Clubs[group.ClubId].Name);
        var o = view.Observations;
        var rows = Columns(_contactsRecord, 6);
        void Pair(string title, string a, int first, string b, int second)
        {
            var panel = DocumentSurface(rows, "document", Sheet, 1, 14, 9);
            BoldLabel(panel, title.ToUpper(UiCulture), 17, Burgundy);
            var ratio = new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 9) };
            panel.AddChild(ratio);
            ratio.Draw += () =>
            {
                float width = ratio.Size.X;
                ratio.DrawRect(new Rect2(0,0,width,9), RuleInk);
                if (first + second == 0) return;
                float good = width * first / (first + second);
                ratio.DrawRect(new Rect2(0,0,good,9), new Color("23594e"));
                ratio.DrawRect(new Rect2(good,0,width-good,9), Burgundy);
            };
            ratio.Resized += ratio.QueueRedraw;
            OverviewLabel(panel, $"{a}  {first}    /    {b}  {second}", 17, Ink);
        }
        Pair(BiographyText("Joint displays", "Совместные показы"), BiographyText("Accepted", "Принято"), o.Accepted, BiographyText("Declined", "Отклонено"), o.Declined);
        Pair(BiographyText("Questions", "Запросы"), BiographyText("Answered", "Ответы"), o.Answered, BiographyText("Unclear", "Без ясности"), o.Evaded);
        Pair(BiographyText("Obligations", "Обязательства"), BiographyText("Repaid", "Выполнено"), o.Repaid, BiographyText("Missed", "Пропуски"), o.Missed);
    }
}
