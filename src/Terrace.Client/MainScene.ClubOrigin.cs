using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string ClubReasonText(ClubReason why) => why switch
    {
        ClubReason.Hometown => BiographyText("My hometown club","Клуб родного города"),
        ClubReason.Chosen => BiographyText("My own choice","Личный выбор"),
        ClubReason.FormerTown => BiographyText("The club I kept after moving","Мой клуб после переезда"),
        _ => BiographyText("A family tradition","Семейная традиция")
    };

    private void OriginCard(VBoxContainer holder,PersonalCareer career)
    {
        if (!career.IsPersonalMode) return;
        if (career.Origin is { } recorded)
        {
            RoomLink(holder,ClubReasonText(recorded.Reason)+" · "+OverviewDate(recorded.On),
                ()=>OpenLifeSource(recorded.Record)).Name="origin-source";
            return;
        }
        if (_simulator.PreviewClubOrigin(ClubReason.Chosen) == null) return;
        var options = new VBoxContainer { Visible=false };
        var opener = RoomLink(holder,BiographyText("Why this club?","Почему этот клуб?"),()=>
        {
            options.Visible=!options.Visible;
            if (options.Visible) FocusCareer("origin-reason");
        });
        opener.Name="origin-open";
        holder.AddChild(options);
        var actor = _world.Characters[career.CharacterId];
        var city = _world.Clubs[actor.ClubAffinity].City;
        PrintLine(options,BiographyText("Club city","Город клуба"),AtlasCityLabel(city));
        PrintLine(options,BiographyText("Living in","Место жительства"),AtlasCityLabel(actor.Locality ?? city));
        var offers = new[]{ClubReason.Hometown,ClubReason.Chosen,ClubReason.Family}
            .Select(_simulator.PreviewClubOrigin)
            .Concat(Enumerable.Range(0,career.CurrentDescription.PreviousHomes?.Length??0).Select(_simulator.PreviewFormerTown))
            .Where(e=>e!=null).ToArray();
        var reasons = new OptionButton { Name="origin-reason", SizeFlagsHorizontal=SizeFlags.ExpandFill };
        options.AddChild(reasons);
        reasons.AddItem(BiographyText("Choose a memory","Выбрать воспоминание"));
        foreach (var claim in offers)
        {
            var title=ClubReasonText(claim.Reason);
            if (claim.FormerTown?.Address(career) is { } past)
                title=$"{past.City} · {past.From}–{past.Until} / "+BiographyText("Kept my club","Сохраняю клуб");
            reasons.AddItem(title);
        }
        reasons.FitToLongestItem=false;
        reasons.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
        var free = _simulator.PersonalFreeHours(_world.CurrentDate);
        var words = OverviewLabel(options,"",17,MutedInk);
        var save = RoomLink(options,BiographyText("Record once · 1 h","Записать один раз · 1 ч"),()=>
        {
            if (reasons.Selected<=0 || reasons.Selected>offers.Length) return;
            var picked=offers[reasons.Selected-1];
            RunCareerAction(()=>ClubReasonText(_simulator.RecordClubOrigin(picked).Reason),"origin-source");
        });
        save.Name="origin-save";
        void Preview(long index)
        {
            save.Disabled=index==0 || free<1;
            var why = index == 0 ? (ClubReason?)null : offers[(int)index-1].Reason;
            words.Text = why switch
            {
                ClubReason.Family => BiographyText("Spending an away match at home can open up another family interest.",
                    "Если провести выездной матч дома, можно узнать о другой семейной симпатии."),
                ClubReason.FormerTown => BiographyText(
                    "Record one earlier home. Following a return match with family can bring back interest in a club from that town. No away visit is recorded.",
                    "Выберите прежний дом. Если провести ответный матч с близкими, можно вспомнить клуб из того города. Штампа за выезд не будет."),
                ClubReason.Hometown => BiographyText($"My hometown is {AtlasCityLabel(city)}. My address stays the same.",
                    $"Мой родной город — {AtlasCityLabel(city)}. Место жительства останется прежним."),
                ClubReason.Chosen => BiographyText("I chose this side myself, wherever I live.",
                    "Место жительства не влияет на мой выбор клуба."),
                _ => BiographyText("Private entry. Your main club stays the same.",
                    "Личная запись. Основной клуб останется прежним.")
            };
            if (why==ClubReason.FormerTown && offers[(int)index-1].FormerTown?.Address(career) is { } address)
                words.Text=$"{address.City}, {address.Country} · {address.From}–{address.Until}   /   "+words.Text;
            if (why!=ClubReason.FormerTown && !offers.Any(e=>e.Reason==ClubReason.Family)) words.Text += BiographyText(" A family visit unlocks a family memory.",
                " Для семейной истории сначала проведите время с близкими.");
            if (free<1) words.Text += BiographyText(" No free hour today."," Сегодня нет свободного часа.");
        }
        reasons.ItemSelected+=Preview;
        Preview(0);
    }

    private void OriginStory(VBoxContainer note,HFlowContainer links,PersonalCareer career,ClubOrigin origin)
    {
        var team = _world.Clubs[origin.Primary];
        var row=Columns(note,10);
        ClubPrint(row,team,60);
        var body=ColumnBody(row);
        BoldLabel(body,team.Name,20,Ink);
        OverviewLabel(body,ClubReasonText(origin.Reason),18,Burgundy);
        var actor = _world.Characters[career.CharacterId];
        PrintLine(note,origin.Reason==ClubReason.Hometown ? BiographyText("Hometown","Родной город") :
            BiographyText("Club city","Город клуба"),AtlasCityLabel(team.City));
        PrintLine(note,BiographyText("Living in now","Сейчас живу"),AtlasCityLabel(actor.Locality ?? team.City));
        if (origin.FormerTown is { } reference && reference.Address(career) is { } address)
        {
            OverviewLabel(note,$"{address.City}, {address.Country} · {address.From}–{address.Until}",18,Burgundy).Name="origin-address";
            RoomLink(links,BiographyText("Earlier homes","Прежние адреса"),()=>OpenLifeSource(reference.Page)).Name="origin-page";
        }
        var stamp=OtherStamp(career,origin.Home);
        RoomLink(links,BiographyText("Home stamp","Домашний штамп"),()=>
        {
            VisitStorySource("travel-book");
            _showStoryStamp?.Invoke(stamp.FixtureId);
        }).Name="origin-stamp";
        if (origin.Visit is { } visit)
        {
            var date=MatchDate(career.Activities.Single(a=>a.RecordId==visit).On);
            RoomLink(links,BiographyText("Family visit · ","Встреча с близкими · ")+date,()=>OpenLifeSource(visit)).Name="origin-family";
        }
    }

    private string PortDecisionTitle(PortLoyalty story,EventId id)=>story.Change is { } move && move.Record==id
        ? BiographyText("My new club · ","Мой новый клуб · ")+_world.Clubs[move.Next].Name
        : BiographyText("A gathering at Harbour Field","Встреча на Harbour Field");

    private void PortDecisionStory(VBoxContainer note,HFlowContainer links,PortLoyalty story,EventId id)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var match=_world.Fixtures.Single(f=>f.Id==story.LastMatch);
        var result=match.Result.Value;
        BoldLabel(note,"Northport Athletic   /   "+MatchDate(match.Date),18,Burgundy).Name="port-life-proof";
        OverviewLabel(note,$"{FixtureLabel(match)}   {result.HomeGoals}–{result.AwayGoals}",18,Ink);
        if (story.Change is { } change && id==change.Record)
        {
            var bid=HarbourBid.Bids().Single(b=>b.Club==change.Next);
            OverviewLabel(note,CharterLine(bid),18,Ink);
            OverviewLabel(note,T("I chose "+bid.ClubName+". My old tickets and membership history stayed with Northport Athletic.",
                "Теперь болею за "+bid.ClubName+". Прежние билеты и история участия сохранились за Northport Athletic."),18,Ink);
            RoomLink(links,PortDecisionTitle(story,story.Memory),()=>OpenLifeSource(story.Memory)).Name="port-original";
        }
        else OverviewLabel(note,T("We met at the old ground to remember the final game. I still support Northport Athletic.",
            "На старом поле мы вспоминали последний матч. Я по-прежнему болею за Northport Athletic."),18,Ink);
    }

    private void PortChoiceCard(VBoxContainer page,PersonalCareer career)
    {
        if (!career.IsPersonalMode || _world.NorthportLease is not { Ruling.Renewed:false } file ||
            _world.Characters[career.CharacterId].ClubAffinity!=file.Club) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var note=DocumentSurface(page,"ticket",Sheet,1,14,9);
        BoldLabel(note,"NORTHPORT ATHLETIC   /   "+MatchDate(file.Hearing()),19,Burgundy).Name="port-life";
        if (career.Port is not { } story)
        {
            OverviewLabel(note,T("The club dissolved. Its supporters still meet at Harbour Field to remember the final match.",
                "Клуб распущен. Болельщики собираются на Harbour Field, чтобы вспомнить последний матч."),18,Ink);
            var remember=AddButton(note,T("Go to the gathering · 2 h","Пойти на встречу · 2 ч"),()=>RunCareerAction(()=>
            {
                var record=_simulator.RememberPort();
                return PortDecisionTitle(record,record.Memory);
            },"port-memory"));
            remember.Name="port-remember";
            SetAvailability(remember,_simulator.CanRememberPort() ? null : T("Keep two hours free today.","Нужны два свободных часа сегодня."));
            return;
        }
        RoomLink(note,PortDecisionTitle(story,story.Memory)+"   /   "+MatchDate(story.Gathering),
            ()=>OpenLifeSource(story.Memory)).Name="port-memory";
        if (story.Change is { } change)
        {
            RoomLink(note,PortDecisionTitle(story,change.Record)+"   /   "+MatchDate(change.Day),
                ()=>OpenLifeSource(change.Record)).Name="port-new";
            return;
        }
        OverviewLabel(note,T("My club is still Northport Athletic. I can keep its history alive without fixtures.",
            "Мой клуб по-прежнему Northport Athletic. Даже без матчей я могу хранить его историю."),18,Ink);
        if (career.IsRetired || _world.PortRegistrations.Count==0) return;
        foreach (var registration in _world.PortRegistrations)
            OverviewLabel(note,_world.Clubs[registration.Club].Name+"   /   "+
                CharterLine(HarbourBid.Bids().Single(b=>b.Club==registration.Club)),17,MutedInk);
        if (story.Gathering==_world.CurrentDate)
        {
            OverviewLabel(note,T("Take the night to think. You can choose a successor from tomorrow.",
                "Можно подумать до завтра. Сменить клуб можно в любой из следующих дней."),17,Burgundy);
            return;
        }
        if (_world.Organizations.Values.FirstOrDefault(o=>o.Members.TryGetValue(career.CharacterId,out var s) &&
            WorldState.IsCurrentMember(s)) is { } old)
        {
            OverviewLabel(note,T("Only leave your group if you want to move on. You cannot rejoin it.",
                "Выходить из группы стоит только ради смены клуба. Вступить повторно нельзя."),17,Burgundy);
            var choice=_simulator.PersonalProgressionChoices(old.Id).FirstOrDefault(c=>c.Kind==CareerCommitmentKind.Resign);
            if (choice==null) return;
            var exit=RoomLink(note,T("Leave ","Выйти из ")+old.Name+"   /   "+T("1 h","1 ч"),()=>RunCareerAction(()=>
            {
                _simulator.DoCareerChoice(CareerCommitmentKind.Resign,old.Id);
                return T("Membership ended. Your club is unchanged.","Вы вышли из группы. Ваш клуб остался прежним.");
            },"port-memory"));
            exit.Name="port-resign";
            SetAvailability(exit,choice.UnavailableReason==null ? null : T("Check your role and free hours.","Проверьте роль и свободные часы."));
            return;
        }
        OverviewLabel(note,T("You can change your primary club once. Membership requires a separate application.",
            "Сменить основной клуб можно один раз. Для вступления в группу нужна отдельная заявка."),17,Burgundy);
        foreach (var filing in _world.PortRegistrations)
        {
            var target=_world.Clubs[filing.Club].Name;
            if(_world.ClubDissolved(filing.Club,_world.CurrentDate))
            {
                OverviewLabel(note,target+" · "+T("registration ended","регистрация закрыта"),17,Burgundy);
                continue;
            }
            var sign=AddButton(note,T("Choose ","Выбрать ")+target+"   /   "+T("1 h","1 ч"),()=>RunCareerAction(()=>
            {
                var response=_simulator.ChangePort(filing);
                return PortDecisionTitle(career.Port,response.Record);
            },"port-new"));
            sign.Name=filing.Claim==HarbourClaim.Dockers ? "port-tideway" : "port-ink";
            SetAvailability(sign,_simulator.CanChangePort(filing) ? null : T("Check your free time and the club's registration.",
                "Проверьте свободное время и регистрацию клуба."));
        }
    }

    private string ContinuityTitle(ClubContinuity item)=>item.Ticket==null ?
        BiographyText("I kept the members’ story","Сохраняю память о старом клубе") :
        BiographyText("I stayed with the team","Остаюсь с командой");

    private void TransferFacts(VBoxContainer note,ClubContinuity entry)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var change=_world.ClubTransitions.Single(t=>t.TransferId==entry.Transfer);
        var next=_world.Fixtures.Single(f=>f.Id==entry.Next);
        var team=_world.Clubs[entry.Club].Name;
        BoldLabel(note,team+"    /    "+MatchDate(change.TransferOn),20,Burgundy).Name="continuity-club";
        OverviewLabel(note,T("The members’ trust handed control to ","Фонд членов клуба передал управление ")+change.IncomingOwner+".",18,Ink);
        OverviewLabel(note,T("The registered club, name and domestic league place stayed the same.",
            "Юрлицо, название и место в национальной лиге сохранились."),18,Ink);
        var suspended=_world.ClubCompetitionSuspended(entry.Club,entry.On);
        PrintLine(note,T("International licence on ","Международная лицензия на ")+OverviewDate(entry.On),
            suspended ? T("Suspended","Приостановлена") : T("Cleared","Действует"));
        PrintLine(note,T("First home game","Первая игра дома"),MatchDate(next.Date)+"   /   "+_world.Clubs[next.AwayClubId].Name);
    }

    private void ContinuityCard(VBoxContainer host,PersonalCareer career)
    {
        if (!career.IsPersonalMode || _world.ClubTransitions.Count==0) return;
        if (career.Continuity is { } entry)
        {
            RoomLink(host,ContinuityTitle(entry)+"   /   "+OverviewDate(entry.On),()=>OpenLifeSource(entry.Record)).Name="continuity-source";
            return;
        }
        if (_simulator.FirstHomeDecision() is not { } choice) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var slip=DocumentSurface(host,"ticket",Sheet,1,14,9);
        TransferFacts(slip,choice.Choice);
        var stamp=OtherStamp(career,choice.Choice.Home);
        var old=_world.Fixtures.Single(f=>f.Id==stamp.FixtureId);
        var result=old.Result.Value;
        var opponent=_world.Clubs[old.AwayClubId].Name;
        OverviewLabel(slip,T($"Your last home game before the handover · {MatchDate(stamp.Date)} · {opponent} {result.HomeGoals}–{result.AwayGoals}.",
            $"Ваш последний матч дома до смены владельца · {MatchDate(stamp.Date)} · {opponent} {result.HomeGoals}–{result.AwayGoals}."),18,Ink);
        OverviewLabel(slip,T("This choice is yours alone. You keep your group membership.",
            "Это личное решение. Членство в группе сохранится."),17,MutedInk);
        void Answer(bool team)=>RunCareerAction(()=>ContinuityTitle(_simulator.DecideFirstHome(choice,team)),"continuity-source");
        var archive=RoomLink(slip,T("Write down that day · 2 h now · miss this game",
            "Записать воспоминание · 2 ч сейчас · пропустить матч"),()=>Answer(false));
        archive.Name="continuity-archive";
        SetAvailability(archive,choice.CanArchive?null:T("Two free hours needed","Нужны два свободных часа"));
        var cost=Money(choice.Admission.Cost);
        var back=RoomLink(slip,T($"Stay with the team · buy ticket for {cost}",$"Остаться с командой · купить билет за {cost}"),()=>Answer(true));
        back.Name="continuity-back";
        var reason=CareerRestrictionText(choice.Admission.UnavailableReason);
        SetAvailability(back,reason);
        if (reason!=null) OverviewLabel(slip,reason,17,Burgundy);
        if (!choice.CanArchive) OverviewLabel(slip,T("Writing takes two free hours today.","Для записи нужны два свободных часа сегодня."),17,Burgundy);
    }

    private void ContinuityStory(VBoxContainer note,HFlowContainer links,PersonalCareer career,ClubContinuity entry)
    {
        TransferFacts(note,entry);
        var stamp=OtherStamp(career,entry.Home);
        var original=_world.Fixtures.Single(f=>f.Id==stamp.FixtureId);
        var score=original.Result.Value;
        PrintLine(note,MatchDate(stamp.Date),_world.Clubs[original.AwayClubId].Name+$"    {score.HomeGoals}–{score.AwayGoals}");
        var text=entry.Ticket==null ?
            BiographyText("I want to remember the stand as we knew it. I’m sitting out the first home game under the new owner.",
                "Сохраняю в дневнике тот день на трибуне старого клуба. На первую игру дома при новом владельце не иду.") :
            BiographyText("The team is still mine. I bought a ticket under the new owner.",
                "Это по-прежнему моя команда. У меня билет на первую игру при новом владельце.");
        OverviewLabel(note,text,18,Ink).Name="continuity-words";
        RoomLink(links,stamp.Ground+"   /   "+MatchDate(stamp.Date),()=>
        {
            VisitStorySource("travel-book");
            _showStoryStamp?.Invoke(stamp.FixtureId);
        }).Name="continuity-stamp";
        if (entry.Ticket is { } ticket)
            RoomLink(links,BiographyText("My ticket","Мой билет"),()=>OpenLifeSource(ticket,StoryKind.Matches)).Name="continuity-ticket";
    }
}
