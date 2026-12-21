using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string ArtStatus(ArtCommission job) => job.Closure?.Result switch
    {
        ArtResult.Accepted => BiographyText("Accepted","Принят"),
        ArtResult.Rejected => BiographyText("Rejected","Отклонён"),
        ArtResult.Late => BiographyText("Deadline missed","Срок пропущен"),
        ArtResult.ClientCancelled => BiographyText("Client cancelled","Заказчик отменил"),
        ArtResult.Withdrawn => BiographyText("Artist withdrew","Автор отозвал работу"),
        _ when job.Reserve == null => BiographyText("Declined","Отказ от заказа"),
        _ when job.Studies.Count > 0 => BiographyText("Changes requested","Нужны правки"),
        _ => BiographyText("In progress","В работе")
    };

    private string ArtFeedback(ArtVerdict verdict) => verdict switch
    {
        ArtVerdict.Width => BiographyText("Match the width in the brief.","Нужна ширина из задания."),
        ArtVerdict.Contrast => BiographyText("Use a light emblem on dark, or dark on light.","Нужен светлый знак на тёмном фоне или наоборот."),
        ArtVerdict.Materials => BiographyText("Use a cheaper cut or material.","Упростите фигуру или возьмите материал дешевле."),
        ArtVerdict.Repeat => BiographyText("Use a different pattern from your last commission here.","Измените рисунок с вашего прошлого заказа для этой группы."),
        ArtVerdict.Centre => BiographyText("Place the emblem in the centre.","Разместите знак по центру."),
        ArtVerdict.Monochrome => BiographyText("The publisher needs a black emblem on white.","Издателю нужен чёрный знак на белом фоне."),
        ArtVerdict.Motif => BiographyText("Use the motif you promised.","Верните фигуру из своего предложения."),
        ArtVerdict.Crew => BiographyText("Too few holders for this cut.","Для такой фигуры мало держателей."),
        _ => BiographyText("Meets the brief.","Соответствует заданию.")
    };

    private string ArtPayer(ArtBrief brief)
    {
        if (brief.Patron is { } patron)
        {
            if (brief.Issuer == ArtIssuer.Club)
                return BiographyText("Club · ", "Клуб · ") + _world.Clubs[new ClubId(patron)].Name;
            if (brief.Issuer == ArtIssuer.Publisher)
                return BiographyText("Publisher · ", "Издатель · ") + _world.Cities[new CityId(patron)].Name;
        }
        return OrganizationName(brief.Client);
    }

    private void BuildArtistLink(Container owner, PersonalCareer career)
    {
        var title = BiographyText("Design commissions","Заказы на эскизы");
        if (career.CurrentCommission is { } current) title += "   /   "+OverviewDate(current.Terms.Deadline);
        RoomLink(owner,title,() => OpenArtistBook()).Name = "art-open";
    }

    private void OpenArtistBook(EventId? source = null)
    {
        if (_world.Career is not { IsPersonalMode:true } career) return;
        string T(string en,string ru) => BiographyText(en,ru);
        bool changed = false;
        var window = new Window { Name="art-desk", Title=T("Design commissions","Заказы на эскизы"),Theme=_campaignFrame,
            Transient=true,Exclusive=true,Borderless=true,Visible=false };
        AddChild(window);
        void Close()
        {
            window.Hide();
            window.Name = "closing-art-"+window.GetInstanceId();
            window.QueueFree();
            if (changed) RefreshAll();
            FocusCareer("art-open");
        }
        window.CloseRequested += Close;
        var board = new PanelContainer();
        window.AddChild(board);
        board.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(board,"panel",TerraceDesign.FlatStyle(TerraceDesign.Panel,TerraceDesign.Rule,23,18));
        var page = ColumnBody(board);
        page.AddThemeConstantOverride("separation",15);
        Button Key(Container where,string id,string text)
        {
            var button = AddButton(where,text,() => {});
            button.Name = "art-"+id;
            button.CustomMinimumSize = new Vector2(110,46);
            button.AddThemeFontSizeOverride("font_size",19);
            return button;
        }
        OptionButton Choose(Container where,string id,string label,IEnumerable<string> options)
        {
            var select = StudyOptions(where,"art-"+id,label,options.ToArray());
            select.ClipText = true;
            return select;
        }
        var top = Columns(page,12);
        var title = BoldLabel(top,"",29,TerraceDesign.Text);
        title.AddThemeFontOverride("font",_displayFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var portfolio = Key(top,"portfolio",T("Portfolio","Портфолио"));
        var home = Key(top,"home",T("Current work","К заказам"));
        var close = Key(top,"close",T("Diary","В дневник"));
        close.Pressed += Close;
        var spread = Columns(page,19);
        spread.SizeFlagsVertical = SizeFlags.ExpandFill;
        var left = ColumnBody(spread,1.15f);
        left.AddThemeConstantOverride("separation",13);
        var paper = Panel(spread,PaperStyle(Sheet,RuleInk,24,20),1);
        paper.AddThemeConstantOverride("separation",11);
        var fixtureLine = BoldLabel(left,"",21,TerraceDesign.Text);
        fixtureLine.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var stage = new StandSectionProof { Name = "art-sector",Palette=CultureCellColour,PrintFont=_displayFont,
            EndName=SectorShortName(StandDesignCatalog.FindSector(StandSurface.LowerId)),
            MouseFilter=MouseFilterEnum.Ignore,CustomMinimumSize=new Vector2(0,320),SizeFlagsVertical=SizeFlags.ExpandFill };
        left.AddChild(stage);
        var camera = Columns(left,8);
        var rehearsal = BoldLabel(camera,T("REHEARSAL","РЕПЕТИЦИЯ"),19,TerraceDesign.Focus);
        rehearsal.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        rehearsal.VerticalAlignment = VerticalAlignment.Center;
        AddStandCamera(camera,stage);
        var centre = new CenterContainer();
        left.AddChild(centre);
        var grid = new GridContainer { Name="art-proof" };
        centre.AddChild(grid);
        var artist = OverviewLabel(left,"",19,TerraceDesign.Text);
        artist.Name = "art-credits";
        var heading = BoldLabel(paper,"",27,Burgundy);
        heading.AddThemeFontOverride("font",_displayFont);
        var catalog = Choose(paper,"catalog",T("Commission history","История заказов"),[]);
        var rounds = Choose(paper,"round",T("Submitted proof","Сданная версия"),[]);
        string Motif(ArtMotif m) => m switch
        {
            ArtMotif.Block => T("Block","Блок"), ArtMotif.Band => T("Band","Полоса"),
            ArtMotif.Checks => T("Checks","Шашки"), _ => T("Wedge","Клин")
        };
        var terms = Columns(paper);
        var pitch = Choose(terms,"pitch",T("Brief or my idea","Задание или свой рисунок"),
            new[]{T("Client brief","Задание группы")}.Concat(Enum.GetValues<ArtMotif>().Select(m=>T("Pitch · ","Идея · ")+Motif(m)))
                .Concat(new[]{T("Club office","Клуб"),T("Publisher","Издатель")}));
        var scale = Choose(terms,"size",T("Scope","Объём"),[T("Wide · 10 × 2","Широкий · 10 × 2"),T("Compact · 6 × 2","Малый · 6 × 2")]);
        var shared = new CheckButton { Name="art-shared",Text=T("Co-author","Соавтор"),CustomMinimumSize=new Vector2(0,46) };
        terms.AddChild(shared);
        Rule(paper,RuleInk,1);
        var client = OverviewLabel(paper,"",21,Ink);
        client.Name = "art-client";
        var detail = OverviewLabel(paper,"",19,Ink);
        detail.Name = "art-brief";
        var edit = ColumnBody(paper);
        edit.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var caption = new LineEdit { Name="art-title",MaxLength=WorkshopEntry.TitleLimit,CustomMinimumSize=new Vector2(0,44),
            PlaceholderText=T("Name of your design","Название эскиза") };
        edit.AddChild(caption);
        var colours = Columns(edit);
        var field = Choose(colours,"field",T("Background","Фон"),Enum.GetValues<DesignColour>().Select(c =>
            T("Ground · ","Фон · ")+WorkshopColour(c)));
        var ink = Choose(colours,"ink",T("Emblem","Знак"),Enum.GetValues<DesignColour>().Select(c =>
            T("Emblem · ","Знак · ")+WorkshopColour(c)));
        var style = Columns(edit);
        var width = Choose(style,"width",T("Layout","Размер"),["10 × 2","6 × 2"]);
        var shape = Choose(style,"shape",T("Cut","Фигура"),Enum.GetValues<ArtMotif>().Select(Motif));
        var place = Choose(style,"place",T("Position","Положение"),[T("Left","Слева"),T("Centre","Центр"),T("Right","Справа")]);
        DesignMaterial[] stock = [DesignMaterial.Paper,DesignMaterial.Card,DesignMaterial.Foil];
        var material = Choose(edit,"stock",T("Emblem material","Материал знака"),stock.Select(s =>
            T("Emblem · ","Материал знака · ")+WorkshopDesignMaterial(s)));
        var feedback = OverviewLabel(paper,"",20,Burgundy);
        feedback.Name = "art-comment";
        feedback.SizeFlagsVertical = SizeFlags.ExpandFill;
        var stats = OverviewLabel(paper,"",19,Ink);
        stats.Name="art-quote";
        Rule(paper,RuleInk,1);
        var actions = Columns(paper,10);
        var refuse = Key(actions,"refuse",T("Decline","Отказаться"));
        var accept = Key(actions,"accept",T("Accept brief","Взять заказ"));
        var cancel = Key(actions,"withdraw",T("Withdraw","Снять работу"));
        var keep = Key(actions,"keep",T("Save draft","Сохранить эскиз"));
        var send = Key(actions,"review",T("Review submission","Проверить отправку"));
        var back = Key(actions,"back",T("Back","Назад"));
        var commit = Key(actions,"commit","");
        foreach (var b in new[]{accept,send,commit})
        {
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            StylePrimaryAdvance(b);
        }

        var log = new List<ArtCommission>();
        void Index()
        {
            log = (career.DesignCommissions ?? []).AsEnumerable().Reverse().ToList();
            catalog.Clear();
            foreach (var job in log)
                catalog.AddItem(OverviewDate(job.Terms.Offered)+"   /   "+ArtPayer(job.Terms)+"   /   "+ArtStatus(job));
        }
        Index();
        void Editions()
        {
            rounds.Clear();
            if (log.Count == 0) return;
            var submitted = log[catalog.Selected].Studies;
            for (int i=0;i<submitted.Count;i++) rounds.AddItem($"r{i+1}   /   "+submitted[i].Cut.Title);
            if (submitted.Count > 0) rounds.Select(submitted.Count-1);
        }
        int original = source is { } citation ? log.FindIndex(job => job.Brief == citation) : -1;
        if (original >= 0) catalog.Select(original);
        Editions();
        var pending = "";
        bool archive = original >= 0;
        ArtBrief proposal = null;
        ArtStudy ready = null;
        EventId? reviewedJob = null;
        ArtBrief reviewedOffer = null;
        FixtureId? ground = null;
        ArtCut Cut() => new(caption.Text.Trim(),width.Selected == 0 ? 10 : 6,
            (DesignColour)field.Selected,(DesignColour)ink.Selected,(ArtMotif)shape.Selected,stock[material.Selected],place.Selected-1);
        void InitCut()
        {
            var job = career.CurrentCommission;
            var cut = job?.Draft ?? job?.Studies.LastOrDefault()?.Cut;
            caption.Text = cut?.Title ?? T("Home end","Свой сектор")+" · "+_world.CurrentDate.ToString("yyyy-MM-dd");
            bool monochrome=job?.Terms.Issuer==ArtIssuer.Publisher;
            field.Select((int)(cut?.Ground ?? (monochrome ? DesignColour.White : DesignColour.Red)));
            ink.Select((int)(cut?.Ink ?? (monochrome ? DesignColour.Black : DesignColour.White)));
            shape.Select((int)(cut?.Shape ?? job?.Terms.Pitch ?? ArtMotif.Band));
            width.Select((cut?.Width ?? job?.Terms.Width) == 6 ? 1 : 0);
            place.Select((cut?.Position ?? 0)+1);
            material.Select(Array.IndexOf(stock,cut?.Stock ?? DesignMaterial.Paper));
        }
        InitCut();
        void Preview(ArtBrief brief, Fixture game, IReadOnlyList<DesignElement> layers, int hands)
        {
            if (ground != game.Id)
            {
                ground = game.Id;
                var venue = _world.GroundIdOf(game)?.Value;
                var profile = StandSectionProof.ForFixture(venue);
                if (profile == null || !stage.Preview(profile))
                    stage.Preview(StandSectionProof.IllustrativeView(venue,_world.VenueOf(game).Ground));
                var theme = TerraceDesign.ResolveClubTheme(_world.Clubs[game.HomeClubId]);
                stage.ClubInk = theme.Palette.Accent;
                stage.ClubTrim = theme.TextOnAccent;
                stage.ClubMark = ClubBadge(game.HomeClubId);
                var house = EndAtmosphere.ForFixture(game.Id,null,null,false);
                stage.MatchEnvironment(house,game.Date.Month,T("Illustrative crowd","Зрители показаны условно"));
                stage.SetPublicOccupancy(house.Density(EndPhase.Match,false),false);
            }
            var lower = StandSurface.Lower;
            var cells = StandDesignGeometry.Compose(lower.Rows,lower.Columns,layers);
            var pattern = StandDesignGeometry.Pattern(lower.Rows,lower.Columns,layers);
            StandLetter? Letter(int r, int c) => cells[r,c] < 0 ? null : StandLetter.At(layers[cells[r,c]], r, c);
            stage.ShowPattern(pattern,Letter,(r,c) => cells[r,c]<0 ? null : layers[cells[r,c]].Material,
                (r,c) => cells[r,c]<0 ? null : layers[cells[r,c]].Kind);
            stage.Stage(hands,1,holders:hands);
            DrawCultureGrid(grid,pattern,Letter,cellSize:30);
            grid.SetMeta("pattern",pattern.ToArray());
            stage.SetMeta("fixture",brief.Fixture.Value.ToString("N"));
        }
        void Draw()
        {
            bool locked = pending != "";
            var job = archive ? log[catalog.Selected] : career.CurrentCommission;
            bool working = !archive && job != null;
            bool offering = !archive && !working;
            bool proposing = offering && pitch.Selected is >=1 and <=4;
            var issuer = pitch.Selected switch { 5 => ArtIssuer.Club, 6 => ArtIssuer.Publisher, _ => ArtIssuer.Group };
            scale.Disabled = issuer != ArtIssuer.Group;
            shared.Disabled = issuer == ArtIssuer.Publisher;
            if (scale.Disabled) scale.Select(issuer==ArtIssuer.Club ? 0 : 1);
            if (shared.Disabled) shared.SetPressedNoSignal(false);
            proposal = job?.Terms ?? (proposing
                ? _simulator.DesignPitch((ArtMotif)(pitch.Selected-1),scale.Selected==1,shared.ButtonPressed)
                : _simulator.DesignOffer(scale.Selected==1,shared.ButtonPressed,issuer));
            var b = proposal;
            title.Text = T($"DESIGN COMMISSIONS   /   standing {career.ArtistStanding}",$"ЗАКАЗЫ НА ЭСКИЗЫ   /   репутация {career.ArtistStanding}");
            portfolio.Visible = !archive && log.Count > 0 && !locked;
            home.Visible = archive;
            catalog.Visible = archive;
            rounds.Visible = archive && rounds.ItemCount > 0;
            heading.Text = archive ? ArtStatus(job) : working ? T("ARTWORK","ЭСКИЗ") : T("HOME END   /   CLIENT BRIEF","ДОМАШНИЙ СЕКТОР   /   ЗАДАНИЕ");
            terms.Visible = offering && !locked;
            edit.Visible = working && !locked;
            actions.Visible = !archive && b != null;
            accept.Visible = offering && !locked;
            refuse.Visible = accept.Visible && !proposing;
            if (proposing) heading.Text=T("YOUR PROPOSAL","ВАШЕ ПРЕДЛОЖЕНИЕ");
            accept.Text=proposing ? T("Commit to this motif","Взяться за этот рисунок") : T("Accept brief","Взять заказ");
            cancel.Visible = send.Visible = keep.Visible = working && !locked;
            keep.Disabled = !working || !Cut().Valid() || job.Draft == Cut();
            keep.Text = working && job.Draft == Cut() ? T("Saved","Сохранено") : T("Save draft","Сохранить эскиз");
            back.Visible = commit.Visible = locked;
            feedback.Text = stats.Text = artist.Text = "";
            foreach (var key in new[] { "published", "shown", "counter_runs" })
                if (stats.HasMeta(key)) stats.RemoveMeta(key);
            stage.Visible = camera.Visible = centre.Visible = b != null;
            if (b == null)
            {
                client.Text = T("No matching brief today.","Сегодня нет подходящих заказов.");
                detail.Text = T("Try compact or solo work. Groups with available funds post up to 45 days before a home match.",
                    "Попробуйте малый формат или работу без соавтора. Группы с достаточным бюджетом ищут авторов за 45 дней до домашнего матча.");
                if (proposing)
                    detail.Text=T($"No funded home date within {ArtBrief.PitchWindow} days for this scope. Try a smaller piece or the client brief.",
                        $"На ближайшие {ArtBrief.PitchWindow} дней нет заказчика с таким бюджетом. Выберите меньший формат или задание группы.");
                if (issuer!=ArtIssuer.Group)
                {
                    var budget=Money(_simulator.ArtFunds(issuer));
                    detail.Text=T($"Annual funds left {budget}. Check upcoming home dates and the crew required. You can also try a group brief.",
                        $"Остаток на год {budget}. Проверьте домашние матчи и состав. Можно посмотреть задания группы.");
                }
                fixtureLine.Text = T("Club calendar","Календарь клуба");
                var club = _world.Characters[career.CharacterId].ClubAffinity;
                artist.Text = string.Join("\n",_world.Fixtures.Where(f => f.HomeClubId == club && f.Result == null &&
                    f.Kind != FootballFixtureKind.NationalFriendly).OrderBy(f => f.Date).Take(5).Select(f => OverviewDate(f.Date)+"   /   "+FixtureLabel(f)));
                return;
            }
            var game = _world.Fixtures.Single(f => f.Id == b.Fixture);
            fixtureLine.Text = $"{OverviewDate(game.Date)}   /   {FixtureLabel(game)}";
            client.Text = OrganizationName(b.Client)+"   /   "+T("Due ","Сдать до ")+OverviewDate(b.Deadline);
            detail.Text = T($"Lower block · {b.Width} × 2 · {b.Crew} holders · materials up to {Money(b.Materials)}",
                $"Нижний ярус · {b.Width} × 2 · держателей {b.Crew} · материалы до {Money(b.Materials)}");
            if (b.Issuer != ArtIssuer.Group)
            {
                client.Text = ArtPayer(b) + "\n" + T("For ","Для группы ") + client.Text;
                detail.Text += b.Issuer==ArtIssuer.Club ? T(" · centred emblem"," · знак по центру")
                    : T(" · black on white"," · чёрным по белому");
            }
            if (b.Pitch is { } promise)
                detail.Text += T(" · promised "," · по договору ")+Motif(promise);
            artist.Text = T("Design · ","Эскиз · ")+CharacterName(b.Artist)+(b.Contributor is { } co ?
                T("   /   Lower stripe · ","   /   Нижняя полоса · ")+CharacterName(co) : "")+
                "\n"+T("Review · ","Приёмка · ")+CharacterName(b.Reviewer);
            var live = working ? _simulator.PreviewArtwork(Cut()) : null;
            var chosen = archive && rounds.Selected >= 0 ? job.Studies[rounds.Selected] : live?.Study;
            bool mono = b.Issuer==ArtIssuer.Publisher;
            var sample = chosen?.Cut ?? new ArtCut("—",b.Width,mono ? DesignColour.White : DesignColour.Red,
                mono ? DesignColour.Black : DesignColour.White,b.Pitch ?? ArtMotif.Band,DesignMaterial.Paper,0);
            Preview(b,game,sample.Layers(job?.Brief ?? default,b.Contributor),chosen?.Hands ?? b.Crew);
            rehearsal.Text = chosen == null ? T("SAMPLE","ПРИМЕР") : T("REHEARSAL","РЕПЕТИЦИЯ");
            if (archive)
            {
                feedback.Text = chosen == null ? ArtStatus(job) : ArtFeedback(chosen.Verdict)+"\n"+
                    T($"{OverviewDate(chosen.On)}   /   {chosen.Hours} h · quality {chosen.Quality}/100",
                      $"{OverviewDate(chosen.On)}   /   {chosen.Hours} ч · качество {chosen.Quality}/100");
                if (job.Closure?.Drawing is { } drawing)
                {
                    var use = _simulator.ReadRevisionUse(drawing, 1);
                    var printed = _simulator.GetStandDesign(drawing);
                    stats.Text = T($"Approved · {printed.Name} r1 · paid {Money(b.ArtistPay)} · displayed {use.Shown}",
                        $"Утверждено · {printed.Name} r1 · получено {Money(b.ArtistPay)} · показов {use.Shown}");
                    if (use.LastDate is { } shownOn) stats.Text += "\n"+OverviewDate(shownOn)+"   /   "+use.LastMatch;
                    if (use.CounterRuns > 0)
                        stats.Text += T($"\nMember counter · {use.CounterRuns} editions", $"\nТиражей на витрине участников · {use.CounterRuns}");
                    stats.SetMeta("published",drawing.Value.ToString("N"));
                    stats.SetMeta("shown",use.Shown);
                    stats.SetMeta("counter_runs",use.CounterRuns);
                }
                else stats.Text = job.Reserve == null ? T("No funds held.","Резерва нет.") : job.Open ?
                    T("Held · ","В резерве · ")+Money(b.Budget) : T("Returned · ","Возвращено · ")+Money(b.Budget);
                stats.Text += "\n" + T("Standing · ","Репутация · ")+job.Standing.ToString("+0;-0;0");
                if (job.Closure is { } end) stats.Text += "   /   "+PaperNumber(end.Payment);
                return;
            }
            var fees = T($"Your fee {Money(b.ArtistPay)}", $"Ваш гонорар {Money(b.ArtistPay)}")+
                (b.Contributor == null ? "" : T($"   /   co-author {Money(b.ContributorPay)}",$"   /   соавтору {Money(b.ContributorPay)}"));
            var rules = T("High contrast. One revision. A second failed check or a missed deadline releases the fee to the client.",
                "Нужен контрастный знак. Доступна одна правка. После второго отказа или просрочки резерв вернётся заказчику.");
            if (offering)
            {
                detail.Text += "\n"+T($"Initial work {b.Hours} h · corrections 1 h",$"Эскиз {b.Hours} ч · правки 1 ч");
                feedback.Text = proposing
                    ? T($"Keep the promised motif. Fee +{ArtBrief.PitchPremium}, first study +{ArtBrief.PitchHours} h. Another brief may expire while you work.\n",
                        $"Сохраните выбранную фигуру. К гонорару +{ArtBrief.PitchPremium}, на эскиз ещё {ArtBrief.PitchHours} ч. За это время другой заказ может уйти.\n")+rules
                    : rules;
                var earlier = log.FirstOrDefault(e => e.Terms.Client == b.Client && e.Closure?.Drawing != null);
                if (earlier != null) feedback.Text += "\n"+T("New pattern required after ","Нужен новый рисунок после ")+earlier.Studies[^1].Cut.Title;
                stats.Text = fees+"\n"+T($"Client holds {Money(b.Budget)}. Production ordered separately.",
                    $"Заказчик резервирует {Money(b.Budget)}. Изготовление оплачивается отдельно.");
                if (b.Issuer!=ArtIssuer.Group)
                {
                    var available=Money(_simulator.ArtFunds(b.Issuer));
                    stats.Text = fees + "\n" + T($"Reserve {Money(b.Budget)} of {available} remaining this year. No charge to the group.",
                        $"В резерв уйдёт {Money(b.Budget)} из {available} до конца года. Группа за эскиз не платит.");
                }
            }
            else
            {
                var old = job.Studies.LastOrDefault();
                if (old != null) feedback.Text = T("r1 · ","r1 · ")+ArtFeedback(old.Verdict)+"\n";
                feedback.Text += live.Block switch
                {
                    ArtBlock.Form => T("Enter a title.","Введите название."),
                    ArtBlock.Title => T("Choose an unused project name.","Выберите свободное название."),
                    ArtBlock.Unchanged => T("Change the artwork before resubmitting.","Перед новой отправкой измените рисунок."),
                    ArtBlock.Hours => T("Not enough free time today.","Сегодня не хватает времени."),
                    ArtBlock.Closed => T("Client team unavailable.","Команда заказчика недоступна."),
                    _ => ArtFeedback(chosen.Verdict)
                };
                send.Disabled = live.Block != null;
                if (chosen != null) stats.Text = T($"Time {chosen.Hours}/{live.Available} h · materials {Money(chosen.Materials)} · quality {chosen.Quality}/100",
                    $"Время {chosen.Hours}/{live.Available} ч · материалы {Money(chosen.Materials)} · качество {chosen.Quality}/100")+"\n";
                stats.Text += fees;
            }
            if (!locked) return;
            if (pending == "submit")
            {
                detail.Text += "\n"+ready.Cut.Title;
                feedback.Text += "\n"+T("I allow the group to display and print the credited artwork in this campaign.",
                    "Разрешаю группе показ и печать работы с указанием авторов в этой кампании.");
                if (ready.Verdict != ArtVerdict.Approved) feedback.Text += "\n"+rules;
                commit.Text = T($"Submit · {ready.Hours} h",$"Отправить · {ready.Hours} ч");
            }
            else
            {
                feedback.Text = offering ? T("Pass on this fixture. No funds held.","Пропустить этот матч. Деньги не резервируются.") :
                    T($"Refund {Money(b.Budget)} to {ArtPayer(b)} and close the commission.",
                        $"Возврат {Money(b.Budget)} · {ArtPayer(b)}. Заказ будет закрыт.");
                commit.Text = offering ? T("Decline brief","Отказаться от заказа") : T("Withdraw","Снять работу");
            }
        }
        void Review(string action)
        {
            if (pending.Length != 0 || archive || !window.Visible) return;
            var button = action switch { "submit" => send, "withdraw" => cancel, _ => refuse };
            if (!button.IsVisibleInTree() || button.Disabled) return;
            pending = action;
            reviewedJob = career.CurrentCommission?.Brief;
            reviewedOffer = proposal;
            if (action == "submit") ready = _simulator.PreviewArtwork(Cut()).Study;
            Draw();
            back.GrabFocus();
        }
        void Perform(string action)
        {
            // A queued activation after Back, a valid submission or a second tap
            // must never become an answer to a different brief.
            if (archive || !window.Visible || action.Length == 0) return;
            if (action == "accept" ? !accept.IsVisibleInTree() || pending.Length != 0 :
                !commit.IsVisibleInTree() || pending != action) return;
            pending = "";
            try
            {
                var result = action switch
                {
                    "submit" when reviewedJob is { } submission => _simulator.SubmitArtwork(submission,ready,true),
                    "withdraw" when reviewedJob is { } withdrawal => _simulator.WithdrawArtwork(withdrawal),
                    "accept" => _simulator.AnswerDesignOffer(proposal,true),
                    "decline" => _simulator.AnswerDesignOffer(reviewedOffer,false),
                    _ => throw new InvalidOperationException("No commission decision is pending.")
                };
                changed = true;
                pitch.Select(0);
                archive = !result.Open;
                Index();
                Editions();
                if (result.Open) InitCut();
                Draw();
                if (archive) home.GrabFocus();
                else caption.GrabFocus();
            }
            catch (InvalidOperationException)
            {
                Draw();
                feedback.Text = T("Terms changed. Check the brief again.","Условия изменились. Проверьте задание.");
            }
        }
        foreach (var select in new[]{pitch,scale,field,ink,width,shape,place,material,rounds})
            select.ItemSelected += _ => Draw();
        shared.Toggled += _ => Draw();
        caption.TextChanged += _ => Draw();
        catalog.ItemSelected += _ => { Editions(); Draw(); };
        accept.Pressed += () => Perform("accept");
        refuse.Pressed += () => Review("decline");
        cancel.Pressed += () => Review("withdraw");
        keep.Pressed += () =>
        {
            if (keep.Disabled || !keep.IsVisibleInTree() || career.CurrentCommission is not { } current) return;
            _simulator.KeepArtDraft(current.Brief,Cut());
            changed = true;
            Draw();
            feedback.Text = T("Private sketch saved. Time is charged on submission.","Эскиз сохранён для вас. Время спишется при отправке.");
        };
        send.Pressed += () => Review("submit");
        back.Pressed += () => { pending=""; Draw(); close.GrabFocus(); };
        commit.Pressed += () => Perform(pending);
        portfolio.Pressed += () => { archive=true; Draw(); catalog.GrabFocus(); };
        home.Pressed += () => { archive=false; Draw(); close.GrabFocus(); };
        window.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed:true,Echo:false,Keycode:Godot.Key.Escape }) return;
            window.SetInputAsHandled();
            if (pending=="") Close();
            else { pending=""; Draw(); close.GrabFocus(); }
        };
        if (career.CurrentCommission == null && _simulator.DesignOffer(false,false) == null) scale.Select(1);
        Draw();
        window.PopupCentered(new Vector2I(1590,912));
        close.GrabFocus();
    }
}
