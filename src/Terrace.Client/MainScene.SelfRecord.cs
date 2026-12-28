using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private int _profileLeaf;
    private CivicTopic _reviewTopic;
    private CharacterId? _profileSubject;
    private string[] Places() => _russian
        ? ["Не указано","Город","Регион","Страна","Несколько мест"]
        : ["Unspecified","City","Region","Country","Several places"];
    private string[] Politics() => _russian
        ? ["Не указано","Нейтралитет","Пока нет решения","Не интересуюсь","Против агитации","Активно участвую","Своя позиция"]
        : ["Unspecified","Neutral","Undecided","Uninterested","Against campaigning","Actively involved","Independent"];
    private string[] Subjects() => _russian
        ? ["Независимость от клуба","Традиции трибуны","Доверие к институтам","Политика на трибуне","Автономия региона",
            "Национализм","Интернационализм","Равенство","Коммерциализация","Частная собственность",
            "Голос болельщиков","Общественная собственность","Бойкоты"]
        : ["Independence from the club","Stand traditions","Trust in institutions","Politics on the stand","Regional autonomy",
            "Nationalism","Internationalism","Equality","Commercialization","Private ownership",
            "Supporter democracy","Community ownership","Boycotts"];
    private string[] Positions() => _russian
        ? ["Против","Скорее против","Нейтрально","Скорее за","За"]
        : ["Oppose","Lean against","Neutral","Lean in favour","Support"];
    private string[] Audiences() => _russian
        ? ["Для себя","Если спросят","Открыто"] : ["Private","If asked","Openly"];

    private string SelfSummary(SelfRecord entry)
    {
        if (entry.View is { } view)
            return $"{Subjects()[(int)view.Topic]} · {Positions()[2+view.Value]} · {Audiences()[(int)view.Audience]}";
        if (entry.Particulars is { } record)
            return record.Closed ? BiographyText("Paused the private record","Запись сведений приостановлена")
                : BiographyText("Citizenship and ancestry · private","Гражданство и происхождение · личное");
        var card = entry.Description;
        if (card.PreviousHomes is {Length:>0} addresses)
            return BiographyText("Earlier homes · ","Прежние места жительства · ")+addresses[0].From+"–"+addresses[^1].Until;
        var labels = new[] {card.Region, string.Join(", ",card.Cultures),
            card.Politics == PoliticalLife.Unspecified ? "" : Politics()[(int)card.Politics]};
        var text = string.Join(" · ",labels.Where(l => l.Length>0));
        return text.Length>0 ? text : BiographyText("Personal details revised","Изменены сведения о себе");
    }

    private void OfferLocalNames(VBoxContainer column,LineEdit entry,bool languages=false)
    {
        if(!languages) BoldLabel(column,BiographyText("Optional wording · choose several","Варианты для строки «Культуры»"),17,Burgundy);
        var row=new HFlowContainer();
        column.AddChild(row);
        int index=0;
        var suggestions=NeighbourhoodVoices.OfferedTerms(_world.ActiveCircuit?.Key,languages);
        foreach(var term in suggestions)
        {
            var word=languages?term:StandTerms.Label(term,_russian);
            string[] Read() => entry.Text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var pick=RoomLink(row,word,()=>
            {
                var parts=Read().ToList();
                var at=parts.FindIndex(v=>StringComparer.OrdinalIgnoreCase.Equals(v,word));
                if(at>=0) parts.RemoveAt(at);
                else if(parts.Count<SupporterIdentity.MaximumEntries) parts.Add(word);
                var revised=string.Join("; ",parts);
                if(revised.Length<=entry.MaxLength) entry.Text=revised;
                entry.EmitSignal(LineEdit.SignalName.TextChanged,entry.Text);
            },arrow:false);
            pick.Name=(languages?"self-language-":"self-word-")+index++;
            pick.ToggleMode=true;
            void Mark(string _)
            {
                var words=Read();
                bool chosen=words.Contains(word,StringComparer.OrdinalIgnoreCase);
                pick.SetPressedNoSignal(chosen);
                pick.Disabled=!chosen && words.Length>=SupporterIdentity.MaximumEntries;
                pick.Text=(chosen?"✓ ":"")+word;
            }
            entry.TextChanged+=Mark;
            Mark(entry.Text);
        }
    }

    private string MemberIntroduction(CharacterId id) =>
        DisclosedProfile(id) is { Length: >0 } declared
            ? BiographyText("In their own words · ","Со слов участника · ")+declared : "";

    private string DisclosedProfile(CharacterId id)
    {
        var visible = _simulator.IntroductionOf(id);
        var lines = new List<string>();
        if (visible.Citizenships.Count>0) lines.Add(BiographyText("Citizenships · ","Гражданства · ")+string.Join(", ",visible.Citizenships));
        if (visible.Languages.Count>0) lines.Add(BiographyText("Languages · ","Языки · ")+string.Join(", ",visible.Languages));
        if (visible.Interests.Count>0) lines.Add(BiographyText("Interests · ","Интересы · ")+string.Join(", ",visible.Interests.Select(InterestLabel)));
        if (visible.Region.Length>0) lines.Add(visible.Region);
        if (visible.Belonging != LocalIdentity.Unspecified) lines.Add(Places()[(int)visible.Belonging]);
        if (visible.Cultures.Count!=0) lines.Add(string.Join(", ",!visible.InterviewCultures
            ? visible.Cultures : visible.Cultures.Select(c=>StandTerms.Label(c,_russian))));
        if (visible.Cultures.Count!=0)
            lines[^1]=BiographyText("Culture · ","Культура · ")+lines[^1];
        if (visible.InterviewIdentity is { } nation)
        {
            var name=nation switch
            {
                "Moroccan"=>"Марокканская","French"=>"Французская","Moroccan and French"=>"Марокканская и французская",
                "Brazilian"=>"Бразильская","Uruguayan"=>"Уругвайская","Brazilian and Uruguayan"=>"Бразильская и уругвайская",
                "Israeli"=>"Израильская","Palestinian"=>"Палестинская","Arab and Israeli"=>"Арабская и израильская",
                "Italian and French"=>"Итальянская и французская",
                "Ukrainian"=>"Украинская","Polish"=>"Польская","Ukrainian and Polish"=>"Украинская и польская","Crimean Tatar"=>"Крымскотатарская",
                "Turkish"=>"Турецкая","Kurdish"=>"Курдская","Kurdish and Turkish"=>"Курдская и турецкая",
                "Cypriot"=>"Кипр","Serbian"=>"Сербия","Albanian"=>"Албания","Kosovar"=>"Косово","Italian"=>"Италия",
                "Kosovar and Albanian"=>"Косово и Албания","Yugoslav"=>"Югославия",
                "Irish"=>"Ирландия","British"=>"Британия","Scottish"=>"Шотландия","Northern Irish"=>"Северная Ирландия",
                "Irish and Scottish"=>"Ирландия и Шотландия","Scottish and British"=>"Шотландия и Британия",
                "Northern Irish and British"=>"Северная Ирландия и Британия","Irish and Northern Irish"=>"Ирландия и Северная Ирландия",
                "Catalan"=>"Каталония", "Spanish"=>"Испания","Basque"=>"Страна Басков",
                "Basque and Spanish"=>"Страна Басков и Испания", "Catalan and Spanish"=>"Каталония и Испания",
                _=>nation
            };
            lines.Add(BiographyText("Identity · "+nation,"Связь с нацией · "+name));
        }
        if (visible.Politics != PoliticalLife.Unspecified) lines.Add(Politics()[(int)visible.Politics]);
        foreach (var statement in visible.Statements)
        {
            var source=statement.Source switch
            {
                StatementSource.Interview => BiographyText("Interview","Интервью"),
                StatementSource.Stand => BiographyText("Open statement","Открытая позиция"),
                _ => statement.On is { } day ? LongDate(day) : ""
            };
            lines.Add($"{Subjects()[(int)statement.Topic]} — {Positions()[2+2*statement.Direction]} · {source}");
        }
        return string.Join("   /   ",lines);
    }

    private string NationalTitle(NationalFollowing choice)=>choice.Team is { } team
        ? BiographyText("I follow ","Болею за ")+_world.Clubs[team].Name
        : BiographyText("I watch as a neutral","Смотрю как нейтральный зритель");

    private void NationalCard(VBoxContainer page,PersonalCareer career,Fixture fixture,bool profile)
    {
        if (!career.IsPersonalMode || fixture==null || fixture.Kind!=FootballFixtureKind.NationalFriendly) return;
        var selection=career.National;
        if (selection==null && _simulator.NationalOption(null)==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var key=profile ? "profile-side" : "fixture-side";
        var sheet=DocumentSurface(page,"ticket",Sheet,1,14,9);
        var series=_world.Nations?.Includes(fixture.Id)==true;
        BoldLabel(sheet,(series ? NationsName() : T("NATIONAL FRIENDLY","МАТЧ СБОРНЫХ"))+"   /   "+MatchDate(fixture.Date)
            +(series && profile ? " – "+MatchDate(_world.Nations.Breakwater) : ""),18,Burgundy).Name=key;
        if(series)
        {
            var table=OverviewLabel(sheet,NationsTable(),17,Ink);
            table.Name=key+"-table";
            table.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        }
        if (selection!=null)
        {
            RoomLink(sheet,NationalTitle(selection),()=>OpenLifeSource(selection.Note)).Name=key+"-source";
            if (series && profile)
            {
                var dates=new HFlowContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };
                sheet.AddChild(dates);
                foreach(var id in _world.Nations.Season().FixtureIds)
                {
                    var game=_world.Fixtures.First(f=>f.Id==id);
                    var day=MatchDate(game.Date)+" · "+AtlasCityLabel(_world.VenueOf(game).City);
                    var visit=_world.PassportStamps.FirstOrDefault(s=>s.FixtureId==id && s.CharacterId==career.CharacterId);
                    if (visit!=null)
                    {
                        var mark=RoomLink(dates,day+(visit.PersonalTripId.HasValue
                            ? T(" · Personal ticket"," · Личный билет") : T(" · With the group"," · С группой")),()=>
                        {
                            VisitStorySource("travel-book");
                            _showStoryStamp?.Invoke(id);
                        });
                        mark.Name="nations-stamp-"+id.Value.ToString("N");
                        continue;
                    }
                    var trip=career.Trips.FirstOrDefault(t=>t.FixtureId==id && t.Result==null);
                    var status=game.Result!=null ? T("Missed","Пропущен")
                        : trip!=null ? T("Ticket paid","Билет оплачен") : T("Upcoming","Впереди");
                    var note=OverviewLabel(dates,day+" · "+status,17,MutedInk);
                    note.AutowrapMode=TextServer.AutowrapMode.Off;
                }
                return;
            }
            var group=_world.Organizations.Values.FirstOrDefault(g=>g.Members.TryGetValue(career.CharacterId,out var role) &&
                WorldState.IsCurrentMember(role) && _simulator.MatchdayPlanFor(g.Id,fixture.Id)!=null);
            if (fixture.Result!=null)
            {
                var visited=_world.PassportStamps.FirstOrDefault(s=>s.CharacterId==career.CharacterId && s.FixtureId==fixture.Id);
                OverviewLabel(sheet,visited==null ? T("No attendance stamp","Отметки о посещении нет")
                    : visited.PersonalTripId.HasValue ? T("Attended independently","Посещение по личному билету")
                    : T("Attended with the group","Посещение с группой"),17,Ink);
            }
            else if (career.Trips.Any(t=>t.FixtureId==fixture.Id && PersonalRefund.Closed(t)))
                OverviewLabel(sheet,T("Your ticket was returned.","Вы вернули билет."),18,Ink);
            else if (group==null || !selection.SharesAllocation(fixture,_world.SupporterVenueOf(group,fixture)))
                OverviewLabel(sheet,career.Trips.Any(t=>t.FixtureId==fixture.Id && t.Result==null)
                    ? T("You have a personal ticket.","Личный билет уже оплачен.")
                    : T("To attend independently, buy a personal ticket.","Для самостоятельного посещения нужен личный билет."),18,Ink);
            else OverviewLabel(sheet,T("You can attend with ","Можно пойти с группой ")+group.Name,18,Ink);
            return;
        }
        OverviewLabel(sheet,T("Who will you follow? If you choose a different side from your group or stay neutral, you need your own ticket. Your club stays the same.",
            "За кого болеете? Если выбор отличается от позиции группы или вы нейтральны, понадобится свой билет. Ваш клуб не изменится."),17,Ink);
        var line=new HFlowContainer();
        sheet.AddChild(line);
        void Option(string keyPart,ClubId? team)
        {
            var offer=_simulator.NationalOption(team);
            if (offer==null) return;
            var caption=team.HasValue ? _world.Clubs[team.Value].Name : T("Neutral","Нейтрально");
            var button=AddButton(line,caption,()=>RunCareerAction(()=>
                NationalTitle(_simulator.FollowNational(offer)),key+"-source"));
            button.Name=key+"-"+keyPart;
            SetAvailability(button,_simulator.PersonalFreeHours(_world.CurrentDate)>=NationalFollowing.Hours ? null :
                T("Free an hour first.","Нужен свободный час."));
        }
        Option("home",series ? NationsCup.Domestic : fixture.HomeClubId);
        Option("away",series ? NationsCup.Norhaven : fixture.AwayClubId);
        if(series) Option("veyland",NationsCup.Veyland);
        Option("neutral",null);
        OverviewLabel(sheet,T("Optional diary entry · 1 h · choose once before buying a ticket.",
            "Запись по желанию · 1 ч · выбрать можно один раз до покупки билета."),16,MutedInk);
    }

    private void ShowHomeBooks(VBoxContainer page,PersonalCareer career,List<HomeBook> books)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var stock=DocumentSurface(page,"membership_card",Sheet,1,18,12);
        var body=Columns(stock,28);
        var card=ColumnBody(body,.80f);
        var dates=ColumnBody(body,1.20f);
        var picker=new OptionButton {Name="home-book-season",SizeFlagsHorizontal=SizeFlags.ExpandFill,
            AccessibilityName=T("Club and season","Клуб и сезон")};
        var years=_world.Seasons.ToDictionary(s=>s.Id);
        foreach(var item in books.AsEnumerable().Reverse())
            picker.AddItem(_world.Clubs[item.Club].Name+"  /  "+years[item.Season].Name);
        card.AddChild(picker);
        var holder=new VBoxContainer();
        card.AddChild(holder);
        void Bind(int selected)
        {
            ClearChildren(holder);
            ClearChildren(dates);
            var entry=books[books.Count-1-selected];
            var membership=entry.Membership;
            var until=membership.Places[^1].Day;
            var band=Columns(holder,12);
            var badge=ClubBadge(entry.Club);
            if(badge!=null)
                band.AddChild(new TextureRect{Texture=badge,CustomMinimumSize=new Vector2(58,58),
                    ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered});
            var info=ColumnBody(band);
            EditorialLabel(info,_world.Characters[entry.Holder].Name,25,Ink);
            BoldLabel(info,T("Card","Карта")+"  /  "+membership.Payment.ToString("N")[..8].ToUpperInvariant(),17,Burgundy);
            Rule(holder,RuleInk,1);
            string Date(DateOnly d)=>d.ToString("dd.MM.yyyy");
            OverviewLabel(holder,T("Club card","Клубная карта")+"   /   "+Date(membership.On)+" – "+Date(until)+
                "    −"+Money(membership.Cost),18,Ink).Name="home-book-receipt";
            if(entry.Pass is { } pass)
                OverviewLabel(holder,T("Season ticket","Абонемент")+"   /   "+Date(pass.On)+" – "+Date(pass.Places[^1].Day)+
                    "    −"+Money(pass.Cost),18,Burgundy).Name="home-book-purchase";
            var covered=entry.Pass?.Places.Select(p=>p.Game).ToHashSet() ?? new HashSet<FixtureId>();
            var ids=membership.Places.Select(p=>p.Game).ToHashSet();
            var fixtures=_world.Fixtures.Where(f=>ids.Contains(f.Id)).ToDictionary(f=>f.Id);
            var claims=career.Trips.Where(t=>t.ClubCard!=null && ids.Contains(t.FixtureId)).ToDictionary(t=>t.FixtureId);
            var seen=_world.PassportStamps.Where(s=>s.CharacterId==entry.Holder && ids.Contains(s.FixtureId)).Select(s=>s.FixtureId).ToHashSet();
            var used=claims.Values.Count(t=>t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup && seen.Contains(t.FixtureId));
            var held=claims.Values.Count(t=>t.Result==null);
            var summary=BoldLabel(holder,T($"Card visits {used}   /   Reserved {held}",$"По карте {used}   /   Брони {held}"),20,Ink);
            summary.Name="home-book-summary";
            summary.SetMeta("attended",used);
            summary.SetMeta("held",held);
            OverviewLabel(holder,T("One personal place per listed date. Cup games, playoffs and new split rounds are separate.",
                "Одно личное место на дату. Кубок, стыки и матчи после разделения лиги оплачиваются отдельно."),17,MutedInk);
            var height=6;
            var nav=Columns(dates,10);
            int start=0;
            var list=new VBoxContainer();
            var header=BoldLabel(nav,"",18,Burgundy);
            header.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            Button earlier=null,later=null;
            void DrawRows()
            {
                ClearChildren(list);
                int max=Math.Min(start+height,ids.Count);
                if(earlier!=null) earlier.Disabled=start==0;
                if(later!=null) later.Disabled=max==ids.Count;
                header.Text=T("Home games","Дома")+$"   /   {start+1}–{max}   /   {ids.Count}";
                foreach(var place in membership.Places[start..max])
                {
                    var game=fixtures[place.Game];
                    var paid=covered.Contains(place.Game);
                    string state;
                    if(claims.TryGetValue(place.Game,out var trip))
                        state=trip.Result is { } outcome ? TripResultText(outcome) : T("Reserved","Бронь");
                    else if(seen.Contains(place.Game)) state=T("Attended separately","Был на матче вне брони");
                    else if(game.Result!=null || place.Day<=_world.CurrentDate) state=T("Unused","Пропуск");
                    else state=T("Not booked","Без брони");
                    if(place.Ground==GroundTransfer.Bank && _world.GroundIdOf(game)==GroundTransfer.Wharf.Id)
                        state+=" · "+T("Valid at ","Действует на ")+GroundTransfer.Wharf.Name;
                    if(trip==null && place.Day>_world.CurrentDate && _world.RequiresIdentification(game,career.CharacterId))
                        state+=" · "+T("Fan ID required","Нужен Fan ID");
                    if(trip is { Result:PersonalTripResult.Cancelled }) state+=" +"+Money(ReturnedFare(trip).Amount);
                    var stamp=paid ? T("Pass","Абонемент") : T("Card","Карта");
                    Rule(list,RuleInk,1);
                    OverviewLabel(list,$"{place.Day:dd.MM}   /   "+_world.Clubs[game.AwayClubId].Name+"   ·   "+stamp+"   ·   "+state,
                        17,seen.Contains(place.Game) ? Burgundy : Ink).Name="home-date-"+place.Game.Value;
                }
            }
            if(ids.Count>height)
            {
                earlier=RoomLink(nav,T("Earlier","Раньше"),()=>{start=Math.Max(0,start-height);DrawRows();},false);
                earlier.Name="home-book-previous";
                later=RoomLink(nav,T("Later","Позже"),()=>{if(start+height<ids.Count) start+=height;DrawRows();},false);
                later.Name="home-book-later";
            }
            dates.AddChild(list);
            DrawRows();
        }
        picker.ItemSelected+=index=>Bind((int)index);
        Bind(0);
    }

    private void FamilyNotebook(VBoxContainer host,PersonalCareer career)
    {
        if (career.CharacterId!=MillhavenArchive.Applicant) return;
        var stored=career.Descriptions?.FirstOrDefault(d=>d.Family!=null);
        if (stored==null && _simulator.FamilyEdition(FamilyRoots.Both,HarbourLease.Northport)==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        string Place(FamilyRoots roots)=>roots switch
        {
            FamilyRoots.Northport=>T("Northport","Нортпорт"),
            FamilyRoots.Millhaven=>T("Millhaven","Миллхейвен"),
            _=>T("Northport and Millhaven","Нортпорт и Миллхейвен")
        };
        var paper=DocumentSurface(host,"document",Sheet,1,16,10);
        paper.Name="family-programme";
        BoldLabel(paper,T("Liv’s family album   /   Private","Семейный альбом Лив   /   Личное"),22,Burgundy);
        if (stored?.Family is {} kept)
        {
            var match=_world.Fixtures.Single(f=>f.Id==(kept.Follow==HarbourLease.Northport
                ? InterruptedSeason.First : InterruptedSeason.Second));
            var score=match.Result!.Value;
            var caption=MatchDate(stored.Day)+" · "+Place(kept.Roots)+"\n"+MatchDate(match.Date)+" · "+
                _world.Clubs[match.HomeClubId].Name+"  "+score.HomeGoals+"–"+score.AwayGoals+"  "+_world.Clubs[match.AwayClubId].Name;
            OverviewLabel(paper,caption,18,Ink).Name="family-reading-saved";
            OverviewLabel(paper,T("Recorded at home after Erik’s lesson. Editing the profile leaves the original entry intact.",
                "Записано дома после занятия с Эриком. Запись сохранится при изменении профиля."),17,Ink);
            return;
        }
        var cost=PersonalCareer.VisitCost;
        var hours=PersonalCareer.VisitHours;
        OverviewLabel(paper,T("Erik’s programme predates Liv’s birth. She can ask her family which match they remember. Choose the places she calls her own, then the team whose report she keeps.",
            "Программка Эрика вышла до рождения Лив. Дома можно расспросить о Кубке гавани. Выберите, какие города Лив считает своими и о какой команде сохранит вырезку."),18,Ink);
        OverviewLabel(paper,T($"Family visit · {hours} h · −{cost} from savings. Updates private cultures and belonging. The club stays the same.",
            $"Встреча с семьёй · {hours} ч · −{cost} из личных средств. В профиль добавятся культура и связь с местом. Клуб останется прежним."),17,Ink);
        var choices=new HFlowContainer();
        paper.AddChild(choices);
        var origin=new OptionButton{Name="family-roots",CustomMinimumSize=new Vector2(220,39)};
        choices.AddChild(origin);
        foreach (var roots in Enum.GetValues<FamilyRoots>()) origin.AddItem(Place(roots));
        origin.Select(-1);
        origin.Text=T("Choose places","Выбрать города");
        origin.AccessibilityName=origin.Text;
        foreach (var club in new[]{HarbourLease.Northport,InterruptedSeason.TownClub.Id})
        {
            var button=RoomLink(choices,_world.Clubs[club].Name,()=>RunCareerAction(()=>
            {
                var offer=_simulator.FamilyEdition((FamilyRoots)origin.Selected,club);
                _simulator.ReadWithFamily(offer);
                return T("Family account filed privately.","Семейная история записана в личный альбом.");
            }));
            button.Name=club==HarbourLease.Northport ? "family-northport" : "family-ferrybank";
            button.Disabled=true;
            origin.ItemSelected+=_=>button.Disabled=_simulator.PersonalActivityUnavailableReason(PersonalActionKind.Family)!=null;
        }
        if (_simulator.PersonalActivityUnavailableReason(PersonalActionKind.Family)!=null)
            OverviewLabel(paper,T("Check today’s family plans, savings and free time.","Проверьте планы семьи, личные средства и свободное время на сегодня."),17,Burgundy);
    }

    private void BuildSelfNotebook(VBoxContainer page,FoldableContainer identity,PersonalCareer career)
    {
        if (_profileSubject!=career.CharacterId)
        {
            _profileSubject = career.CharacterId;
            _profileLeaf = 0;
            _reviewTopic = default;
        }
        string T(string en,string ru) => BiographyText(en,ru);
        var index = new HBoxContainer();
        page.AddChild(index);
        var plates = SymbolRegistry.Notebook(_world,_world.CurrentDate).ToArray();
        var titles = new List<string>{T("Profile and signature","Профиль и подпись"),T("In my own words","О себе"),T("My views","Моя позиция")};
        if (plates.Length != 0) titles.Add(T("My symbols","Мои символы"));
        if(career.HomeBooks is {Count:>0}) titles.Add(T("Club cards","Клубные карты"));
        titles.Add(T("Visibility","Видимость"));
        var leaves = new VBoxContainer[titles.Count];
        var tabs = new Button[titles.Count];
        if (career.PersonalMark(SymbolContext.Notebook,_world.CurrentDate) is { } badge)
            SymbolBlock.Set(SymbolBlock.Box(index,"symbol-notebook-cover"),badge,_russian,_world.CurrentDate);
        void Select(int selected)
        {
            _profileLeaf = selected;
            for (int i=0;i<tabs.Length;++i)
            {
                leaves[i].Visible = i==selected;
                tabs[i].SetPressedNoSignal(i==selected);
            }
            _campaignScroll.ScrollVertical = 0;
        }
        for (int i=0;i<tabs.Length;++i)
        {
            var n = i;
            var tab = tabs[i] = AddButton(index,titles[i],() => Select(n));
            tab.Name = i==titles.Count-1 ? "profile-sharing" :
                career.HomeBooks is {Count:>0} && i==titles.Count-2 ? "profile-home-books" : "profile-tab-" + i;
            tab.ToggleMode = true;
            tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            leaves[i] = new VBoxContainer();
            page.AddChild(leaves[i]);
        }
        if (_world.InternationalPrograms.FirstOrDefault(p=>p.Kind==InternationalProgramKind.NationalMatch) is { } international)
            NationalCard(leaves[0],career,_world.Fixtures.Find(f=>f.Id==international.FixtureId),true);
        UnfoldPaper(leaves[0],identity);
        var id = career.CharacterId;
        var card = career.CurrentDescription;
        FamilyNotebook(leaves[1],career);
        var pageOne = DocumentSurface(leaves[1],"membership_card",Sheet,1,18,12);
        var strip = Columns(pageOne,22);
        var left = ColumnBody(strip);
        var centre = ColumnBody(strip);
        var right = ColumnBody(strip);
        LineEdit Entry(VBoxContainer col,string key,string text,string label,int max = SupporterIdentity.MaximumTerm)
        {
            BoldLabel(col,label,17,Ink);
            var input = new LineEdit { Name = "self-"+key,Text = text,MaxLength = max,AccessibilityName = label,
                PlaceholderText = T("Optional","По желанию"),SizeFlagsHorizontal = SizeFlags.ExpandFill };
            col.AddChild(input);
            return input;
        }
        OptionButton Choice(VBoxContainer col,string key,int initial,string label,string[] values)
        {
            BoldLabel(col,label,17,Ink);
            var field = new OptionButton { Name = "self-"+key,AccessibilityName = label,SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var value in values) field.AddItem(value);
            field.Select(initial);
            col.AddChild(field);
            return field;
        }
        Button Share(VBoxContainer col,string key,string text,bool yes)
        {
            var button = AddButton(col,"",() => { });
            button.ToggleMode = true;
            button.ButtonPressed = yes;
            button.Name = "self-share-"+key;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            void Label(bool open) => button.Text = !open && key=="culture" && career.Sharing?.Cultures!=null
                ? T("Selected cultures only","Только выбранные культуры")
                : text+" · "+(open ? T("Public","Открыто") : T("Private","Для себя"));
            button.Toggled += Label;
            Label(yes);
            return button;
        }
        var birth = Entry(left,"birth",card.Birthplace,T("Birthplace","Место рождения"));
        var link = RoomLink(left,"",()=>{},arrow:false);
        link.Name = "self-birth-index";
        link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        link.ToggleMode = true;
        link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        BookTown linkedTown = null;
        void Suggest(string text)
        {
            linkedTown = Matchbook.First.Places.FirstOrDefault(t => t.Named(text.Trim()));
            link.Visible = linkedTown != null;
            link.SetPressedNoSignal(linkedTown != null && linkedTown.Id == card.BirthCity);
            if (linkedTown != null) LabelLink(link.ButtonPressed);
        }
        void LabelLink(bool attached)
        {
            if (linkedTown == null) return;
            link.Text = (attached ? T("In my atlas · ","В моём атласе · ") : T("Link to my atlas · ","Связать с моим атласом · ")) +
                linkedTown.Local+" / "+linkedTown.Name;
        }
        link.Toggled += LabelLink;
        birth.TextChanged += Suggest;
        Suggest(birth.Text);
        var nation = Entry(left,"nation",card.Nationality,T("National identity","Национальная идентичность"));
        var ethnicity = Entry(left,"ethnicity",card.Ethnicity,T("Ethnic identity","Этническая идентичность"));
        var cultures = Entry(left,"culture",string.Join("; ",card.Cultures),T("Cultures · use semicolons","Культуры · через точку с запятой"),496);
        var exposeCultures = Share(left,"culture",T("All cultures","Все культуры"),card.ShareCultures);
        // A newly typed word must not inherit a previous blanket grant.
        cultures.TextChanged += _ => exposeCultures.ButtonPressed=false;
        if (career.Sharing?.Cultures is { } known)
            OverviewLabel(left,T("Selected under Visibility · ","Открыты в разделе «Видимость» · ")+string.Join(", ",known),17,Ink);
        var region = Entry(centre,"region",card.Region,T("Place I identify with","Близкое мне место"));
        var local = Choice(centre,"home",(int)card.Belonging,T("Strongest attachment","Самая тесная связь"),Places());
        var exposePlace = Share(centre,"place",T("Place and attachment","Место и связь"),card.SharePlace);
        var politics = Choice(centre,"politics",(int)card.Politics,T("Political participation","Участие в политике"),Politics());
        var exposePolitics = Share(centre,"politics",T("Participation","Участие"),card.SharePolitics);
        if (NeighbourhoodVoices.Available(_world)) OfferLocalNames(centre,cultures);
        var faith = Entry(right,"faith",card.Affiliation,T("Religious affiliation","Вероисповедание"));
        var tradition = Entry(right,"tradition",card.Tradition,T("Family tradition","Семейная традиция"));
        var practice = Entry(right,"practice",card.Practice,T("Personal observance","Личная практика"));
        OverviewLabel(right,T("Choose individual cultures and citizenships under Visibility. Faith and ancestry remain private.",
            "Отдельные культуры и гражданства можно открыть в разделе «Видимость». Вера и происхождение остаются личными."),18,MutedInk);
        var help=T("A description changes neither your address nor your vote.",
            "Эти сведения не меняют адрес и не определяют ваш голос.");
        Label notice=null;
        var origins=EarlierAddresses(pageOne,career,()=>{ if (notice!=null) notice.Text=help; });
        Rule(pageOne,RuleInk,1);
        notice=OverviewLabel(pageOne,help,18,Ink);
        RoomLink(pageOne,T("Save my description","Записать в дневник"),() =>
        {
            var names = cultures.Text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var data = new SelfDescription(birth.Text.Trim(),nation.Text.Trim(),ethnicity.Text.Trim(),region.Text.Trim(),
                names,(LocalIdentity)local.Selected,(PoliticalLife)politics.Selected,faith.Text.Trim(),tradition.Text.Trim(),practice.Text.Trim(),
                exposePlace.ButtonPressed,exposeCultures.ButtonPressed,exposePolitics.ButtonPressed)
                { BirthCity = link.ButtonPressed ? linkedTown?.Id : null };
            data=origins(data);
            if (data.PrivateNames?.Valid()==false)
            {
                notice.Text=T("Check the name, alternate spellings and hometown.","Проверьте имя, варианты написания и родной город.");
                return;
            }
            if (data.HasOrigins && !data.ValidFor(_world.Characters[career.CharacterId],career)
                && (data with {OriginCountry=null,PreviousHomes=null}).Valid())
            {
                notice.Text=T("Check each city, country and year. Use consecutive or separate periods before the career, without overlaps.",
                    "Проверьте города, страны и годы. Периоды должны идти по порядку до начала карьеры и не пересекаться.");
                return;
            }
            if (!data.Valid() || data.Same(card))
            {
                notice.Text = data.Same(card) ? T("Nothing has changed.","Изменений нет.") :
                    T("Choose up to eight distinct cultures. Only filled fields can be public.",
                        "Укажите до восьми разных культур. Открыть можно только заполненные поля.");
                return;
            }
            RunCareerAction(() => { _simulator.DescribeSelf(data); return T("Profile updated.","Сведения сохранены."); });
        }).Name = "self-commit";
        var paper = DocumentSurface(leaves[2],"document",Sheet,1,18,12);
        var sheet = Columns(paper,24);
        var opinion = ColumnBody(sheet);
        var result = ColumnBody(sheet);
        var levels = _russian ? new[] {"Низкая","Средняя","Высокая"} : new[] {"Low","Medium","High"};
        var topic = Choice(opinion,"topic",(int)_reviewTopic,T("Issue","Тема"),Subjects());
        var value = Choice(opinion,"view",2,T("My view","Моя оценка"),Positions());
        var salience = Choice(opinion,"importance",1,T("Importance","Важность"),levels);
        var confidence = Choice(opinion,"confidence",1,T("Confidence","Уверенность"),levels);
        var audience = Choice(opinion,"audience",0,T("When I will say so","Когда говорить об этом"),Audiences());
        var instruction=AddButton(opinion,"",()=>{});
        instruction.Name="self-instruct";
        instruction.ToggleMode=true;
        instruction.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        Conviction Draft()=>new((CivicTopic)topic.Selected,value.Selected-2,(Importance)salience.Selected,
            (Importance)confidence.Selected,(Disclosure)audience.Selected);
        void InstructionLabel(bool active)
        {
            instruction.Text=instruction.Disabled
                ? T("Voting needs a public stance of at least medium importance",
                    "Для голосования нужна открытая позиция средней или высокой важности")
                : active ? T("Group vote · follow this view","Голосование группы · по этой позиции")
                    : T("Group vote · no instruction","Голосование группы · без поручения");
        }
        void RefreshInstruction()
        {
            var draft=Draft();
            instruction.Visible=Conviction.BallotTopic(draft.Topic);
            instruction.Disabled=!draft.CanInstruct();
            if (instruction.Disabled) instruction.ButtonPressed=false;
            InstructionLabel(instruction.ButtonPressed);
        }
        instruction.Toggled+=InstructionLabel;
        value.ItemSelected+=_=>RefreshInstruction();
        salience.ItemSelected+=_=>RefreshInstruction();
        audience.ItemSelected+=_=>RefreshInstruction();
        var prior = BoldLabel(result,"",20,Burgundy);
        var impact = OverviewLabel(result,"",19,Ink);
        void Recall(int i)
        {
            _reviewTopic = (CivicTopic)i;
            var current = career.PersonalView(_reviewTopic);
            value.Select(2+(current?.Value ?? 0));
            salience.Select((int)(current?.Salience ?? Importance.Medium));
            confidence.Select((int)(current?.Confidence ?? Importance.Medium));
            audience.Select((int)(current?.Audience ?? Disclosure.Private));
            instruction.ButtonPressed=current?.InstructBallot==true;
            RefreshInstruction();
            prior.Text = current == null ? T("No personal entry","Личной записи пока нет") :
                T("On file · ","Записано · ")+Positions()[current.Value+2]+" · "+Audiences()[(int)current.Audience];
            impact.Text = _reviewTopic switch
            {
                CivicTopic.SupporterIndependence => T("Independence matters when the club offers to pay for displays.",
                    "Отношение к независимости влияет на обсуждение оплаты показов клубом."),
                CivicTopic.PoliticalActivism => T("This informs the stand’s neutrality debate and signed appeals. Only views marked open appear in current public counts.",
                    "Влияет на спор о нейтралитете и подпись под обращениями. В сводке группы учитываются только открытые позиции."),
                CivicTopic.Commercialization or CivicTopic.Equality =>
                    T("Optional group vote on home tickets. Equality favours a discount and commercialization weighs against it. A deeper cut needs stronger backing. You must hold a vote and be available.",
                      "Можно поручить голос за цену домашнего билета. Равенство усиливает поддержку скидки, коммерциализация ослабляет. Для большой скидки нужна более твёрдая позиция. Важны право голоса и возможность прийти."),
                CivicTopic.SupporterDemocracy or CivicTopic.CommunityOwnership or CivicTopic.PrivateOwnership =>
                    T("Optional group vote on a cooperative seat. Supporter democracy and community ownership favour the bid, private ownership weighs against it. Only strong support backs paying the full cost. Your personal money stays untouched.",
                      "Можно поручить голос за пай. Участие болельщиков и общественная собственность усиливают поддержку, частная собственность ослабляет. Для полной оплаты из кассы нужна твёрдая поддержка. Личные деньги не списываются."),
                CivicTopic.Traditionalism => T("Tradition matters when members consider changing admission rules.",
                    "Отношение к традициям влияет на обсуждение правил приёма новичков."),
                _ => T("This opinion is part of your biography. The current council has no matching ballot.",
                    "Эта позиция войдёт в биографию. В совете пока нет такого голосования.")
            };
        }
        topic.ItemSelected += i => Recall((int)i);
        Recall((int)_reviewTopic);
        Rule(result,RuleInk,1);
        BoldLabel(result,T("IN THE MEMBERSHIP BOOK","В СПИСКЕ УЧАСТНИКОВ"),18,Burgundy);
        var visible = DisclosedProfile(id);
        OverviewLabel(result,visible.Length>0 ? visible : T("No disclosures.","Открытых сведений нет."),18,Ink).Name = "self-preview";
        OverviewLabel(result,T("Only open views are shown here. Earlier statements and votes stay on record.",
            "Здесь видны только открытые позиции. Сказанное на совете и поданные голоса останутся в протоколе."),17,MutedInk);
        RoomLink(opinion,T("Record this view","Записать позицию"),() =>
        {
            var view = Draft() with { InstructBallot=instruction.ButtonPressed };
            if (view == career.PersonalView(view.Topic)) { prior.Text = T("No change.","Изменений нет.");return; }
            RunCareerAction(() => { _simulator.ReflectOn(view); return T("View recorded.","Позиция записана."); });
        }).Name = "self-confirm-view";
        if (plates.Length > 0) BuildSymbolNotebook(leaves[3],career,plates);
        if(career.HomeBooks is {Count:>0} books) ShowHomeBooks(leaves[^2],career,books);
        BuildProfileSharing(leaves[^1],career);
        Select(Math.Min(_profileLeaf,tabs.Length-1));
    }
}
