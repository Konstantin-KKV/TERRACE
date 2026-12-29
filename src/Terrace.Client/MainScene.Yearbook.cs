using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string AwardTitle(Distinction category) => category switch
    {
        Distinction.SmallCrew => BiographyText("Design · 1–2 holders","Эскиз · 1–2 участника"),
        Distinction.LargeCrew => BiographyText("Design · 3+ holders","Эскиз · от 3 участников"),
        Distinction.Revival => BiographyText("Songs brought back","Возвращённые песни"),
        Distinction.AnnualHost => BiographyText("Annual hosts","Хозяева ежегодных встреч"),
        Distinction.PrintDuel => BiographyText("Two-colour prints","Двухцветные оттиски"),
        Distinction.TargetCup => BiographyText("Target cup","Кубок точности"),
        Distinction.TravelStories => BiographyText("Grounds remembered","Истории стадионов"),
        Distinction.Exchange => BiographyText("Exchanges attended","Участие в обменах"),
        Distinction.Display => BiographyText("Complete displays","Полные перформансы"),
        Distinction.Reliability => BiographyText("Kept commitments","Надёжность организаторов"),
        Distinction.Community => BiographyText("Community projects","Общие дела"),
        Distinction.Sport => BiographyText("Best tournament finish","Лучшее место на турнире"),
        Distinction.Voices => BiographyText("Coordinated songs","Слаженное пение"),
        Distinction.Travel => BiographyText("Away attendance","Выезды"),
        Distinction.Service => BiographyText("Days on the team","Работа в команде"),
        Distinction.Creator => BiographyText("Designs on show","Авторы на трибуне"),
        Distinction.Archive => BiographyText("Restored banners raised","Возвращённые баннеры"),
        _ => BiographyText("Issues distributed","Разданные выпуски")
    };

    private string AwardSource(Citation item)
    {
        if (_world.ChantPlans.Find(c => c.Outcome?.HistoryId == item.Source) is { } song)
            return ChantName(song.MotifId,song.MotifName);
        if (_world.Choreographies.Find(c => c.Outcome?.HistoryId == item.Source) is { } display)
            return LayoutName(display.LayoutId,display.LayoutLabel);
        if (_world.CommunityEvents.Find(c => c.Outcome?.HistoryId == item.Source) is { } e &&
            e.Name == CommunityEventCatalog.Find(e.Kind).Name) return CommunityEventName(e.Kind);
        if (_world.InternationalPrograms.FirstOrDefault(p=>p.Festival?.Result?.Record==item.Source) is { } festival)
        {
            var venue=_world.VenueOf(_world.Fixtures.Single(f=>f.Id==festival.FixtureId));
            return venue.Item1+"   /   "+venue.Item2;
        }
        return item.Title;
    }

    // The annual proof uses the paid print and original revision. A later edit,
    // a change of personnel or reopening the workbench must not repaint the result.
    private Container AnnualDrawing(Container exhibit,SupporterYearbook book,Citation proof)
    {
        if (proof.Fixture == null || _world.Choreographies.Find(c => c.Outcome?.HistoryId == proof.Source) is not
            { Design: { } order, Outcome.Result: ChoreographyResult.Complete } display) return exhibit;
        if (book.Personal ? !book.Contributions(proof.Day.Year).Any(c => c.Display == proof.Source) :
            display.OrganizationId != GetSelectedOrganization().Id) return exhibit;
        var drawing = _simulator.GetStandDesign(order.DesignId);
        var revision = drawing.Revisions.Single(r => r.Number == order.Revision);
        var composition = StandDesignGeometry.Compose(revision.Rows,revision.Columns,revision.Layers);
        var spread = Columns(exhibit,18);
        var grid = new GridContainer { Name="honours-drawing", SizeFlagsVertical=SizeFlags.ShrinkCenter,
            AccessibilityName=LayoutName(display.LayoutId,display.LayoutLabel) };
        grid.AddThemeConstantOverride("v_separation",1);
        grid.AddThemeConstantOverride("h_separation",1);
        spread.AddChild(grid);
        DrawCultureGrid(grid,display.Pattern,(row,col) => row >= revision.Rows || col >= revision.Columns ||
            composition[row,col] < 0 ? null : StandLetter.At(revision.Layers[composition[row,col]],row,col),
            Math.Min(26,320/revision.Columns));
        grid.SetMeta("pattern",display.Pattern.ToArray());
        grid.SetMeta("source",proof.Source.Value.ToString());
        var notes = ColumnBody(spread);
        if (SourcePlates(revision) is { Length: >0 } source) OverviewLabel(notes,source,17,Ink);
        return notes;
    }

    private void AnnualBylines(Container page, SupporterYearbook book,int year)
    {
        var entries = book.Contributions(year);
        if (entries.Count == 0) return;
        string Title(AnnualRole role) => role switch
        {
            AnnualRole.Printer => BiographyText("My festival print","Мой фестивальный оттиск"),
            AnnualRole.Artwork => BiographyText("My design on show","Мой эскиз на трибуне"),
            AnnualRole.Organizer => BiographyText("Court organizer","Организация занятия"),
            AnnualRole.Coach => BiographyText("Coaching","Тренерская работа"),
            AnnualRole.Donor => BiographyText("Ticket donated","Билет в дар музею"),
            _ => BiographyText("Local cup","Кубок района")
        };
        CareerKicker(page,BiographyText("MY CONTRIBUTIONS","МОЙ ВКЛАД"),Burgundy);
        var selector = new OptionButton { Name="honours-byline", SizeFlagsHorizontal=SizeFlags.ExpandFill };
        foreach (var e in entries) selector.AddItem(MatchDate(e.Day) + "   /   " + Title(e.Role));
        page.AddChild(selector);
        var proof = ColumnBody(page);
        void Show(int position)
        {
            ClearChildren(proof);
            var e = entries[position];
            if (e.Fixture is { } id && _world.Fixtures.FirstOrDefault(g => g.Id == id) is { } match)
                OverviewLabel(proof,FixtureLabel(match),17,Ink);
            if (e.Award != null)
            {
                var place = e.Award switch
                {
                    HonoursScope.Regional => BiographyText("Region","Регион"),
                    HonoursScope.Local => BiographyText("City","Город"),
                    HonoursScope.National => BiographyText("Country","Страна"),
                    _ => BiographyText("International","Мир")
                };
                BoldLabel(proof,BiographyText("Winning design","Эскиз-победитель")+"   /   "+place,18,Burgundy).Name = "honours-design-win";
            }
            if (e.Place is { } placeInCup)
                BoldLabel(proof,BiographyText($"Place · {placeInCup} of 4",$"Место · {placeInCup} из 4"),18,Burgundy);
            if (e.Partners.Count > 0)
                OverviewLabel(proof,(e.Role == AnnualRole.Artwork ? BiographyText("Co-author","Соавтор") : BiographyText("Together with","Вместе с")) +
                    "   /   " + string.Join(", ",e.Partners.Select(CharacterName)),18,Ink).Name = "honours-partners";
            if (e.Qualifiers is { Count: > 0 } others)
                OverviewLabel(proof,BiographyText("Also in the semifinal","В полуфинале также играли") +
                    "   /   " + string.Join(", ",others.Select(CharacterName)),17,Ink).Name = "honours-qualifiers";
            if (e.Role==AnnualRole.Printer)
            {
                var contest=_world.InternationalPrograms.Single(p=>p.Festival?.Result?.Record==e.Source);
                FestivalEntryPrint(proof,contest,e.Entrant==contest.OrganizerId,16);
                PrinterCorrespondence(proof,e);
                if (_simulator.HasAttended(_world.Career.CharacterId,contest.FixtureId))
                {
                    var stamp=SeasonLink(proof,BiographyText("My stamp","Мой штамп"),"honours-print-source",()=>
                    {
                        ReadPaper(_journalDesk,"travel-book");
                        _showStoryStamp?.Invoke(contest.FixtureId);
                    });
                    stamp.SetMeta("source",e.Source.Value.ToString());
                }
                return;
            }
            var open = SeasonLink(proof,e.Role == AnnualRole.Artwork ? BiographyText("Original commission","Заказ на эскиз")
                : BiographyText("Read in my journal","Читать в дневнике"),"honours-contribution",() =>
            {
                if (e.Role == AnnualRole.Artwork) OpenArtistBook(e.Source);
                else
                {
                    _storyOwner = _world.Career.CharacterId;
                    _storyFilter = StoryKind.All;
                    _storySelection = e.Source;
                    ReadPaper(_journalDesk,"career-path");
                }
            });
            open.SetMeta("source",e.Source.Value.ToString());
        }
        selector.ItemSelected += i => Show((int)i);
        Show(0);
    }

    private bool PersonalFestivalCalls(Container page,PersonalCareer career)
    {
        if (!career.IsPersonalMode) return false;
        bool shown=false;
        string T(string en,string ru)=>BiographyText(en,ru);
        foreach (var trip in _world.InternationalPrograms.Where(p=>p.Festival!=null &&
            (p.Outcome==null || p.Festival.Pledge!=null && _world.CurrentDate.DayNumber-p.Outcome.On.DayNumber<=7)))
        {
            if (_simulator.PersonalFestival(trip.FixtureId) is not { } form) continue;
            shown=true;
            var key=trip.FixtureId.Value.ToString("N");
            Rule(page,Burgundy,1);
            var heading=(trip.Festival?.Recollection!=null ? T("Joint account","Совместный рассказ") : FestivalTitle(form.Kind))+
                "   /   "+MatchDate(form.Match);
            var game=_world.Fixtures.Single(f=>f.Id==trip.FixtureId);
            if (trip.Outcome==null && _simulator.UpcomingPersonalFixtures().Any(g=>g.Id==game.Id))
                RoomLink(page,heading+" · "+FixtureLabel(game),()=>
                {
                    _personalFixture=game.Id;
                    RefreshPersonalCareer();
                    FocusCareer($"post-{game.Id.Value}");
                }).Name="festival-game-"+key;
            else BoldLabel(page,heading,18,Burgundy);
            var title=form.State switch
            {
                FestivalRole.Invited=>T("Your role after the match","Ваша роль после матча"),
                FestivalRole.Applied=>T("Prepared · subject to attendance","Подготовка пройдена · нужно приехать"),
                FestivalRole.Declined=>T("You declined the role only.","Вы отказались только от роли."),
                FestivalRole.Withdrawn=>T("Withdrawn. The preparation shift still counts.","Заявка отозвана. Смена подготовки засчитана."),
                FestivalRole.Served=>T("Took part in the festival","Участие в фестивале"),
                FestivalRole.MatchOnly=>T("Attended the match only","Удалось попасть только на матч"),
                FestivalRole.CalledOff=>T("The meeting was called off","Встреча отменена"),
                _=>T("Did not travel","Не удалось поехать")
            };
            var status=OverviewLabel(page,OrganizationName(form.Side)+" · "+title,17,Ink);
            status.Name="festival-role-"+key;
            status.SetMeta("role",form.State.ToString());
            if (form.State is not (FestivalRole.Invited or FestivalRole.Applied)) continue;
            if (trip.Festival?.Recollection!=null) OverviewLabel(page,RecollectionTerms(),16,Ink);
            if (form.Block is { } reason)
                OverviewLabel(page,reason switch
                {
                    FestivalBlock.NoPlan=>T("The group has no match booking.","У группы нет брони на матч."),
                    FestivalBlock.NotExpected=>T("No seat in the projected party.","В ожидаемом составе для вас нет места."),
                    FestivalBlock.Calendar=>T("Your matchday schedule conflicts.","День матча занят другими делами."),
                    FestivalBlock.Health=>T("Rest before preparing.","Перед подготовкой отдохните."),
                    FestivalBlock.Shift=>T("One free workshop shift is needed today.","Сегодня нужна свободная смена в мастерской."),
                    FestivalBlock.NoMember=>T("You are no longer in this group.","Вы больше не состоите в группе."),
                    _=>T("The trip or meeting was cancelled.","Поездка или встреча отменена.")
                },16,Burgundy);
            if (form.Block==FestivalBlock.Cancelled) continue;
            if (form.State==FestivalRole.Invited && form.Block==null)
            {
                OverviewLabel(page,T($"Group booking {Money(form.GroupFare)} · venue {Money(form.VenueFee)} paid by organizer. No personal charge.",
                    $"Бронь группы {Money(form.GroupFare)} · площадка {Money(form.VenueFee)} за счёт организатора. Лично платить не нужно."),16,Ink);
                OverviewLabel(page,T("Preparing gives priority among attendees. Without a reply the usual selection applies. Declining keeps the match booking.",
                    "Подготовка даёт приоритет среди приехавших. Без ответа действует обычный отбор. Отказ не отменяет бронь на матч."),16,Ink);
            }
            void Action(FestivalChoice choice,string label)
            {
                RoomLink(page,label,()=>RunCareerAction(()=>
                {
                    _simulator.ChooseFestivalRole(form,choice);
                    return FestivalTitle(form.Kind)+" · "+label;
                },"read-day")).Name="festival-role-"+choice+"-"+key;
            }
            if (form.State==FestivalRole.Applied)
                Action(FestivalChoice.Withdraw,T("Withdraw · keep the match booking","Отозвать заявку · оставить бронь"));
            else
            {
                if (form.Block==null)
                    Action(FestivalChoice.Apply,T($"Prepare · {form.Hours} h · −{form.Health} health",
                        $"Подготовиться · {form.Hours} ч · −{form.Health} здоровья"));
                Action(FestivalChoice.Decline,T("Decline the role only","Отказаться только от роли"));
            }
        }
        return shown;
    }

    private void PrinterCorrespondence(Container page,AnnualCredit entry)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.Career.PrintLetters?.SingleOrDefault(l=>l.Contest==entry.Source) is { } reply)
        {
            var learned=reply.Reply==PrintReply.Learn;
            var caption=learned ? T("Practised their cut","Освоили чужой рисунок") : T("Shared your cut","Поделились рисунком");
            var receipt=BoldLabel(page,caption+" · "+CharacterName(reply.Contact)+" · "+MatchDate(reply.On),17,Burgundy);
            receipt.Name="printer-sent";
            receipt.SetMeta("source",reply.Record.Value.ToString());
            OverviewLabel(page,learned ? T("One day of practice counts toward your next print for a year.",
                "В течение года у вас есть день практики для следующего конкурса.") :
                T("Your partner gained practice and has more trust in you.",
                    "У партнёра появился день практики и выросло доверие к вам."),16,Ink);
            return;
        }
        if (_simulator.PrintCorrespondent(entry.Source) is not { } offer) return;
        var until=MatchDate(offer.Deadline);
        var title=offer.Delay==PressDelay.Declined ? T("Workshop","Мастерская") : CharacterName(offer.Contact);
        BoldLabel(page,title+T(" · reply by "," · ответ до ")+until,17,Burgundy).Name="printer-offer";
        if (offer.Delay is { } reason)
        {
            OverviewLabel(page,reason switch
            {
                PressDelay.Tomorrow=>T("From tomorrow you can swap printing notes.","С завтрашнего дня можно обменяться приёмами печати."),
                PressDelay.Declined=>T("The other printer declined.","Второй автор отказался."),
                PressDelay.Unavailable=>T("One of you is occupied today.","Сегодня один из вас занят."),
                PressDelay.Duplicated=>T("You already worked a shift today.","Сегодня вы уже отработали смену."),
                PressDelay.Rest=>T("Rest before taking another shift.","Сначала отдохните."),
                _=>T("You need three free hours.","Нужны три свободных часа.")
            },16,Ink).Name="printer-delay";
            return;
        }
        OverviewLabel(page,T($"One workshop shift · {offer.Hours} h · −{offer.Health} health. The learner gains practice for a year. Teaching builds more trust.",
            $"Одна смена · {offer.Hours} ч · −{offer.Health} здоровья. Ученику засчитают день практики на год. Наставнику станут больше доверять."),16,Ink);
        foreach (var choice in Enum.GetValues<PrintReply>())
        {
            var label=choice==PrintReply.Learn ? T("Learn their cut","Разобрать чужой рисунок") :
                T("Send your working notes","Отправить свою инструкцию");
            RoomLink(page,label,()=>RunCareerAction(()=>
            {
                _simulator.ReplyToPrinter(offer,choice);
                return label+" · "+CharacterName(offer.Contact);
            },"honours-print-source")).Name="printer-"+choice;
        }
    }

    private void AnnualHallPrints(Container page,SupporterYearbook book,int year)
    {
        var entries=book.HallBook(year);
        if (entries.Count==0) return;
        var paid=Money(entries.Where(h=>h.Order).Sum(h=>h.Print.Cost));
        var shown=entries.Count(h=>!h.Order && h.Print.Result==SectionDisplay.Shown);
        var heading=BiographyText($"Section prints · shown {shown} · paid {paid}",
            $"Печать для секций · показов {shown} · оплачено {paid}");
        BoldLabel(page,heading,18,Ink).Name="hall-year-totals";
        var line=Columns(page,10);
        var picker=new OptionButton{Name="hall-year-list",FitToLongestItem=false,ClipText=true,
            SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsStretchRatio=2,AccessibilityName=heading};
        line.AddChild(picker);
        foreach (var h in entries)
        {
            var title=MatchDate(h.On)+"   /   "+SectionTitle(h.Print.Game)+"   /   "+
                (h.Order?BiographyText("Paid ","Оплачено ")+Money(h.Print.Cost):SectionOutcome(h.Print));
            picker.AddItem(title);
            picker.SetItemTooltip(picker.ItemCount-1,title);
        }
        SeasonLink(line,BiographyText("Open record","К записи"),"hall-year-record",
            ()=>OpenArchiveRecord(entries[picker.Selected].Source));
        var detail=OverviewLabel(page,"",18,Burgundy);
        detail.Name="hall-year-detail";
        void Read(int i)
        {
            var item=entries[i];
            var p=item.Print;
            detail.SetMeta("source",item.Source.Value.ToString("N"));
            detail.SetMeta("section",item.Section);
            detail.SetMeta("society",item.Society);
            detail.Text=_simulator.GetStandDesign(p.Design).Name+"   /   r"+p.Revision+"   /   "+CharacterName(p.Volunteer);
            if (item.Citation is { } credit)
                detail.Text+="\n"+BiographyText("Two halls · one edition","Два зала · один эскиз")+
                    "   /   "+SectionTitle(credit.First.Game)+" + "+SectionTitle(credit.Second.Game)+
                    BiographyText(". For one year the same delegate can return with this edition without an extra remake reserve.",
                        ". В течение года ответственный может вернуться с этой версией без дополнительного запаса на переделку.");
        }
        picker.ItemSelected+=index=>Read((int)index);
        Read(0);
    }

    private void GroupReading(Container parent,SupporterYearbook book,int year)
    {
        var entries = book.GroupChanges(year);
        if (entries.Count == 0) return;
        var line = Columns(parent,8);
        var index = new OptionButton { Name = "honours-changes", FitToLongestItem = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        line.AddChild(index);
        foreach (var item in entries)
        {
            var topic = item.Kind switch
            {
                AnnualChangeKind.Entry => BiographyText("Joined","Приём"),
                AnnualChangeKind.Exit => BiographyText("Left","Уход"),
                AnnualChangeKind.Role => BiographyText("New role","Смена роли"),
                AnnualChangeKind.Control when item.Hearing is { } hearing =>
                    BiographyText("Group orders","Общие заказы") + $" · {hearing.For} / {hearing.Against}",
                AnnualChangeKind.Control => BiographyText("Decision","Решение"),
                AnnualChangeKind.Artwork => BiographyText("On the stand","На трибуне"),
                _ => BiographyText("Unclassified change","Неизвестная смена статуса")
            };
            var who = item.Person is { } member ? " · " + _world.Characters[member].Name :
                item.Count > 1 ? " × " + item.Count : "";
            index.AddItem(MatchDate(item.Day) + "   /   " + topic + who);
            index.SetItemMetadata(index.ItemCount - 1,item.Kind.ToString());
        }
        var link = SeasonLink(line,BiographyText("Record","Запись"),"honours-change",
            () => OpenArchiveRecord(entries[index.Selected].Record));
        link.AutowrapMode = TextServer.AutowrapMode.Off;
        link.CustomMinimumSize = new Vector2(100,32);
        link.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        var result = entries.Any(e => e.Hearing != null) ? OverviewLabel(parent, "", 17, Ink) : null;
        if (result != null) result.Name = "annual-hearing";
        void SetRow(int i)
        {
            index.TooltipText = index.GetItemText(i);
            link.SetMeta("source",entries[i].Record.Value.ToString("N"));
            if (result != null)
            {
                result.Visible = entries[i].Hearing != null;
                result.Text = entries[i].Hearing is { } reading ? HearingSummary(reading) : "";
            }
        }
        index.ItemSelected += i => SetRow((int)i);
        SetRow(0);
    }

    // Draw only from records that the private journal can actually open. Rank within
    // each type of activity so a string of weekly chores cannot hide a work change.
    private sealed record JournalMoment(string Lane,int Priority,StoryEntry Entry);

    private static JournalMoment YearMoment(StoryEntry e)
    {
        if (e.Event?.Type == StandBallot.Record) return new("Group",5,e);
        if (e.Event?.Type == "PersonalShiftChanged") return new("Work",4,e);
        if (e.Event?.Type is PromisedAccount.Evidence or ContactRepair.Evidence or LeavingContact.Evidence)
            return new("People",5,e);
        if (e.Commitment?.Kind is CareerCommitmentKind.Retire or CareerCommitmentKind.ReturnToActivity
            or CareerCommitmentKind.FoundBranch or CareerCommitmentKind.Resign or CareerCommitmentKind.Promote)
            return new("Group",6,e);
        if (StoryContact(e) != null)
            return new("People",e.Commitment?.Kind is CareerCommitmentKind.Mentor or CareerCommitmentKind.VouchForTrainee ? 4 : 2,e);
        if (e.Event?.Type is CareerAimEntry.Evidence or RoomLease.Evidence or LifeChapter.Filed)
            return new("Life",4,e);
        if (e.Event?.Type == PressBook.Issued || e.Issue != null) return new("Press",4,e);
        if (e.Visit != null || e.Trip?.OutcomeId == e.Id) return new("Match",e.Visit != null ? 3 : 2,e);
        if (e.Commitment != null || e.Duty != null) return new("Group",3,e);
        if (e.Activity != null || e.Sport != null) return new("Life",1,e);
        return null;
    }

    private void PrivateHighlights(VBoxContainer stage,JournalMoment[] options)
    {
        var match = options.FirstOrDefault(e => e.Lane == "Match")?.Entry;
        if ((match?.Visit?.FixtureId ?? match?.Trip?.FixtureId) is { } fixture &&
            _world.PassportStamps.FirstOrDefault(s => s.FixtureId == fixture && s.CharacterId == _world.Career.CharacterId) is { } stamp &&
            _world.Fixtures.FirstOrDefault(f => f.Id == fixture) is { } game)
        {
            var photo = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(game)?.Value));
            MemberPrint(stage,"annual-ground",photo,LongDate(stamp.Date) + "   /   " + stamp.Ground,FixtureLabel(game),178,28);
        }
        EditorialLabel(stage,BiographyText("From my journal","Из моего дневника"),26,Ink);
        Rule(stage,Burgundy,2);
        foreach (var moment in options)
        {
            var entry = moment.Entry;
            var link = SeasonLink(stage,MatchDate(entry.Date) + "    /    " + entry.Heading,
                moment == options[0] ? "honours-story" : "annual-story-" + moment.Lane,
                () => OpenLifeSource(entry.Id,StoryKind.All));
            link.Alignment = HorizontalAlignment.Left;
            link.SetMeta("source",entry.Id.Value.ToString());
            link.SetMeta("lane",moment.Lane);
        }
        OverviewLabel(stage,BiographyText("No public nominations in this edition.","В этом зачёте номинаций нет."),17,MutedInk);
    }

    private void AnnualJournalLinks(Container parent,JournalMoment[] options)
    {
        if (options == null || options.Length == 0)
        {
            SeasonLink(parent,BiographyText("My story","Мой путь"),"honours-story",() =>
            {
                _storyOwner = _world.Career.CharacterId;
                _storyFilter = StoryKind.All;
                _storySelection = null;
                ReadPaper(_journalDesk,"career-path");
            });
            return;
        }
        var line = Columns(parent,8);
        var index = new OptionButton { Name="annual-causes", FitToLongestItem=false,
            SizeFlagsHorizontal=SizeFlags.ExpandFill, ClipText=true };
        line.AddChild(index);
        foreach (var choice in options)
        {
            var e = choice.Entry;
            var label = choice.Lane switch
            {
                "Work" => BiographyText("Work schedule","График работы"),
                "People" => BiographyText("Contacts","Знакомые"),
                "Press" => BiographyText("Publication","Публикация"),
                "Match" => BiographyText("Match","Матч"),
                "Group" => BiographyText("Group","Группа"),
                _ => BiographyText("Personal","Личное")
            };
            index.AddItem(MatchDate(e.Date) + "   /   " + label);
            index.SetItemMetadata(index.ItemCount - 1,choice.Lane);
        }
        var open = SeasonLink(line,BiographyText("My story","Мой путь"),"honours-story",
            () => OpenLifeSource(options[index.Selected].Entry.Id,StoryKind.All));
        open.AutowrapMode = TextServer.AutowrapMode.Off;
        open.CustomMinimumSize = new Vector2(116,32);
        open.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        void SetRow(int i)
        {
            index.TooltipText = options[i].Entry.Heading;
            open.SetMeta("source",options[i].Entry.Id.Value.ToString());
        }
        index.ItemSelected += i => SetRow((int)i);
        SetRow(0);
    }

    private void AnnualPayments(Container parent,AnnualWallet wallet)
    {
        if (wallet.LargestReceipt == null && wallet.LargestExpense == null) return;
        var line = new HFlowContainer();
        parent.AddChild(line);
        OverviewLabel(line,BiographyText("Largest entries","Крупные операции"),16,MutedInk).AutowrapMode=TextServer.AutowrapMode.Off;
        void Receipt(FinancialTransaction payment,bool positive)
        {
            if (payment == null) return;
            var caption = MatchDate(payment.Date) + "    " + (positive ? "+" : "−") + Money(Math.Abs(payment.Amount));
            var open = SeasonLink(line,caption,positive ? "annual-paid" : "annual-spent",() =>
            {
                ReadPaper(_journalDesk,"personal-money");
                _showStoryPayment?.Invoke(payment.Id);
            });
            open.TooltipText = (positive ? BiographyText("Largest receipt","Крупнейшее поступление")
                : BiographyText("Largest expense","Крупнейший расход")) + " · " + PersonalPaymentLabel(payment.Category);
            open.SetMeta("transaction",payment.Id.ToString());
        }
        Receipt(wallet.LargestReceipt,true);
        Receipt(wallet.LargestExpense,false);
    }

    private void BuildYearbook(VBoxContainer page,SupporterYearbook book)
    {
        ClearChildren(page);
        var owner = book.Personal ? _world.Characters[_world.Career.CharacterId].Name : GetSelectedOrganization().Name;
        var diary = book.Personal ? PersonalStory(_world.Career) : null;
        var contacts = diary?.Where(e => StoryContact(e).HasValue).GroupBy(e => e.Date.Year)
            .ToDictionary(g => g.Key,g => g.Select(StoryContact).Distinct().Count());
        var milestones = diary?.Select(YearMoment).Where(e => e != null).GroupBy(m => m.Entry.Date.Year)
            .ToDictionary(g => g.Key,g => g.OrderByDescending(m => m.Priority).ThenByDescending(m => m.Entry.Date)
                .DistinctBy(m => m.Lane).ToArray());
        var years = book.Years;
        var year = years.First();
        var comparison = years.Count > 1 ? years[1] : year;
        var scope = HonoursScope.Local;
        var spread = Columns(page,10);
        var sheet = DocumentSurface(spread,"fanzine",Sheet,1.35f,17,14);
        var margin = DocumentSurface(spread,"receipt",Newsprint,1f,16,14);
        var mast = Columns(sheet,12);
        EditorialLabel(mast,BiographyText("From the terraces","Итоги трибун"),34,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var personalPlate = SymbolBlock.Box(mast,"symbol-yearbook-cover");
        var picker = new OptionButton { Name = "honours-year" };
        foreach (var season in years) picker.AddItem(season.ToString());
        mast.AddChild(picker);
        var scopes = new HFlowContainer();
        sheet.AddChild(scopes);
        var stage = ColumnBody(sheet);
        var details = ColumnBody(margin);

        void Refresh(Nomination selectedEntry = null)
        {
            ClearChildren(stage);
            ClearChildren(details);
            var sheetYear = book.Review(year);
            var closed = year < _world.CurrentDate.Year;
            if (book.Personal)
                SymbolBlock.Set(personalPlate,_world.Career.PersonalMark(SymbolContext.Yearbook,
                    closed ? new DateOnly(year,12,31) : _world.CurrentDate),_russian,closed ? new DateOnly(year,12,31) : _world.CurrentDate);
            var bound=book.Personal ? null : _world.GroupEdition(GetSelectedOrganization().Id,year);
            if(!book.Personal)
                SymbolBlock.Set(personalPlate,SymbolRegistry.Resolve(bound?.Plate()),_russian,bound?.Day ?? _world.CurrentDate);
            var previous = comparison == year ? null : book.Review(comparison);
            var rows = book.Edition(year,scope);
            var annual = milestones?.GetValueOrDefault(year);
            bool showDiary = rows.Count == 0 && annual is { Length: > 0 };
            foreach (var tool in scopes.GetChildren().OfType<Button>())
            {
                tool.SetPressedNoSignal(tool.Name.ToString() == "honours-" + scope);
                StyleFixtureTab(tool);
            }
            CareerKicker(stage,(closed ? BiographyText("AWARDS","НАГРАДЫ") : BiographyText("NOMINATIONS","НОМИНАЦИИ")) +
                "    /    " + year + "    ·    " + (closed ? BiographyText("Year closed","Год завершён")
                    : BiographyText("Final after 31 December","Итог после 31 декабря")),Burgundy);
            Rule(stage,Ink,2);
            if (scope == HonoursScope.Regional && book.Region is { } area)
                EditorialLabel(stage,_russian ? area.Ru : area.Name,24,Ink).Name="honours-district";
            YearAlbums(stage,year,book.Personal);
            if(bound!=null && bound.Payment is { } paidIndex)
            {
                var meeting=_world.CommunityEvents.Single(e=>e.Id==bound.Source);
                var legend=bound.Style switch
                {
                    IndexStyle.Country=>BiographyText("Published in Belarus","Страна издания — Беларусь"),
                    IndexStyle.Artwork=>BiographyText("Historical flag of 1991–1995 · cultural insert",
                        "Исторический флаг 1991–1995 годов · культурная вкладка"),
                    IndexStyle.BackPage or IndexStyle.Hall or IndexStyle.Appeal=>EditionStyle(bound.Style),
                    _=>BiographyText("Text edition","Текстовый выпуск")
                };
                BoldLabel(stage,legend+"   /   "+BiographyText("Story evening","Вечер историй")+" · "+
                    MatchDate(meeting.EventDate),18,Ink).Name="imprint-caption";
                var links=new HFlowContainer();
                stage.AddChild(links);
                RoomLink(links,BiographyText("Panel decision","Решение совета"),()=>OpenArchiveRecord(bound.Entry().Id)).Name="imprint-authority";
                RoomLink(links,BiographyText("Printing","Печать")+"   /   "+Money(bound.Price()),()=>
                {
                    OpenAccounts("receipts");
                    FocusPayment(paidIndex);
                }).Name="imprint-receipt";
            }
            if (book.Personal && scope == HonoursScope.Local)
            {
                AnnualSportingFigures(stage,closed ? new DateOnly(year,12,31) : _world.CurrentDate);
                AnnualPractice(stage,year);
                AnnualSectionTickets(stage,year);
            }
            else if (!book.Personal && scope==HonoursScope.Local) AnnualHallPrints(stage,book,year);
            if (rows.Count==0 && !book.Personal && scope==HonoursScope.Local &&
                book.HallBook(year).FirstOrDefault(h=>h.Citation!=null)?.Citation is { } pair)
            {
                var layout=Columns(stage,20);
                var drawing=_simulator.GetStandDesign(pair.Second.Design);
                var revision=drawing.Revisions.Single(r=>r.Number==pair.Second.Revision);
                var art=ReadRevisionProof(drawing,revision);
                var picture=new GridContainer { Name="hall-credit-art",SizeFlagsVertical=SizeFlags.ShrinkCenter,
                    AccessibilityName=drawing.Name+"   /   r"+revision.Number };
                picture.AddThemeConstantOverride("v_separation",1);
                picture.AddThemeConstantOverride("h_separation",1);
                layout.AddChild(picture);
                DrawCultureGrid(picture,art.Terms.Pattern,(y,x)=>art.Letters[y,x],Math.Min(32,Math.Min(390/revision.Columns,196/revision.Rows)));
                var sheets=ColumnBody(layout);
                CareerKicker(sheets,BiographyText("SOCIETY COMMENDATION","ОТМЕТКА СПОРТОБЩЕСТВА"),Burgundy);
                EditorialLabel(sheets,BiographyText("Two halls","Два зала"),26,Ink);
                foreach (var show in new[]{pair.First,pair.Second})
                {
                    var game=SportingSociety.For(_world,_world.Organizations[show.Owner].ClubId).Fixture(_world.RandomSeed,show.Game,show.Day);
                    var record=show.Evidence(game,true).Id;
                    RoomLink(sheets,MatchDate(show.Day)+"   /   "+game.Section.Hall,()=>OpenArchiveRecord(record))
                        .Name="hall-citation-"+show.Game;
                }
            }
            else if (showDiary) PrivateHighlights(stage,annual);
            else if (rows.Count == 0)
            {
                MemberPrint(stage,"year-blank",TerraceKitArt.Photo("world_ground_gate"),year.ToString(),
                    BiographyText("No nominations","Без номинаций"),175);
                OverviewLabel(stage,scope == HonoursScope.Members
                    ? BiographyText("Away trips, completed projects, work shown or distributed under a name and restored banners count here.",
                        "Здесь учитываются выезды, завершённые дела, показанные или розданные авторские работы и возвращённые баннеры.")
                    : BiographyText("Completed displays, coordinated songs, community and sports events, or a visit under an exchange qualify.",
                        "Учитываем полные перформансы, слаженное пение, состоявшиеся встречи, турниры и визиты по обмену."),19,Ink);
            }
            else
            {
                var index = NewList(Math.Min(224,Math.Max(63,rows.Count * 38 + 12)));
                index.Name = "honours-index";
                StyleRegisterIndex(index);
                stage.AddChild(index);
                foreach (var row in rows)
                {
                    var name = row.Contributor is { } person ? _world.Characters[person].Name : _world.Organizations[row.Group].Name;
                    var status = row.Awarded ? BiographyText("Winner","Лауреат") : BiographyText("Nominee","Номинант");
                    var line = $"{status}   /   {AwardTitle(row.Category)}   ·   {name}";
                    int ordinal = index.AddItem(line);
                    index.SetItemMetadata(ordinal,row.Category.ToString());
                    index.SetItemTooltip(ordinal,line);
                }
                var exhibit = ColumnBody(stage);
                void Inspect(int position,int number)
                {
                    ClearChildren(exhibit);
                    var candidate = rows[position];
                    var proof = candidate.Evidence[number];
                    var fixture = _world.Fixtures.FirstOrDefault(g => g.Id == proof.Fixture);
                    var art = fixture == null ? TerraceKitArt.Photo("hq_native") :
                        StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(fixture)?.Value));
                    var title = AwardSource(proof);
                    MemberPrint(exhibit,"honours-proof",art,LongDate(proof.Day) + "   /   " + AwardTitle(candidate.Category),
                        string.IsNullOrEmpty(title) && fixture != null ? FixtureLabel(fixture) : title,174,30);
                    var score = AnnualDrawing(exhibit,book,proof);
                    var metric = candidate.Category switch
                    {
                        Distinction.Reliability => BiographyText($"Days fully staffed · {candidate.Merit}",$"Дней с полным составом · {candidate.Merit}"),
                        Distinction.AnnualHost => BiographyText($"Best run · {candidate.Merit} seasons",$"Лучшая серия · сезонов подряд {candidate.Merit}"),
                        Distinction.PrintDuel => BiographyText($"Best print · {candidate.Merit}/100",$"Лучший оттиск · {candidate.Merit}/100"),
                        Distinction.TargetCup => BiographyText($"Best round · {candidate.Merit} of 6",$"Лучший раунд · {candidate.Merit} из 6"),
                        Distinction.TravelStories => BiographyText($"Past grounds per speaker · {candidate.Merit}%",$"Стадионы на рассказчика · {candidate.Merit}%"),
                        Distinction.Sport => BiographyText($"Best place · {5 - candidate.Merit} of 4",$"Лучшее место · {5 - candidate.Merit} из 4"),
                        Distinction.SmallCrew or Distinction.LargeCrew => BiographyText($"Best quality · {candidate.Merit}/100",$"Лучшее качество · {candidate.Merit}/100"),
                        _ => BiographyText($"Distinct days · {candidate.Merit}",$"Дней участия · {candidate.Merit}")
                    };
                    if (candidate.Category==Distinction.AnnualHost)
                        OverviewLabel(score,BiographyText($"Annual editions · {proof.Quality}. Only the receiving stand qualifies.",
                            $"Встреч подряд по годам · {proof.Quality}. В зачёте только принимающая сторона."),17,Ink);
                    else if (candidate.Category==Distinction.PrintDuel)
                    {
                        var contest=_world.InternationalPrograms.Single(p=>p.Festival?.Result?.Record==proof.Source);
                        FestivalEntryPrint(score,contest,contest.OrganizerId==candidate.Group,15);
                    }
                    else if (candidate.Category is Distinction.TargetCup or Distinction.TravelStories)
                        OverviewLabel(score,candidate.Category==Distinction.TargetCup
                            ? BiographyText($"Hits · {proof.Quality} of 6 · two players",$"Попадания · {proof.Quality} из 6 · два участника")
                            : BiographyText($"Distinct past grounds per speaker · {proof.Quality}% · {proof.Crew} speakers",
                                $"Разные стадионы на рассказчика · {proof.Quality}% · участников {proof.Crew}"),17,Ink);
                    else if (proof.Quality is { } quality)
                        OverviewLabel(score,(candidate.Evidence.Count > 1 ?
                            BiographyText($"On display · {quality}/100   /   ",$"На трибуне · {quality}/100   /   ") : "") +
                            BiographyText($"Required crew · {proof.Crew}",$"Требовалось участников · {proof.Crew}"),17,Ink);
                    if (proof.Established is { } founding)
                        OverviewLabel(score,BiographyText("First established","Начало традиции")+"   /   "+LongDate(founding),17,Ink);
                    BoldLabel(score,metric + "   /   " + BiographyText($"Earlier wins · {candidate.PreviousWins}",
                        $"Побед прежде · {candidate.PreviousWins}"),18,Burgundy).Name = "honours-score";
                    if (fixture != null && !string.IsNullOrEmpty(title))
                        OverviewLabel(score,FixtureLabel(fixture),18,Ink);
                    if (candidate.Category == Distinction.Reliability)
                        OverviewLabel(exhibit,BiographyText(
                            "At least three paid dates across two months. Every event met its staffing target.",
                            "От трёх оплаченных дат за два разных месяца или больше. На каждую встречу собрали нужный состав."),
                            17,Ink).Name="honours-run";
                    if (candidate.PreviousWins > 0)
                    {
                        var prior = book.PriorTitles(year,scope,candidate).First();
                        SeasonLink(exhibit,BiographyText($"Previous title · {prior}",$"Предыдущая победа · {prior}"),
                            "honours-prior",() =>
                            {
                                comparison = year;
                                year = prior;
                                picker.Select(years.ToList().IndexOf(year));
                                Refresh(candidate);
                            });
                    }
                    if (scope == HonoursScope.International && closed &&
                        !rows.Any(n => n.Category == candidate.Category && n.Awarded))
                        OverviewLabel(exhibit,BiographyText("No award · only one country represented in this category.",
                            "Награда не присуждена. В этой номинации представлена одна страна."),17,Burgundy).Name="honours-withheld";
                    else if (scope == HonoursScope.International)
                        OverviewLabel(exhibit,BiographyText("A category needs projects from two countries for an award.",
                            "Для награды в номинации нужны проекты хотя бы из двух стран."),17,MutedInk);
                    var evidence = Columns(exhibit,12);
                    if (candidate.Evidence.Count > 1)
                    {
                        var select = new OptionButton { Name = "honours-sources" };
                        foreach (var source in candidate.Evidence) select.AddItem(LongDate(source.Day));
                        select.Select(number);
                        select.ItemSelected += n => Inspect(position,(int)n);
                        evidence.AddChild(select);
                    }
                    if (!book.Personal)
                    {
                        var source = SeasonLink(evidence,BiographyText("Read the record","Читать запись"),"honours-record",
                            () => OpenArchiveRecord(proof.Source));
                        source.SetMeta("source",proof.Source.Value.ToString());
                    }
                    else if (fixture != null && _simulator.HasAttended(_world.Career.CharacterId,fixture.Id))
                        SeasonLink(evidence,BiographyText("My stamp","Мой штамп"),"honours-stamp",() =>
                        {
                            ReadPaper(_journalDesk,"travel-book");
                            _showStoryStamp?.Invoke(fixture.Id);
                        });
                    if (scope == HonoursScope.Members && candidate.Contributor is { } member)
                        MemberServiceTrail(exhibit,candidate.Group,member,sheetYear.Through);
                }
                index.ItemSelected += i => Inspect((int)i,0);
                int selected = selectedEntry == null ? 0 : rows.ToList().FindIndex(n =>
                    n.Category == selectedEntry.Category && n.Group == selectedEntry.Group && n.Contributor == selectedEntry.Contributor);
                index.Select(selected);
                index.EnsureCurrentIsVisible();
                Inspect(selected,0);
            }

            if(scope==HonoursScope.Members && !book.Personal) HistoryOfMembers(details,book,sheetYear.Through);
            EditorialLabel(details,owner,27,Ink);
            OverviewLabel(details,LongDate(sheetYear.From) + " — " + LongDate(sheetYear.Through),18,Burgundy);
            var compare = Columns(details);
            BoldLabel(compare,years.Count > 1 ? BiographyText("Compare with","Сравнить с") : BiographyText("Coverage","Период"),17,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (years.Count > 1)
            {
                var other = new OptionButton { Name = "honours-reference" };
                var alternatives = years.Where(y => y != year).ToArray();
                foreach (var season in alternatives) other.AddItem(season.ToString());
                other.Select(Array.IndexOf(alternatives,comparison));
                other.ItemSelected += i => { comparison = alternatives[(int)i]; Refresh(); };
                compare.AddChild(other);
            }
            else BoldLabel(compare,BiographyText("First year","Первый год"),17,MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
            if (previous != null && (!sheetYear.FullYear || !previous.FullYear))
                OverviewLabel(details,BiographyText("Partial year in this comparison. Totals cover recorded days only.",
                    "Есть неполный год. Сравниваются только записанные дни."),17,MutedInk);
            Rule(details,Ink,2);
            HBoxContainer Stat(string label,Func<YearFigures,string> field) =>
                PrintLine(details,label,field(sheetYear) + (previous == null ? "" : "    /    " + field(previous)));
            if (book.Personal) AnnualBylines(details,book,year);
            if (previous != null && (!sheetYear.FullYear || !previous.FullYear))
                Stat(BiographyText("Days recorded","Дней в отчёте"),
                    v => (v.Through.DayNumber - v.From.DayNumber + 1).ToString()).Name="annual-days";
            Stat(BiographyText("Calendar year","Календарный год"),v => v.From.Year.ToString());
            Stat(book.HallBook(year).Count>0 || book.Personal && _world.Career.SectionPasses?.Count>0
                ? BiographyText("Football · away","Футбол · выезды") : BiographyText("Visits · away","Матчи · выезды"),v => $"{v.Visits} · {v.Away}");
            Stat(BiographyText("Completed projects","Завершено дел"),v => v.Projects.ToString());
            Stat(BiographyText("Published","Публикации"),v => v.Publications.ToString()).Name="yearbook-publications";
            if (book.Personal)
            {
                Stat(BiographyText("Group duties","Поручения"),v => v.Duties.ToString());
                Stat(BiographyText("Shared activities · contacts","Общие дела · знакомые"),
                    v => $"{v.Contacts} · {contacts.GetValueOrDefault(v.From.Year)}").Name="annual-contacts";
                if (!showDiary) AnnualJournalLinks(details,annual);
            }
            else
            {
                Stat(BiographyText("Joined · left","Пришли · ушли"),v =>
                    v.IncompleteRoster ? "—" : $"{v.Admissions} · {v.Departures}").Name="yearbook-movement";
                Stat(BiographyText("Leadership and role changes","Смена лидеров и ролей"),
                    v => v.IncompleteRoster ? "—" : v.Duties.ToString());
                if (sheetYear.IncompleteRoster || previous?.IncompleteRoster == true)
                    OverviewLabel(details,BiographyText("— Some role records could not be classified.",
                        "— Часть изменений состава не удалось определить."),17,MutedInk);
                Stat(BiographyText("Banners, displays and songs","Баннеры, показы и песни"),v => v.CreativeUses.ToString()).Name="yearbook-creative";
                GroupReading(details,book,year);
            }
            Rule(details,RuleInk,1);
            if (book.Personal)
                Stat(BiographyText("Opening funds","На начало периода"),v => Money(book.Wallet(v.From.Year).Opening)).Name="annual-opening";
            Stat(BiographyText("Money in","Приход"),v =>
            {
                var income = book.Wallet(v.From.Year)?.Receipts ?? v.Income;
                return income == 0 ? "0" : "+" + Money(income);
            });
            Stat(BiographyText("Money out","Расход"),v => v.Expenses == 0 ? "0" : "−" + Money(v.Expenses)).Name="yearbook-expenses";
            if (book.Personal)
            {
                Stat(BiographyText("Closing funds","На конец периода"),v => Money(book.Wallet(v.From.Year).Closing)).Name="annual-closing";
                AnnualPayments(details,book.Wallet(year));
            }
            CareerKicker(details,BiographyText("PUBLIC PROJECTS","ОТКРЫТЫЕ ПРОЕКТЫ"),Burgundy);
            Stat(BiographyText("At the club","У клуба"),v => v.ClubProjects.ToString());
            Stat(AtlasCityLabel(book.Locality),v => v.LocalProjects.ToString());
            if (book.Region is { } district)
                Stat(_russian ? district.Ru : district.Name,v => v.RegionProjects.ToString()).Name="yearbook-region";
            if (book.Country != null)
                Stat(_russian && book.CountryRu != null ? book.CountryRu : PassportCountry(book.Country),
                    v => v.CountryProjects.ToString()).Name="yearbook-country";
            void Clipping(bool regional)
            {
                if (book.PublicHighlight(year,regional) is not { } item) return;
                var areaLabel = regional ? BiographyText("Around the region","В регионе") : BiographyText("Club","Клуб");
                var title = areaLabel + "   /   " + MatchDate(item.Evidence[0].Day) + "   ·   " + AwardTitle(item.Category);
                var action = SeasonLink(details,title,regional ? "yearbook-peer" : "yearbook-club",() =>
                {
                    scope = regional ? HonoursScope.Regional : HonoursScope.Local;
                    Refresh(item);
                });
                action.SetMeta("source",item.Evidence[0].Source.Value.ToString());
                action.TooltipText = _world.Organizations[item.Group].Name + "   /   " + AwardSource(item.Evidence[0]);
            }
            Clipping(false);
            if (book.Region != null) Clipping(true);
            Rule(details,Ink,2);
            if (book.Personal)
            {
                if (book.Correspondence(year) is { } review)
                {
                    if (review.Highlight is { } fixture && review.Day is { } date)
                    {
                        var headline = BiographyText($"Board posts · {review.Shared}    Letters · {review.Letters}",
                            $"Записи на доске · {review.Shared}    Письма · {review.Letters}");
                        var clipping = SeasonLink(details,headline + "    /    " + MatchDate(date),"honours-clipping",() =>
                        {
                            SelectReporter(_world.Career);
                            _pressFixture = fixture;
                            ReadPaper(_journalDesk,"reporting");
                        });
                        clipping.SetMeta("source",review.Source.Value.Value.ToString());
                    }
                    if (review.Issue != null)
                        OverviewLabel(details,BiographyText($"Copies handed out · {review.HandedOut}. Most read · {review.MostRead} ({review.Readers}).",
                            $"Роздано · {review.HandedOut}. Больше всего читателей · {review.MostRead} ({review.Readers})."),18,Ink);
                }
                if (book.IndependentSales(year) is { } sales)
                {
                    var summary=BiographyText($"Stall sales · {sales.Copies} copies across {sales.Issues} issues",
                        $"Продажи со стойки · {sales.Copies} экз. за год · выпусков {sales.Issues}");
                    BoldLabel(details,summary,17,Ink).Name="honours-sales";
                    if (sales.JointCopies>0)
                        OverviewLabel(details,BiographyText($"With a joint cover · {sales.JointCopies}",
                            $"Совместная обложка · {sales.JointCopies} экз."),16,MutedInk);
                    var leader=sales.Tied>1 ? BiographyText($"Joint lead ({sales.Tied})",$"Выпусков с равным результатом · {sales.Tied}") :
                        BiographyText("Most copies sold","Больше всего продаж");
                    var link=SeasonLink(details,$"{leader}   /   {sales.Best}   ·   {sales.Title}","honours-stall",()=>
                    {
                        SelectReporter(_world.Career);
                        _pressFixture=sales.Fixture;
                        _annualSale=sales.Receipt;
                        ReadPaper(_journalDesk,"reporting");
                    });
                    link.SetMeta("source",sales.Receipt.Value.ToString());
                }
            }
            else
            {
                var group = GetSelectedOrganization().Id;
                var decision = _world.History.LastOrDefault(h => h.Date.Year == year &&
                    h.Type is "LeadershipSuccession" or "PolicySettled" or "OrganizationSplit" &&
                    h.RelatedEntityIds.Contains(group.Value) && _simulator.IsHistoryVisibleTo(h,group));
                if (decision != null)
                    SeasonLink(details,MatchDate(decision.Date) + "   /   " + ArchiveKind(decision.Type),
                        "honours-decision",() => OpenArchiveRecord(decision.Id));
                RoomLink(details,BiographyText("League and finances","Лига и касса"),() => OpenAccounts("comparison"));
            }
        }
        foreach (var option in book.Scopes)
        {
            var name = option switch
            {
                HonoursScope.Regional => BiographyText("Region","Регион"),
                HonoursScope.Local => AtlasCityLabel(book.Locality),
                HonoursScope.National => BiographyText("National","Страна"),
                HonoursScope.International => BiographyText("International","Мир"),
                _ => BiographyText("Members only","Внутри группы")
            };
            var button = AddButton(scopes,name,() => { scope = option; Refresh(); });
            button.ToggleMode = true;
            button.TooltipText = name;
            button.Name = "honours-" + option;
        }
        picker.ItemSelected += i =>
        {
            year = years[(int)i];
            if (comparison == year) comparison = years.FirstOrDefault(y => y != year,year);
            Refresh();
        };
        Refresh();
    }
}
