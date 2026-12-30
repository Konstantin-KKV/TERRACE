using Terrace.Application;
using Godot;
using System.Linq;

public partial class MainScene
{
    private static Control SectionFrame(Control section) => section.GetParent<Control>();

    private void CouncilPages(VBoxContainer room, Control rules, Control roster, Control recruitment, Control authority, Control branches)
    {
        var desk = _councilDesk = NewDesk(room, "council", Ui("nav-assembly"));
        var votes = (FoldableContainer)authority.FindChild("assembly-franchise", true, false);
        PaperLink(desk, "constitution", "Charter and roll", "Устав и состав", page =>
        {
            var row = Columns(page);
            var cover = ColumnBody(row, .81f);
            Frontispiece(cover, "hq_native", Ui("assembly-constitution"), OrganizationName(GetSelectedOrganization().Id), 230);
            RegionalReading(cover);
            PlacePaper(cover, rules);
            PlacePaper(row, roster, 1.4f);
            ExtendList(_memberList, 228);
            if (_memberList.ItemCount > 0 && _memberList.IsItemSelectable(0) && _memberList.GetSelectedItems().Length == 0)
            {
                _memberList.Select(0);
                OnMemberSelected(0);
            }
        });
        PaperLink(desk, "leadership", "Leadership and ballot", "Руководство и выборы", page =>
        {
            var row = Columns(page, 10);
            var protocol = ColumnBody(row, 1.35f);
            GroupColours(protocol, GetSelectedOrganization(), "leadership-knit", Ui("assembly-leadership"));
            LeadershipAgreementNote(protocol);
            PlacePaper(protocol, _leadershipSheet);
            PlacePaper(protocol, _assemblyAgenda);
            var electorate = ColumnBody(row);
            PlacePaper(electorate, authority);
            bool closed = votes.Folded;
            votes.Folded = false;
            _putBack.Push(() => votes.Folded = closed);
        });
        PaperLink(desk, "admissions", "Applications", "Заявки", page =>
        {
            if (!_candidateList.Visible)
                MemberPrint(page, "admissions-print", TerraceKitArt.Photo("world_ground_gate"),
                    Ui("assembly-recruitment"), OrganizationName(GetSelectedOrganization().Id), 170);
            PlacePaper(page, recruitment);
            ExtendList(_candidateList, 190);
        });
        PaperLink(desk, "branches", "Branches", "Отделения", page =>
        {
            var spread = Columns(page);
            PlacePaper(spread, branches, 2.45f);
            var list = ColumnBody(spread);
            var selected=GetSelectedOrganization();
            var link=_simulator.BranchLinkOf(selected.Id);
            var heading=link==null ? BiographyText("Our group","Наша группа") : link.IsAffiliated
                ? BiographyText("Parent group","Головная группа") : BiographyText("Founding group","Группа-учредитель");
            MemberPrint(list, "branch-origin-print", TerraceKitArt.Photo("hq_native"),
                heading, link==null?OrganizationName(selected.Id):OrganizationName(link.ParentId),214);
            PlacePaper(list, rules);
        });
        PaperLink(desk, "minutes", "Minutes", "Протоколы", CouncilMinuteBook);
    }

    private void EvidencePages(ReadingDesk desk, Control subject, Control standing, Control publication,
        Control privateFile, FoldableContainer chronology)
    {
        PaperLink(desk, "iceberg", "Iceberg", "Айсберг", page =>
        {
            // The chart owns its text shaper for its entire lifetime. Keep it in the scene tree.
            var hidden = desk.Home.GetChildren().OfType<Control>().Where(c => c != _networkPanel && c.Visible).ToArray();
            foreach (var control in hidden) control.Hide();
            desk.Home.Show();
            var closed = _networkPanel.Folded;
            _networkPanel.Folded = false;
            _putBack.Push(() =>
            {
                foreach (var control in hidden) control.Show();
                _networkPanel.Folded = closed;
            });
            RefreshRelationshipNetwork();
        });
        PaperLink(desk, "dossier", "Dossier and tiers", "Досье и тиры", page =>
        {
            PlacePaper(page, subject);
            var spread = Columns(page);
            PlacePaper(spread, standing, .82f);
            var notes = ColumnBody(spread, 1.5f);
            PlacePaper(notes, publication);
            PlacePaper(notes, privateFile);
            var closed = _relationshipTierReasonsPanel.Folded;
            _relationshipTierReasonsPanel.Folded = false;
            _putBack.Push(() => _relationshipTierReasonsPanel.Folded = closed);
        });
        PaperLink(desk, "chronicle", "History and sources", "История и источники", page =>
        {
            PlacePaper(page, subject);
            PlacePaper(page, _contactsRecord);
            var row = Columns(page);
            var publicSide = ColumnBody(row);
            PlacePaper(publicSide, publication);
            UnfoldPaper(publicSide, chronology);
            FitRegisterRows(_relationshipTimeline, 245);
            PlacePaper(row, privateFile, 1.25f);
            FitRegisterRows(_icebergClaimList, 179);
        });
        PaperLink(desk, "internal", "Internal decisions", "Решения группы", page =>
        {
            MemberPrint(page, "internal-decision-print", PhaseSixArt.Environment("meeting-room"),
                Ui("relationship-internal-policy"), OrganizationName(GetSelectedOrganization().Id), 164);
            var columns = Columns(page);
            var file = DocumentSurface(columns, "document", Sheet, 1.55f);
            if (_internalPolicyPanel.Visible) UnfoldPaper(file, _internalPolicyPanel);
            else
            {
                EditorialLabel(file, BiographyText("No decisions on file", "Решений в деле пока нет"), 26, Ink);
                OverviewLabel(file, BiographyText("Open the council to propose a motion. The group's decisions will appear here.",
                    "Вынесите вопрос в совете. Здесь появятся решения группы."), 19, Ink);
            }
            RoomLink(file, Ui("nav-assembly"), () => ShowWorkspace(Workspace.Group)).Name = "internal-go-council";
            var notes = DocumentSurface(columns, "archive_folder", Sheet);
            PlacePaper(notes, subject);
            PlacePaper(notes, publication);
        });
    }

    private ReadingDesk _accounts;

    private void OpenAccounts(string key)
    {
        ShowWorkspace(Workspace.Records);
        ReadPaper(_accounts, key);
    }

    private void RecordPages(VBoxContainer room, Control expenses, Control budget)
    {
        var desk = _accounts = NewDesk(room, "accounts", Ui("nav-ledger"));
        PaperLink(desk, "receipts", "Receipts", "Проводки", page =>
        {
            PlacePaper(page, _cashbookOpening);
            PlacePaper(page, _cashMovementsBinding);
            FitRegisterRows(_transactionList, 325);
            var blank = DocumentSurface(page, "receipt", Sheet);
            EditorialLabel(blank, BiographyText("No payments on file", "Проводок пока нет"), 28, Ink);
            OverviewLabel(blank, BiographyText("When the group pays for travel, printing or a room, select a line to read the receipt.",
                "После оплаты поездки, тиража или помещения выберите строку, чтобы увидеть квитанцию."), 20, Ink);
            var links = Columns(blank);
            RoomLink(links, Ui("budget"), () => ReadPaper(desk, "audit")).Name = "cash-go-budget";
            RoomLink(links, Ui("nav-room"), () => ShowWorkspace(Workspace.Overview));
            RoomLink(links, Ui("nav-world"), () => ShowWorkspace(Workspace.World));
            blank.GetParent<Control>().Visible = !_cashMovementsBinding.Visible;
            void Update() => blank.GetParent<Control>().Visible = !_cashMovementsBinding.Visible;
            _cashMovementsBinding.VisibilityChanged += Update;
            _putBack.Push(() => _cashMovementsBinding.VisibilityChanged -= Update);
        });
        PaperLink(desk, "audit", "Budget and expenses", "Бюджет и расходы", page =>
        {
            // Open at the controls named by the tab. Keep the forecast and
            // commitments on the same sheet without repeating the cover first.
            PlacePaper(page, budget);
            PlacePaper(page, expenses);
            PlacePaper(page, _cashbookOpening);
        });
        PaperLink(desk, "comparison", "Season book", "Книга сезонов", page =>
        {
            _refreshFront = () => ComparisonBook(page);
            _refreshFront();
        });
        PaperLink(desk, "honours", "Yearbook", "Ежегодник", page =>
        {
            _refreshFront = () =>
            {
                if (_world.Career?.IsPersonalMode != true)
                    BuildYearbook(page,SupporterYearbook.ForGroup(_world,GetSelectedOrganization().Id));
            };
            _refreshFront();
        });
        PaperLink(desk, "archive", "Archive", "Архив", page =>
        {
            PlacePaper(page, _archiveDesk);
            ExtendList(_historyList, 450);
        });
        PaperLink(desk, "newspaper", "Terrace paper", "Газета трибуны", page =>
        {
            if (_newsPinned is not null)
            {
                // A dated cutting has no current fixture list or cashbook panels.
                var clipping = DocumentSurface(page, "fanzine", Sheet, 1, 28, 19);
                _putBack.Push(() => _newsPinned = null);
                UnfoldPaper(clipping, _newsFold);
                RefreshNewsDesk();
                return;
            }
            var spread = Columns(page);
            var paper = DocumentSurface(spread, "fanzine", Sheet, 1.75f, 28, 19);
            var press = ColumnBody(spread);
            var cover = Frontispiece(press, "world_ground_gate", BiographyText("Local edition", "Местный выпуск"), OrganizationName(GetSelectedOrganization().Id), 275);
            var schedule = DocumentSurface(press, "document", Newsprint, 1, 21, 14);
            void RefreshFixtures()
            {
                var group = GetSelectedOrganization();
                cover.GetChild<Label>(1).Text = OrganizationName(group.Id);
                ClearChildren(schedule);
                var fixtures = _simulator.UpcomingMatchdays(group.Id).Take(3).ToArray();
                schedule.GetParent<Control>().Visible = fixtures.Length > 0;
                if (fixtures.Length == 0) return;
                PressName(schedule, BiographyText("Fixture list", "Афиша"), 38);
                Rule(schedule, Ink, 3);
                foreach (var fixture in fixtures)
                {
                    var game = new HBoxContainer();
                    schedule.AddChild(game);
                    var date = OverviewLabel(game, fixture.Date.ToString("dd.MM"), 22, Burgundy);
                    date.AddThemeFontOverride("font", _figureFont);
                    date.AutowrapMode = TextServer.AutowrapMode.Off;
                    date.VerticalAlignment = VerticalAlignment.Center;
                    var open = SeasonLink(game, FixtureLabel(fixture), "news-fixture-" + fixture.Id.Value.ToString("N"),
                        () => OpenMatchday(fixture.Id));
                    open.Alignment = HorizontalAlignment.Left;
                    open.AddThemeFontOverride("font", _editorialFont);
                    open.AddThemeFontSizeOverride("font_size", 22);
                }
            }
            _refreshFront += RefreshFixtures;
            RefreshFixtures();
            // Keep subscription controls alongside the schedule. The clipping
            // branch above deliberately has neither today's rack nor fixtures.
            _newsRail = new VBoxContainer { Name = "news-cuttings" };
            press.AddChild(_newsRail);
            _putBack.Push(() => _newsRail = null);
            void OpenSupplement(bool internalMail)
            {
                spread.Hide();
                var profiles=ColumnBody(page);
                void Back()=>ReadPaper(desk,"newspaper");
                _refreshFront=()=>
                {
                    ClearChildren(profiles);
                    if (internalMail) PrintStandCopies(profiles,Back);
                    else PrintDirectory(profiles,Back);
                };
                _refreshFront();
                _campaignScroll.ScrollVertical=0;
            }
            SeasonLink(press,BiographyText("Contributors and clubs","Авторы и клубы"),"news-directory",
                ()=>OpenSupplement(false));
            var circle=SeasonLink(press,BiographyText("Group copies","Только для группы"),"news-circle",
                ()=>OpenSupplement(true));
            void CheckMail()=>circle.Visible=_simulator.StandCopies(GetSelectedOrganization().Id).Count>0;
            _refreshFront+=CheckMail;
            CheckMail();
            SeasonLink(press, Ui("archive-title"), "news-open-index", () => ReadPaper(desk, "archive"));
            UnfoldPaper(paper, _newsFold);
            RefreshNewsDesk();
        });
    }
}
