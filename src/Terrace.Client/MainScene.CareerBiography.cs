using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string OfficeReplyCaption(OfficePreference reply) => OrganizationName(reply.Group)+"   /   "+
        (reply.Decline ? BiographyText("Declined leadership","Отказ от руководства")
            : BiographyText("Available for nomination","Согласие на выдвижение"));

    private string PassportCountry(string country) => !_russian ? country : country switch
    {
        "Russia" => "Россия",
        "Norhaven" => "Норхейвен",
        "Veyland" => "Вейланд",
        "Morocco" => "Марокко",
        "Brazil" => "Бразилия",
        "Israel" => "Израиль",
        "Italy" => "Италия",
        "Ukraine" => "Украина",
        "Türkiye" => "Турция",
        "Cyprus" => "Кипр",
        "Kosovo" => "Косово", "Albania" => "Албания",
        "United Kingdom" => CircuitRegister.For("terrace-firth").Regions[0].CountryRu,
        "Spain" => CircuitRegister.For("terrace-ibai").Regions[0].CountryRu,
        "Bosnia and Herzegovina" => CircuitRegister.For("terrace-neretva").Regions[0].CountryRu,
        "Belarus" => CircuitRegister.For("terrace-berezina").Regions[0].CountryRu,
        "Germany" => CircuitRegister.For("terrace-rhine").Regions[0].CountryRu,
        "Serbia" => CircuitRegister.For("terrace-danube").Regions[0].CountryRu,
        _ => country
    };

    private const int CareerBiographyRecordLimit = 12;
    private const int PassportStampLimit = 4;
    private CharacterId? _careerPassportHolder;
    private int _passportPage;
    private Action<FixtureId> _showStoryStamp;
    private FixtureId? _scrapbookFixture;
    private PassportKeepsakeKind _scrapbookKind;

    /// <summary>
    /// The supporter's passport as a document of its own: a heavy spine, the holder and attendance figures on the left page and
    /// the latest stamps, newest first, on the right. Every figure and stamp comes from <see cref="CampaignSimulator.IndividualPassport"/>;
    /// booked trips are counted only as tickets for matches still to come, never as stamps.
    /// </summary>
    private void BuildCareerPassport(PersonalCareer career, Character character, PassportView passport)
    {
        _showStoryStamp = null;
        var cover = new PanelContainer { Name = "career-passport", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var style = PaperStyle(new Color("ece4d2"), Ink, 24, 18);
        style.BorderWidthLeft = 8;
        var book = TerraceKitArt.Skin("passport", 24);
        if (book != null) book.ContentMarginTop = book.ContentMarginBottom = 18;
        TerracePresentation.UseStyle(cover, "panel", (StyleBox)book ?? style);
        _careerMode.AddChild(cover);
        var binding = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cover.AddChild(binding);
        var pages = new HBoxContainer();
        pages.AddThemeConstantOverride("separation", 26);
        binding.AddChild(pages);

        var holder = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        holder.AddThemeConstantOverride("separation", 6);
        pages.AddChild(holder);
        var identity = new HBoxContainer { Name = "passport-identity" };
        holder.AddChild(identity);
        var mount = DocumentSurface(identity, "photo_mount", new Color("ddceb2"), .48f, 9, 9);
        var print = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        mount.AddChild(print);
        AddCareerPortrait(print, character, 169);
        var file = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        identity.AddChild(file);
        CareerKicker(file, BiographyText("Supporter passport", "Паспорт болельщика"), Burgundy);
        EditorialLabel(file, PersonalCoverName(career, character), 33, Ink);
        var club = _world.Clubs[_world.PrimaryClub(character.Id)];
        var theme = TerraceDesign.ResolveClubTheme(club);
        Rule(file, theme.Palette.Deep, 4);
        var affiliation = new HBoxContainer();
        file.AddChild(affiliation);
        ClubPrint(affiliation, club, 56);
        var lines = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        affiliation.AddChild(lines);
        BoldLabel(lines, ClubTableName(club.Id), 20, Ink);
        OverviewLabel(lines, LongDate(character.BirthDate) + "   /   " + AtlasCityLabel(character.Locality ?? club.City), 17, Ink);
        var tape = new Control { CustomMinimumSize = new Vector2(0, 15), MouseFilter = MouseFilterEnum.Ignore };
        file.AddChild(tape);
        tape.Draw += () =>
        {
            var w = tape.Size.X;
            DrawClubBinding(tape, club, new Rect2(0, 0, w, 14));
            for (float x = 4; x < w; x += 9) tape.DrawCircle(new Vector2(x,2), 1, Sheet);
        };
        Rule(holder, Ink, 1);
        var figures = new GridContainer { Name = "career-passport-figures", Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        figures.AddThemeConstantOverride("h_separation", 16);
        holder.AddChild(figures);
        ConditionFigure(figures, $"{passport.Matches}", CareerUi("figure-matches"), wrap: false);
        ConditionFigure(figures, $"{passport.HomeMatches}", CareerUi("home"), wrap: false);
        ConditionFigure(figures, $"{passport.AwayMatches}", CareerUi("away"), wrap: false);
        ConditionFigure(figures, $"{passport.Grounds.Count}", CareerUi("figure-grounds"), wrap: false);

        var pocket = new VBoxContainer {Name="stamp-pocket",Visible=false};
        holder.AddChild(pocket);
        PersonalJourneyBook journeys = null;
        void Inspect(FixtureId id) => ReadStampFare(pocket,journeys ??= _simulator.PersonalJourneys(),id);
        var firsts = new List<string>();
        if (passport.FirstMatch is { } first)
            firsts.Add(BiographyText($"First stamp {LongDate(first)}", $"Первый штамп: {LongDate(first)}"));
        if (passport.FirstAwayMatch is { } firstAway)
            firsts.Add(BiographyText($"first away {LongDate(firstAway)}", $"первый выезд: {LongDate(firstAway)}"));
        if (firsts.Count > 0) OverviewLabel(holder, string.Join(" · ", firsts), 18, MutedInk);
        if (passport.Grounds.Count > 0)
            FieldLine(holder, BiographyText("Grounds visited", "Посещённые стадионы"), string.Join(", ", passport.Entries.DistinctBy(item => item.Site).Select(StampedGround)));
        if (passport.Cities.Count > 0)
            FieldLine(holder, BiographyText("Cities", "Города"), string.Join(", ", passport.Cities.Select(AtlasCityLabel)));
        if (passport.Countries.Count > 0)
            FieldLine(holder, BiographyText("Countries", "Страны"), string.Join(", ", passport.Countries.Select(PassportCountry)));
        if(career.Aims?.LastOrDefault()?.Aim==CareerAim.Grounds && _simulator.PersonalGroundCircuit() is {} circuit)
            GroundNotebook(holder,circuit);
        OriginCard(holder,career);
        var toCome = career.Trips.Count(trip => trip.Result is null);
        if (toCome > 0)
            BoldLabel(holder, BiographyText($"Tickets for matches to come: {toCome}", $"Билеты на предстоящие матчи: {toCome}"), 18, Ink)
                .Name = "career-passport-tickets";

        pages.AddChild(new ColorRect { Color = RuleInk, CustomMinimumSize = new Vector2(1, 0), MouseFilter = Control.MouseFilterEnum.Ignore });

        var stamps = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1f };
        stamps.AddThemeConstantOverride("separation", 8);
        pages.AddChild(stamps);
        CareerKicker(stamps, BiographyText("Match stamps", "Штампы о посещении"), MutedInk);
        if (passport.Entries.Count == 0)
        {
            var upcoming = _simulator.UpcomingPersonalFixtures().FirstOrDefault();
            if (upcoming != null)
            {
                var preview = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(upcoming)?.Value));
                PhotoLink(stamps, "passport-next-fixture", preview, preview==null
                    ? BiographyText("Next fixture", "Ближайший матч")
                    : BiographyText("Next fixture · illustration", "Ближайший матч · иллюстрация"),
                    MatchDate(upcoming.Date) + "   /   " + FixtureLabel(upcoming), () => OpenGroundTicket(upcoming.Id));
            }
            var leaves = new HBoxContainer { Name = "passport-blank-positions", MouseFilter = MouseFilterEnum.Ignore };
            stamps.AddChild(leaves);
            for (int i = 0; i < PassportStampLimit; i++)
            {
                var place = new Control { CustomMinimumSize = new Vector2(0, 93), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore };
                leaves.AddChild(place);
                place.Draw += () =>
                {
                    var area = new Rect2(Vector2.One*3, place.Size - Vector2.One*6);
                    if (!area.HasArea()) return;
                    foreach (var v in new[]{Vector2.Right, Vector2.Down})
                    {
                        place.DrawDashedLine(area.Position, area.Position + v * area.Size, MutedInk with { A = .52f }, 1, 5);
                        place.DrawDashedLine(area.End, area.End - v * area.Size, MutedInk with { A = .52f }, 1, 5);
                    }
                };
                place.Resized += place.QueueRedraw;
            }
            OverviewLabel(stamps, BiographyText("No stamps yet. A stamp is added when attendance at a match is recorded.",
                "Штампов пока нет. Штамп ставится, когда записано посещение матча."), 19, MutedInk);
            return;
        }

        var sheet = new HFlowContainer { Name = "career-passport-stamps", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sheet.AddThemeConstantOverride("h_separation", 10);
        sheet.AddThemeConstantOverride("v_separation", 10);
        stamps.AddChild(sheet);
        var ordered = Enumerable.Reverse(passport.Entries).ToList();
        var lastPage = (ordered.Count - 1) / PassportStampLimit;
        if (_careerPassportHolder != character.Id) _passportPage = 0;
        _careerPassportHolder = character.Id;
        _passportPage = Math.Clamp(_passportPage, 0, lastPage);

        // Index a long passport by year without creating a button for every game.
        var years = ordered.Select((e, index) => (Year: e.Date.Year, Index: index)).DistinctBy(x => x.Year).ToList();
        var navigation = new HBoxContainer { Visible = lastPage > 0 };
        stamps.AddChild(navigation);
        var film=new VBoxContainer{Name="passport-film"};
        stamps.AddChild(film);
        var prints=career.Press?.Film?.ToDictionary(p=>p.Fixture);
        Button newer = null!, older = null!;
        Label folio = null!;
        newer = RoomLink(navigation, BiographyText("Newer stamps", "Более новые"), () => Turn(-1));
        newer.Name = "career-passport-newer";
        folio = OverviewLabel(navigation, string.Empty, 17, MutedInk);
        folio.AutowrapMode = TextServer.AutowrapMode.Off;
        folio.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        older = RoomLink(navigation, BiographyText("Older stamps", "Более ранние"), () => Turn(1));
        older.Name = "career-passport-older";
        void Turn(int direction, int highlighted = -1)
        {
            _passportPage = Math.Clamp(_passportPage + direction, 0, lastPage);
            pocket.Visible=false;
            ClearChildren(sheet);
            ClearChildren(film);
            var firstIndex = _passportPage * PassportStampLimit;
            for (var index = firstIndex; index < Math.Min(ordered.Count, firstIndex + PassportStampLimit); index++)
            {
                var stamp=ordered[index];
                PassportStamp(sheet,stamp,index,highlighted:index==highlighted,inspect:career.IsPersonalMode ? Inspect : null);
                if (!career.IsPersonalMode) continue;
                var shot=prints?.GetValueOrDefault(stamp.FixtureId);
                if (shot==null && (_world.CurrentDate<stamp.Date || _world.CurrentDate.DayNumber-stamp.Date.DayNumber>2 ||
                    _simulator.FrameDisplay(stamp.FixtureId,PressLens.Panorama)==null)) continue;
                var label=shot==null ? BiographyText("Frame a display","Выбрать кадр") :
                    BiographyText("My print","Мой снимок")+"   ·   "+FrameName(shot.Print.Lens);
                RoomLink(film,$"{MatchDate(stamp.Date)}   /   {StampedGround(stamp)}   /   {label}",()=>
                {
                    SelectReporter(career);
                    _pressFixture=stamp.FixtureId;
                    ReadPaper(_journalDesk,"reporting");
                }).Name="passport-frame-"+stamp.FixtureId.Value.ToString("N");
            }
            film.Visible=film.GetChildCount()>0;
            newer.Disabled = _passportPage == 0;
            older.Disabled = _passportPage == lastPage;
            folio.Text = $"{_passportPage + 1} / {lastPage + 1}";
            if (direction > 0 && older.Disabled) newer.GrabFocus();
            if (direction < 0 && newer.Disabled) older.GrabFocus();
        }
        if (years.Count > 1 && lastPage > 0)
        {
            var year = new OptionButton { Name = "passport-year", TooltipText = BiographyText("Jump to year", "Перейти к году") };
            navigation.AddChild(year);
            year.AddItem(BiographyText("Year", "Год"));
            foreach (var group in years) year.AddItem(group.Year.ToString(UiCulture));
            year.ItemSelected += index =>
            {
                if (index == 0) return;
                _passportPage = years[(int)index - 1].Index / PassportStampLimit;
                Turn(0);
                year.Select(0);
            };
        }
        _showStoryStamp = fixture =>
        {
            var index = ordered.FindIndex(item => item.FixtureId == fixture);
            if (index < 0) return;
            _passportPage = index / PassportStampLimit;
            Turn(0, index);
            var target = sheet.GetChild<Control>(index % PassportStampLimit);
            target.FocusMode = FocusModeEnum.All;
            target.GrabFocus();
        };
        Turn(0);
        if (career.Trips.Any(t => t.Result == PersonalTripResult.Attended && t.Cost > 0))
            RoomLink(holder, BiographyText("Stubs and charity auction","Корешки билетов и благотворительные торги"),
                () => ReadPaper(_journalDesk,"ticket-box")).Name = "passport-auction";
        ContinuityCard(ordered.Count<=3 ? stamps : holder,career);
        BuildOtherClubs(stamps,career);
        if (career.IsPersonalMode)
        {
            var next = RoomLink(stamps, BiographyText("Plan my next goal","Выбрать следующую цель"), () =>
            {
                ReadPaper(_journalDesk,"career-path");
                FocusCareer("career-direction-picker");
            });
            next.Name = "passport-next-goal";
            next.TooltipText = next.AccessibilityDescription = BiographyText(
                "Review or pause a goal. Your passport and membership stay unchanged.",
                "Можно выбрать или отложить цель. Штампы и членство сохранятся.");
        }
        BuildPassportKeepsakes(binding, career, ordered);
    }

    private string KeepsakeLabel(PassportKeepsakeKind kind) => kind switch
    {
        PassportKeepsakeKind.TravelNotes => BiographyText("Route notes", "Заметки о дороге"),
        PassportKeepsakeKind.TicketCollection => BiographyText("Ticket collection", "Коллекция билетов"),
        PassportKeepsakeKind.MatchReport => BiographyText("Match report", "Репортаж о матче"),
        _ => BiographyText("Terrace memory", "Воспоминание с трибуны")
    };

    private PassportStamp PriorAwayStamp(MatchMemorySource source) =>
        _world.PassportStamps.Single(s=>s.CharacterId==_world.Career.CharacterId && s.HistoryId==source.Record);

    private string MemorySourceTitle(MatchMemorySource source)
    {
        if (source.Kind==MatchMemoryKind.ReturnVisit)
        {
            var earlier = PriorAwayStamp(source);
            return BiographyText("Back at ","Снова на ") + earlier.Ground +
                BiographyText(" · last here "," · прошлый выезд ") + MatchDate(earlier.Date);
        }
        if (source.Kind==MatchMemoryKind.Welcome)
            return BiographyText("Before kick-off · welcome desk","До матча · встреча зрителей");
        if (source.Kind==MatchMemoryKind.Interval)
        {
            var talk=_world.Career.Trips.Find(t=>t.FixtureId==source.Fixture).Interval;
            return BiographyText("Half-time · ","Перерыв · ")+CharacterName(talk.Peer);
        }
        if (source.Kind==MatchMemoryKind.Display)
        {
            var order=_world.Choreographies.First(o=>o.Outcome?.HistoryId==source.Record);
            return BiographyText("Display · ","Перформанс · ")+OrganizationName(order.OrganizationId)+
                $" · {order.Outcome.Participants}/{order.MinimumParticipants}";
        }
        var song=_world.ChantPlans.First(o=>o.Outcome?.HistoryId==source.Record);
        return BiographyText("Voices · ","Голоса · ")+OrganizationName(song.OrganizationId)+
            $" · {song.Outcome.Voices.Count}/{song.RequiredVoices}";
    }

    private void MemorySourceLine(VBoxContainer paper, MatchMemorySource source, string scope, bool original)
    {
        var title=MemorySourceTitle(source);
        var line=OverviewLabel(paper,BiographyText("Match record · ","По протоколу · ")+title,18,Burgundy);
        line.Name=scope+"-fact";
        line.SetMeta("source",source.Record.Value.ToString());
        line.SetMeta("stamp",source.Stamp.Value.ToString());
        line.SetMeta("score",source.Score.Value.ToString());
        if (source.Kind==MatchMemoryKind.ReturnVisit)
        {
            var prior = PriorAwayStamp(source);
            var pair = new HFlowContainer();
            paper.AddChild(pair);
            void Ticket(string name, string label, FixtureId target) =>
                SeasonLink(pair, label, scope+name, () =>
                {
                    ReadPaper(_journalDesk,"travel-book");
                    _showStoryStamp?.Invoke(target);
                });
            Ticket("-previous",BiographyText("Earlier stamp","Прошлый штамп"),prior.FixtureId);
            Ticket("-current",BiographyText("Return stamp","Штамп этого выезда"),source.Fixture);
        }
        else if (source.Kind is MatchMemoryKind.Interval or MatchMemoryKind.Welcome)
            RoomLink(paper,BiographyText("Open the original entry","К исходной записи"),
                ()=>OpenLifeSource(source.Record,StoryKind.Matches)).Name=scope+"-source";
        else if (original)
        {
            var ticket=_world.Career.Trips.Find(t=>t.FixtureId==source.Fixture);
            if (ticket!=null) AddPersonalStandLink(paper,_world.Career,ticket,_world.Fixtures.First(f=>f.Id==source.Fixture));
        }
        CareerKicker(paper,BiographyText("My private note","Моя личная заметка"),MutedInk);
    }

    private async void OpenTicketNotebook(FixtureId match,
        PassportKeepsakeKind target = PassportKeepsakeKind.TicketCollection, EventId? source = null)
    {
        if (_reading != _journalDesk || _readingKey != "travel-book") ReadPaper(_journalDesk,"travel-book");
        if (_careerMode.FindChild("passport-keepsakes",true,false) is not FoldableContainer fold) return;
        fold.Folded = false;
        // The album populates lazily when the container reveals its body.
        // Leave focus alone if the reader has already turned the page.
        var tree=GetTree();
        for (int frame=0;frame<2;frame++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(fold) || !fold.IsVisibleInTree() || fold.Folded) return;
        }
        if (fold.FindChild("passport-scrapbook-caption",true,false) is not LineEdit caption ||
            fold.FindChild("passport-scrapbook-fixture",true,false) is not OptionButton fixture ||
            fold.FindChild("passport-scrapbook-kind",true,false) is not OptionButton kind) return;
        // Never reassign a partly written caption to another trip or kind.
        if (caption.Text.Length>0)
        {
            _statusLabel.Text = BiographyText("Finish the open note before changing tickets.",
                "Сначала закончите открытую запись.");
            FocusCareer(caption.IsVisibleInTree() ? caption.Name.ToString() : fixture.Name.ToString());
            return;
        }
        for (int i=0;i<fixture.ItemCount;i++)
        {
            if (fixture.GetItemMetadata(i).AsString()!=match.Value.ToString()) continue;
            fixture.Select(i);
            fixture.EmitSignal(OptionButton.SignalName.ItemSelected,i);
            var position=Array.IndexOf(Enum.GetValues<PassportKeepsakeKind>(),target);
            kind.Select(position);
            kind.EmitSignal(OptionButton.SignalName.ItemSelected,position);
            if (target == PassportKeepsakeKind.MatchMemory &&
                fold.FindChild("passport-moment",true,false) is OptionButton facts && facts.Visible)
            {
                facts.Select(0);
                if (source is { } record && facts.HasMeta("sources"))
                {
                    var records = facts.GetMeta("sources").AsStringArray();
                    var row = Array.IndexOf(records,record.Value.ToString());
                    if (row >= 0) facts.Select(row + 1);
                }
            }
            caption.GrabFocus();
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (IsInstanceValid(caption) && caption.IsVisibleInTree() && caption.HasFocus())
            {
                var submit=fold.FindChild("passport-scrapbook-file",true,false) as Control;
                _campaignScroll.EnsureControlVisible(submit ?? caption);
            }
            return;
        }
    }

    private void BuildPassportKeepsakes(VBoxContainer stamps, PersonalCareer career, IReadOnlyList<PassportEntry> entries)
    {
        var fold = new FoldableContainer { Name = "passport-keepsakes", Title = BiographyText("Personal scrapbooks", "Личные альбомы"), Folded = true };
        stamps.AddChild(fold);
        var contents = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fold.AddChild(contents);
        // Long careers can have several hundred entries. Populate the closed album on first use.
        contents.VisibilityChanged += () =>
        {
            if (contents.IsVisibleInTree() && !fold.Folded && contents.GetChildCount() == 0)
                FillPassportKeepsakes(contents, career, entries);
        };
    }

    private void FillPassportKeepsakes(VBoxContainer contents, PersonalCareer career, IReadOnlyList<PassportEntry> entries)
    {
        var fixture = new OptionButton { FitToLongestItem = false, Name = "passport-scrapbook-fixture" };
        foreach (var entry in entries)
        {
            fixture.AddItem($"{OverviewDate(entry.Date)} · {StampedGround(entry)}");
            fixture.SetItemMetadata(fixture.ItemCount-1,entry.FixtureId.Value.ToString());
        }
        contents.AddChild(fixture);
        var matchIndex = entries.ToList().FindIndex(entry => entry.FixtureId == _scrapbookFixture);
        fixture.Select(Math.Max(0, matchIndex));
        var kind = new OptionButton { Name = "passport-scrapbook-kind", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var kinds = Enum.GetValues<PassportKeepsakeKind>();
        foreach (var option in kinds) kind.AddItem(KeepsakeLabel(option));
        contents.AddChild(kind);
        kind.Select(Array.IndexOf(kinds, _scrapbookKind));
        var moment=StudyOptions(contents,"passport-moment",BiographyText("Link a match record","Привязать событие матча"));
        FixtureId? listed=null;
        IReadOnlyList<MatchMemorySource> choices=Array.Empty<MatchMemorySource>();
        var caption = new LineEdit { Name = "passport-scrapbook-caption", MaxLength = PassportKeepsake.MaximumCaptionLength,
            PlaceholderText = BiographyText("Your note from the match", "Ваша заметка о матче") };
        contents.AddChild(caption);
        var action = AddButton(contents, BiographyText("File in the passport · 1 hour", "Вклеить в паспорт · 1 час"), () => RunCareerAction(() =>
        {
            var anchor = moment.Visible && moment.Selected>0 ? choices[moment.Selected-1] : null;
            _simulator.FilePassportKeepsake(entries[fixture.Selected].FixtureId,kinds[kind.Selected],caption.Text,anchor);
            return BiographyText("Filed in the passport.", "Запись добавлена в паспорт.");
        }));
        action.Name = "passport-scrapbook-file";
        var saved = Panel(contents, PaperStyle(new Color("dbd5c1"), Ink, 16, 10), 1f);
        var slip = (Control)saved.GetParent();
        slip.Name = "passport-keepsake-record";
        contents.MoveChild(slip, 0);
        void Refresh()
        {
            var selected = entries[fixture.Selected];
            var note = (career.Keepsakes ?? []).FirstOrDefault(item => item.FixtureId == selected.FixtureId && item.Kind == kinds[kind.Selected]);
            ClearChildren(saved);
            slip.Visible = note is not null;
            bool linkable=note==null && kinds[kind.Selected]==PassportKeepsakeKind.MatchMemory;
            if (linkable && selected.FixtureId!=listed)
            {
                listed=selected.FixtureId;
                choices=MatchMemorySource.Available(_world,career.CharacterId,selected.FixtureId);
                moment.SetMeta("sources", choices.Select(c => c.Record.Value.ToString()).ToArray());
                moment.Clear();
                moment.AddItem(BiographyText("Just my note","Только моя заметка"));
                foreach (var fact in choices)
                {
                    moment.AddItem(MemorySourceTitle(fact));
                    moment.SetItemMetadata(moment.ItemCount-1,fact.Kind.ToString());
                }
                moment.Select(0);
            }
            moment.Visible=linkable && choices.Count>0;
            if (!linkable && moment.ItemCount>0) moment.Select(0);
            if (note is not null)
            {
                BoldLabel(saved, KeepsakeLabel(note.Kind) + "     " + LongDate(selected.Date), 17, Burgundy);
                var actual = _world.Fixtures.FirstOrDefault(item => item.Id == selected.FixtureId);
                var match = actual is null ? selected.Match : FixtureLabel(actual);
                EditorialLabel(saved, match + (selected.Score is { } score ? "   " + score : ""), 30, Ink);
                OverviewLabel(saved, $"{StampedGround(selected)} · {AtlasCityLabel(selected.City)}", 17, Ink);
                Rule(saved, RuleInk, 1);
                if (note.Source is { } fact) MemorySourceLine(saved,fact,"passport-memory",true);
                EditorialLabel(saved, note.Caption, 23, Ink);
                if(career.WitnessPages?.Find(w=>w.Page==note.HistoryId) is { } source)
                    RoomLink(saved,PageTitle(source.Joint)+" · "+CharacterName(source.Reader),
                        ()=>OpenLifeSource(source.Entry(career,note.Caption).Id,StoryKind.Matches)).Name="passport-witness";
                OverviewLabel(saved, BiographyText("Filed ", "Внесено ") + LongDate(note.FiledOn), 16, MutedInk);
            }
            caption.Visible = note is null;
            action.Visible = note is null;
            var reason = string.IsNullOrWhiteSpace(caption.Text) ? BiographyText("Add a note first.", "Сначала добавьте заметку.")
                : _simulator.PersonalFreeHours(_world.CurrentDate) < 1 ? BiographyText("One free hour is needed.", "Требуется один свободный час.") : null;
            SetAvailability(action, reason);
        }
        // The text belongs to this visit and this kind. Changing an option
        // with a draft must not silently file it against another ticket.
        int ticketRow = fixture.Selected, kindRow = kind.Selected;
        bool HoldDraft(OptionButton list, int previous)
        {
            if (caption.Text.Length == 0 || list.Selected == previous) return false;
            list.Select(previous);
            _statusLabel.Text = BiographyText("File or clear this note before changing its match or type.",
                "Вклейте запись или очистите текст, прежде чем менять матч или вид заметки.");
            caption.GrabFocus();
            return true;
        }
        fixture.ItemSelected += index =>
        {
            if (HoldDraft(fixture,ticketRow)) return;
            ticketRow = (int)index;
            _scrapbookFixture = entries[ticketRow].FixtureId;
            Refresh();
        };
        kind.ItemSelected += index =>
        {
            if (HoldDraft(kind,kindRow)) return;
            kindRow = (int)index;
            _scrapbookKind = kinds[kindRow];
            Refresh();
        };
        caption.TextChanged += _ => Refresh();
        Refresh();
    }

    private void ReadStampFare(VBoxContainer pocket, PersonalJourneyBook book, FixtureId id)
    {
        if (!_world.Career.IsPersonalMode || book?.Stamps.GetValueOrDefault(id) is not { } entry) return;
        ClearChildren(pocket);
        pocket.Visible=true;
        var stamp=entry.Stamp;
        string T(string en,string ru)=>BiographyText(en,ru);
        var face = DocumentSurface(pocket,"receipt",Sheet,1,13,9);
        var head = Columns(face,8);
        var date = BoldLabel(head,MatchDate(stamp.Date)+"   /   "+stamp.Ground,19,Burgundy);
        date.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        var back=RoomLink(head,T("Back to stamp","К штампу"),()=>
        {
            pocket.Visible=false;
            _showStoryStamp?.Invoke(id);
        });
        back.Name="stamp-return";
        var line = OverviewLabel(face,T($"Away journeys {book.AwayJourneys} · away matches {book.AwayMatches}",
            $"Выездов {book.AwayJourneys} · матчей в гостях {book.AwayMatches}"),17,Ink);
        line.Name="stamp-route";
        line.SetMeta("source",stamp.HistoryId.Value.ToString());
        line.SetMeta("fixture",id.Value.ToString());
        line.SetMeta("journeys",book.AwayJourneys);
        line.SetMeta("matches",book.AwayMatches);
        var debits=book.DistinctReceipts.Count();
        line.SetMeta("debits",debits);
        if (debits>0)
            line.Text+=T($" · linked payments {debits}",$" · связанных платежей {debits}");
        if (entry.EarlierVisit is { } prior)
        {
            var row = new HFlowContainer();
            face.AddChild(row);
            SeasonLink(row,T("Last here · ","Прошлый выезд сюда · ")+MatchDate(prior.Date),"stamp-prior",()=>
            {
                pocket.Visible=false;
                _showStoryStamp?.Invoke(prior.FixtureId);
            }).SetMeta("source",prior.HistoryId.Value.ToString());
            var page=_world.Career.Keepsakes?.Find(k=>k.FixtureId==id && k.Kind==PassportKeepsakeKind.MatchMemory);
            if (page == null)
                SeasonLink(row,T("Write about coming back · 1h","Записать о возвращении · 1 ч"),"stamp-recall",
                    ()=>OpenTicketNotebook(id,PassportKeepsakeKind.MatchMemory,prior.HistoryId));
            else if (page.Source?.Kind==MatchMemoryKind.ReturnVisit)
                SeasonLink(row,T("My return note","Запись о возвращении"),"stamp-read-note",
                    ()=>OpenLifeSource(page.HistoryId,StoryKind.Matches));
        }
        if (entry.LinkedVisit is { } linked)
        {
            var other=book.Stamps[linked].Stamp;
            var caption=T("Same journey","Тот же выезд")+"   /   "+MatchDate(other.Date)+"   /   "+other.Ground;
            SeasonLink(face,caption,"stamp-journey-other",()=>_showStoryStamp?.Invoke(linked));
        }
        if (stamp.OrganizationId!=null)
            OverviewLabel(face,entry.AlsoBooked ?
                T("Entered with the group. A separate personal booking is on file. One visit.",
                    "Вход с группой. Личная бронь оплачена отдельно. Засчитан один визит.") :
                T("Entered with the group. Its costs are kept in the group accounts.",
                    "Вход с группой. Расходы группы учтены в её кассе."),17,Ink).Name="stamp-party";
        foreach (var receipt in entry.Receipts)
        {
            var title = receipt.Kind switch
            {
                StampCharge.SeasonBook => T("Season book · original purchase","Абонемент · покупка целиком"),
                StampCharge.Shuttle => T("Shuttle","Автобус до стадиона"),
                StampCharge.ExtraNight => T("Extra night","Дополнительная ночь"),
                _ => T("Personal booking","Личная бронь")
            };
            var source=SeasonLink(face,$"{MatchDate(receipt.PaidOn)}   /   {title}   −{Money(receipt.Amount)}",
                "stamp-debit-"+receipt.Kind,()=>
                {
                    ReadPaper(_journalDesk,"personal-money");
                    _showStoryPayment?.Invoke(receipt.Id);
                });
            source.SetMeta("transaction_id",receipt.Id.ToString());
        }
        if (entry.Receipts.Any(r=>r.Kind==StampCharge.SeasonBook))
            OverviewLabel(face,T("Covered by the book. No new gate charge.",
                "Вход по абонементу. Второго списания за вход нет."),17,MutedInk).Name="stamp-prepaid";
        if (entry.MissingReceipt)
            OverviewLabel(face,T("Original payment unavailable. Amount unknown.",
                "Исходный платёж не найден. Сумма неизвестна."),17,Burgundy).Name="stamp-missing";
        if (book.WithoutCountry>0)
            OverviewLabel(face,T($"Stamps without a country · {book.WithoutCountry}. Country list incomplete.",
                $"Без страны · {book.WithoutCountry}. Список стран неполный."),17,MutedInk).Name="stamp-unplaced";
        Callable.From(()=>
        {
            if (!IsInstanceValid(back) || !back.IsVisibleInTree()) return;
            back.GrabFocus();
            _campaignScroll.EnsureControlVisible(face);
        }).CallDeferred();
    }

    /// <summary>One stamp: date and side in stamp violet, the match, the ground and city, and with whom the supporter went.</summary>
    private void PassportStamp(HFlowContainer sheet, PassportEntry entry, int index, string scope = "career", bool highlighted = false, Action<FixtureId> inspect = null)
    {
        var stamp = new PanelContainer { Name = $"{scope}-passport-stamp-{index}", CustomMinimumSize = new Vector2(250, 0) };
        var border = new StyleBoxFlat
        {
            DrawCenter = false, BorderColor = StampViolet,
            ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8
        };
        stamp.SetMeta("fixture_id", entry.FixtureId.Value.ToString());
        if (highlighted)
        {
            border.DrawCenter = true;
            border.BgColor = new Color("fff3cd");
        }
        border.SetBorderWidthAll(highlighted ? 4 : 2);
        border.SetCornerRadiusAll(entry.Venue == MatchdayVenue.Away ? 15 : 2);
        if (entry.Venue == MatchdayVenue.Away) border.BorderWidthLeft = 7;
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
        OverviewLabel(body, $"{StampedGround(entry)}, {AtlasCityLabel(entry.City)}" + (entry.Country is { } country ? " · " + PassportCountry(country) : string.Empty),
            17, MutedInk);
        var company = entry.OrganizationId is null
            ? BiographyText("Independently", "Самостоятельно")
            : BiographyText($"With {entry.With}", $"С группой «{OrganizationName(entry.OrganizationId.Value)}»");
        if (entry.OrganizationId is not null && entry.Party > 1)
            company += BiographyText($" · {entry.Party} members", $" · {entry.Party} чел.");
        if(scope=="career" && entry.OrganizationId==null && _world.Career is {IsPersonalMode:true} buyer &&
            buyer.Trips.Find(t=>t.FixtureId==entry.FixtureId) is {Result:PersonalTripResult.Attended} trip &&
            SectionSwap.Active(trip))
            company+=" · "+HomeEndName(trip.Place!.Section)+" / "+trip.Place.Number;
        OverviewLabel(body, company, 17, MutedInk);
        if (inspect!=null)
            SeasonLink(body,BiographyText("Entry and fare","Проезд и вход"),
                $"stamp-read-{entry.FixtureId.Value:N}",()=>inspect(entry.FixtureId));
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
            RecordLine(body, OrganizationName(group.Id), role, Ink, gutter: gutter);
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
            var count = 1 + (career.Duties?.Count ?? 0) + (career.Keepsakes?.Count ?? 0) + career.Activities.Count + career.Commitments.Count
                + career.Trips.Count + career.Trips.Count(trip => trip.OutcomeId.HasValue)
                + (career.Press?.Reports.Sum(r => r.RecordIds().Count()) ?? 0)
                + (career.Press?.Publication?.Count ?? 0);
            var visible = _simulator.PersonalHistory(id);

            var completed = 0;
            Button more = null!;
            more = RoomLink(body, BiographyText("Read earlier entries", "Читать более ранние записи"), AppendEntries);
            more.Name = "career-biography-older";
            void AppendEntries()
            {
                foreach (var record in visible.Skip(completed).Take(CareerBiographyRecordLimit))
                {
                    RecordLine(events, LongDate(record.Date),
                        $"{BiographyRecordText(record, career)} ({BiographyProvenance(record.Provenance)})", Ink, gutter: gutter);
                    completed++;
                }
                more.Visible = completed < visible.Count;
            }
            AppendEntries();
            if (count > visible.Count)
                OverviewLabel(body, BiographyText("Some entries are unavailable in this profile.",
                    "Часть записей недоступна в этой биографии."), 17, MutedInk);
        };
    }

    /// <summary>A fold on paper: underlined when closed; marked by a bar at the left edge, not only by colour, when open.</summary>
    private static void StyleBiographyToggle(Button toggle)
    {
        toggle.Alignment = HorizontalAlignment.Left;
        toggle.CustomMinimumSize = new Vector2(0, 42);
        toggle.AddThemeFontSizeOverride("font_size", 20);
    }

    private string BiographyRecordText(HistoricalEvent record, PersonalCareer career)
    {
        if (record.Type == StandBallot.Record && career.StandBallots?.Find(b => b.Evidence().Id == record.Id) is { } ballot)
            return OrganizationName(ballot.Group) + " · " + StandSignature(ballot);
        if (record.Type==ScarfMend.Receipt &&
            career.Trips.Find(t=>t.Scarf?.Repair!=null && record.RelatedEntityIds.Contains(t.Id.Value))?.Scarf is { } fixedScarf)
            return MendReceipt(fixedScarf.Item,fixedScarf.Repair);
        if (record.Type is ScarfTrip.Signup or ScarfTrip.Settlement &&
            career.Trips.Find(t=>t.Scarf!=null && record.RelatedEntityIds.Contains(t.Id.Value))?.Scarf is { } cloth)
            return ScarfReceipt(record.Type==ScarfTrip.Signup ? cloth with { End=null } : cloth);
        if (record.Type is IntervalMeeting.Invitation or IntervalMeeting.Settlement &&
            career.Trips.Find(t => t.Interval != null && record.RelatedEntityIds.Contains(t.Id.Value))?.Interval is { } meeting)
            return (record.Type == IntervalMeeting.Invitation ? BiographyText("Meet at half-time","Встреча в перерыве")
                : IntervalText(meeting.End!.Result))+" · "+CharacterName(meeting.Peer);
        if (record.Type==VoiceChoice.Listening) return BiographyText("Listen from the stand","Слушать с трибуны");
        if (record.Type==VoiceChoice.Joining) return BiographyText("Rejoin the chorus","Вернуться в хор");
        if (record.Type is WelcomeShift.Signup or WelcomeShift.Settlement &&
            career.Trips.Find(t => t.Welcome != null && record.RelatedEntityIds.Contains(t.Id.Value))?.Welcome is { } welcome)
            return WelcomeText(record.Type == WelcomeShift.Signup ? null : welcome.End?.Result);
        if (record.Type==SeasonNote.Evidence) return SeasonEntry(record.Id);
        if (LifeChapter.IsRecord(record.Type)) return ChapterText(record.Type);
        if (record.Type==GuestRegistration.Evidence)
            return BiographyText("Russia 2026 · visiting supporter registration","Россия 2026 · карта болельщика");
        if (record.Type is GuestTicket.Ordered or GuestTicket.Resolved &&
            career.GuestTickets?.Find(g=>g.Record==record.Id || g.Result?.Record==record.Id) is {} guest)
            return GuestHeading(guest,record.Type==GuestTicket.Resolved);
        if (record.Type is SectionPass.Ordered or SectionPass.Played &&
            career.SectionPasses?.Find(p=>p.Receipt==record.Id || p.Result?.Record==record.Id) is { } ticket)
            return SectionHeading(ticket,record.Id);
        if (record.Type == SectionExchange.Evidence &&
            career.SectionFriends?.Find(e=>e.Receipt==record.Id) is { } contact)
            return ExchangeHeading(contact);
        if (record.Type==ProgrammeMove.Evidence && career.Programmes?.Find(p=>p.Record==record.Id) is { } programme)
            return ProgrammeHeading(programme);
        if (record.Type == TicketGift.Given && career.TicketGifts?.Find(g => g.Receipt == record.Id) is { } gift)
            return GiftHeading(gift);
        if (record.Type==HouseholdMove.Evidence && career.Moves?.Find(m=>m.Record==record.Id) is { } move)
            return MoveTitle(move);
        if (record.Type==ReaderResponse.Evidence && career.Responses?.Find(r=>r.Record==record.Id) is { } line)
            return ResponseTitle(line);
        if (record.Type==NationalFollowing.Evidence && career.National is { } national) return NationalTitle(national);
        if (PortLoyalty.Private(record.Type) && career.Port is { } loyalty)
            return PortDecisionTitle(loyalty,record.Id);
        if (record.Type==ClubContinuity.Evidence && career.Continuity is { } choice)
            return ContinuityTitle(choice);
        if (record.Type == ClubOrigin.Evidence && career.Origin is { } start)
            return ClubTableName(start.Primary)+" · "+ClubReasonText(start.Reason);
        if (record.Type is ClubLetter.Posted or ClubLetter.Answered &&
            career.ClubLetters?.Find(m=>m.Record==record.Id || m.Cutting?.Record==record.Id) is {} mail)
            return LetterByline(mail,mail.Record!=record.Id);
        if (record.Type == ClubConversation.Evidence && career.Conversations?.Find(e => e.Record == record.Id) is { } talk)
            return ConversationTitle(talk);
        if (record.Type == ClubFollowing.Evidence && career.OtherClubs?.Find(e => e.Record == record.Id) is { } side)
            return OtherClubTitle(side);
        if (record.Type is SupporterTrust.PrivatePledge or SupporterTrust.PrivateRefund)
            return TrustTitle(record.Type == SupporterTrust.PrivateRefund);
        if (record.Type==ShirtTransfer.Evidence &&
            career.ShirtTransfers?.Find(t=>t.Receipt==record.Id) is { } transfer) return SaleTitle(transfer);
        if (record.Type is ShirtSlip.Checked or ShirtSlip.Bought &&
            career.ShirtSlips?.Find(s => s.Record == record.Id) is { } slip) return ShirtHeadline(slip);
        if (StubAuction.Private(record.Type)) return StubHeadline(career,record.Id);
        if (record.Type == KitReport.Evidence &&
            career.KitReports?.Find(r => r.Record == record.Id) is { } kit) return KitHeadline(kit);
        if (record.Type == SportingMemory.Evidence &&
            career.SportingMemories?.Find(m => m.Entry(career).Id == record.Id) is { } favourite)
            return SportingEntry(favourite);
        if (record.Type == SymbolChoice.Evidence &&
            career.SymbolChoices?.Find(n => n.Entry(career).Id == record.Id) is { } note)
            return PrivateSymbolReceipt(note);
        if (record.Type == SelfRecord.Evidence &&
            career.Descriptions?.Find(n => n.Entry(career).Id == record.Id) is { } statement)
            return SelfSummary(statement);
        if (record.Type==CareerPortrait.Evidence &&
            career.Portraits?.Find(p=>p.Entry(career).Id==record.Id) is { } saved)
            return PortraitCaption(saved.Number);
        if (record.Type == Nameplate.Evidence &&
            career.Names?.Find(n => n.Entry(career).Id == record.Id) is { } card)
            return SignatureText(card);
        if (record.Type == "CareerCommitment" && career.CityVisits?.Find(v => v.Meeting == record.Id) is { } visit)
            return VisitTitle(visit);
        if (record.Type == IndependentPublication.RecordType && career.Press?.Publication?.Find(e => e.Id == record.Id) is { } sale)
            return (sale.Trade is { } business ? TradeName(business.Plan.Line) + " · " : "") + PrintReceipt(sale);
        if (PressBook.IsRecord(record.Type) && career.Press?.Reports.Find(r => r.RecordIds().Contains(record.Id)) is { } report)
            return PressAction(record.Type) + " · " + PaperName(report.Desk) + " · " + report.Match;
        if (career.AwayDays?.FirstOrDefault(d => d.Decision == record.Id || d.Outcome == record.Id) is { } away)
            return AwayDayLabel(away.Choice, away.Outcome == record.Id ? away.Result : null);
        if (record.Type==StandRelief.Helped && _world.StandBreaks.FirstOrDefault(b=>b.Cover?.Proof==record.Id) is { } duty)
            return DutyText(duty,record.Type);
        if (record.Type==OfficePreference.Evidence && career.OfficeChoices?.Find(r=>r.Entry(career).Id==record.Id) is { } answer)
            return OfficeReplyCaption(answer);
        if(record.Type==LeavingContact.Evidence && career.Farewells?.Find(f=>f.Entry(career).Id==record.Id) is { } farewell)
            return LeavingTitle(farewell);
        if (record.Type==WitnessPage.Evidence)
            return PageTitle(record.Description=="Together")+" · "+CharacterName(new CharacterId(record.RelatedEntityIds.ElementAt(1)));
        if (record.Type==ContactRepair.Evidence)
            return RepairTitle(new CharacterId(record.RelatedEntityIds.ElementAt(1)));
        if (record.Type==PromisedAccount.Evidence)
            return LetterStatus(record.Description)+" · "+CharacterName(new CharacterId(record.RelatedEntityIds.ElementAt(1)));
        if (record.Type==ParcelNotice.Evidence && career.ParcelLoss is { } notice)
            return BiographyText("Parcel shifts stopped","Отмена смен в пункте выдачи")+" · "+LongDate(notice.Closed);
        if (record.Type==CivilPosting.Evidence && career.Postings?.Find(p=>p.Entry(career).Id==record.Id) is { } post)
            return PostingCaption(post);
        if (record.Type == "PersonalShiftChanged" && career.WorkChanges?.FirstOrDefault(change => change.RecordId == record.Id) is { } shift)
            return $"{CareerUi("work")} · {CareerUi($"job-{shift.Before}")} → {CareerUi($"job-{shift.After}")}";
        if (career.Duties?.FirstOrDefault(duty => duty.Record == record.Id) is { } assignment)
            return DutyLabel(assignment.Kind) + " · " + OrganizationName(assignment.Group);
        if (record.Type == FanzineCatalog.DistributionHistory &&
            _world.FanzineIssues.Find(i => i.Id.Value == record.RelatedEntityIds.FirstOrDefault()) is { } delivered)
            return $"«{delivered.Title}»   /   {ReadershipText(delivered)}";
        if (record.Type == FanzineCatalog.HistoryType &&
            _world.FanzineIssues.FirstOrDefault(item => item.HistoryId == record.Id && item.EditorId == career.CharacterId) is { } issue)
            return BiographyText($"Edited {issue.Title}, {issue.Copies} copies.", $"Подготовлен номер «{issue.Title}», тираж {issue.Copies} экз.");
        if (record.Type == "BannerCreated" && _world.Banners.FirstOrDefault(item => item.CreationHistoryId == record.Id) is { } banner)
            return BiographyText($"Made the banner {banner.Name}.", $"Изготовлен баннер «{banner.Name}».");
        if (record.Type == "CommunityEventResolved" && _world.CommunityEvents.FirstOrDefault(item => item.Outcome?.HistoryId == record.Id) is { } community)
            return BiographyText($"Took part in {community.Name} at {community.Venue}.", $"Участие в событии «{community.Name}», {community.Venue}.");
        if (career.Keepsakes?.FirstOrDefault(item => item.HistoryId == record.Id) is { } keepsake)
            return KeepsakeLabel(keepsake.Kind) + " · " + keepsake.Caption;
        if (record.Type == RoomLease.Evidence && career.Leases?.Find(l => l.Record == record.Id) is { } lease)
            return LeaseName(lease.Kind) + $" · {MatchDate(lease.First)} — {MatchDate(lease.End.AddDays(-1))}";
        if (record.Type == CareerAimEntry.Evidence && career.Aims?.Find(a => a.Record == record.Id) is { } aim)
            return BiographyText("My plan · ","Мой план · ") + AimTitle(aim.Aim);
        if (record.Type == PersonalCareer.CoverStarted)
            return BiographyText("Four weeks without help at home. Outside help is now due on the first Monday of an unattended month.",
                "Четыре недели без помощи дома. С этого дня в первый понедельник после такого перерыва нужна помощь по хозяйству.");
        if (record.Id == career.StartedId)
            return BiographyText("Personal career opened", "Личная карьера началась") + " · " + OpeningTitle(career.Opening ?? CareerOpening.Regular);
        if (career.Activities.FirstOrDefault(item => item.RecordId == record.Id) is { } activity)
            return $"{CareerUi($"activity-{activity.Kind}")} · {CareerUi("hours-short", activity.Hours)}";
        if (career.Commitments.FirstOrDefault(item => item.RecordId == record.Id) is { } commitment)
            return CareerRecordText(commitment, career.CharacterId, record.Description);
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
