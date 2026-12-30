using System;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private sealed partial class HqPage
    {
        private void ClubPage()
        {
            // Leave a window for the actual room plate behind the type and the interactive targets.
            var stock = Art("material_graphite");
            void Back(float x, float y, float w, float h)
            {
                Fill(x,y,w,h,Soot);
                Photo(stock,x,y,w,h,.78f);
            }
            Back(0,0,264,384);
            Back(1192,0,Width-1192,384);
            Back(0,384,Width,308);
            ClubPremises();
            Rule(2,2,257,colours.Palette.Accent,6);
            Badge(club.Id,10,14,89);
            var title = game.ClubTableName(club.Id).ToUpperInvariant();
            int split = title.LastIndexOf(' ');
            if (split > 0 && headline.GetStringSize(title, fontSize: 20).X > 145)
            {
                Text(title[..split],104,37,145,25,Chalk);
                Text(title[(split+1)..],104,65,145,25,Chalk);
                Text(game.AtlasCityLabel(club.City),104,92,145,21,Dust,Body);
            }
            else
            {
                Text(title,104,53,145,35,Chalk);
                Text(game.AtlasCityLabel(club.City),104,86,145,24,Dust,Body);
            }
            Rule(16,111,232,Dust);
            Meter(151,T("Confidence","Доверие"),group.LeadershipConfidence);
            Meter(222,T("Aid & archive","Помощь и архив"),game._simulator.CommunityStanding(group.Id));
            Text(T("Members","Состав"),18,298,140,26,Chalk);
            Text(Members.ToString(),145,298,101,28,Chalk,Mono,true);
            Text(T("Funds","Касса"),18,343,94,26,Chalk);
            Text(Cash,109,343,137,28,Brass,Mono,true);
            Hit("group",game.OrganizationName(group.Id),0,0,260,310,() => game.ShowWorkspace(Workspace.Group));
            Hit("cash",T("Accounts","Касса"),0,310,260,50,() => game.OpenAccounts("audit"));
            Fill(5,365,254,51,colours.Palette.Deep);
            Edge(6,365,252,colours.Palette.Accent,4);
            Photo(Art("icon_council"),15,374,32,32);
            Text(T("Council","Совет группы"),60,400,186,25,colours.TextOnDeep);
            Hit("council",T("Council","Перейти в совет"),4,363,254,55,game.OpenMeetingTable);
            Photo(Art("icon_ledger"),15,432,32,32);
            Text(T("Week book","Недельник"),60,458,186,25,Chalk);
            Hit("week",T("Week book","Недельник"),4,420,254,57,game.OpenHeadquartersWeek);

            ClubDayBook();
            ClubStrip();
            Edge(0,480,1600,Chalk,5);
            Edge(0,2,1600,Dust,4);
        }

        private string CrewLine(RoomOption offer)
        {
            var crew = offer.Sketch;
            if (!display) return T($"Expect {crew.Filled}",$"Ждём {crew.Filled} чел.");
            return crew.Filled <= crew.Places
                ? T($"Crew {crew.Filled} of {crew.Places}",$"Ждём {crew.Filled} из {crew.Places}")
                : T($"Crew {crew.Filled} (min {crew.Places})",$"Ждём {crew.Filled} (мин. {crew.Places})");
        }

        private string QuoteDetails(RoomOption quote)
        {
            var date = T("Book by ","Оформить до ") + game.LongDate(quote.Cutoff);
            var cost = quote.Label + "   ·   " + game.Money(quote.Price);
            if (quote.Reason != null || quote.Cutoff < World.CurrentDate)
                return cost + "\n" + date + "\n" + T("Unavailable. Check the journal.", "Недоступно. Условия в журнале.");
            var consequence = quote.AtRisk && quote.FollowUp.Length > 0 ? "\n" + quote.FollowUp : "";
            return cost + T("   ·   Left ", "   ·   Останется ") + game.Money(quote.After)
                + "\n" + date + "\n" + quote.Need + consequence;
        }

        // A single, dated decision. Amounts are quotes, never receipts. Rent enters
        // this page only for an existing tenancy with a real collection date.
        private void ClubDayBook()
        {
            var lease = game._simulator.PreviewHeadquarters(group.Id);
            var active = options.Where(q => q.Reason == null && q.Cutoff >= World.CurrentDate)
                .OrderBy(q => q.Cutoff).ThenBy(q => q.Price).FirstOrDefault();
            var due = rented ? lease.NextRentDueOn : null;
            var rentFirst = due is { } day && (active == null || day <= active.Cutoff);
            var closed = World.IsDissolved(group.Id);
            var deadline = rentFirst ? due : active?.Cutoff;
            var stock = new Color("e6d9bb");
            Fill(1196,4,400,248,stock);
            Photo(Art("material_paper"),1196,4,400,248);
            Fill(1196,4,400,248,new Color("e6d9bbdc"));
            Fill(1196,4,400,47,colours.Palette.Deep);
            Text(T("DAY BOOK","ЕЖЕДНЕВНИК"),1210,37,187,25,colours.TextOnDeep);
            Text(World.CurrentDate.ToString("dd.MM.yyyy"),1401,36,178,21,colours.TextOnDeep,Mono,true);
            if(!closed && !rentFirst && World.Compact(group.Id) is { } minute && !minute.Permits())
            {
                var heading=TerracePresentation.StandTitle(minute.Result,game._russian);
                Text(heading.ToUpper(game.UiCulture),1210,88,364,29,Soot);
                Text(T("Group orders paused","Групповые заказы на паузе"),1210,121,370,21,Burgundy,Body);
                Rule(1210,136,364,new Color("a99d81"));
                Text(T("Your own ticket is separate","Личный билет — отдельно"),1210,169,370,22,Ink,Body);
                Text(T("Read the minutes  →","К протоколу совета  →"),1210,216,367,24,Burgundy);
                Hit("compact",heading,1199,57,393,190,game.OpenStandMinutes);
                return;
            }
            var title = closed ? T("Group archive","Архив группы")
                : rentFirst ? T("Weekly rent","Платёж за аренду")
                : active != null ? Topic : T("No pending orders","Нет заказов к оплате");
            Text(title.ToUpper(game.UiCulture),1210,88,364,31,Soot);
            if (!closed && deadline is { } limit)
            {
                var caption = rentFirst ? T("Auto debit ", "Списание ") + Dated(limit)
                    : T("By ", "До ") + Dated(limit) + "   /   " + Opponent(decision);
                Text(caption,1210,122,367,21,Burgundy,Body);
            }
            else
                Text(closed ? T("Records retained","Записи сохранены") :
                    options.Count > 0 ? T("Check restrictions in the journal", "Условия заказа — в журнале") :
                    T("Nothing to confirm", "Подтверждать пока нечего"),1210,122,367,20,Ink,Body);

            if (rentFirst && !closed)
            {
                var after = group.Cash - lease.WeeklyRent;
                Text(Cash + " − " + game.Money(lease.WeeklyRent) + " = " + game.Money(after),1210,169,368,27,
                    after < 0 ? Burgundy : Soot,Mono);
                var consequence = after < 0
                    ? T("At risk · room and deposit ", "Под угрозой комната и залог ") + game.Money(lease.Deposit)
                    : T("Cash after rent", "Останется после списания");
                Text(consequence,1210,213,366,21,after < 0 ? Burgundy : Soot,Body);
                Hit("lease",title + " · " + consequence,1199,57,393,190,game.OpenCoverRent);
            }
            else if (!closed && options.Count > 0)
            {
                int i = 0;
                foreach (var quote in options.OrderBy(q => q != active).ThenBy(q => q.Reason != null).Take(2))
                {
                    int y = 131 + i++ * 59;
                    var enabled = quote.Reason == null && quote.Cutoff >= World.CurrentDate;
                    var amount = game.Money(quote.Price);
                    var estimate = enabled ? T("Left ", "Останется ") + game.Money(quote.After)
                        : T("Unavailable", "Недоступно");
                    Rule(1210,y,364,new Color("a99d81"));
                    // Reserve the entire quote, including the decimal part and the unit.
                    // Give any remaining width to the option, whose full name is on the hit target.
                    var amountWidth = Math.Clamp(Mathf.Ceil(Mono.GetStringSize(amount,fontSize:23).X)+2,92,252);
                    Text(quote.Label,1210,y+26,360-amountWidth,23,enabled ? Soot : MutedInk);
                    var printed = Text(amount,1577-amountWidth,y+26,amountWidth,23,Burgundy,Mono,true);
                    page.SetMeta("quote_price_"+i,printed);
                    var separateDate = quote.Cutoff != deadline;
                    var warning = enabled && display && !quote.Sketch.Complete;
                    // The date on the masthead only applies to the lead quote.
                    // Give a different deadline precedence over the residual balance.
                    var left = separateDate && enabled ? T("By ", "До ") + Dated(quote.Cutoff) : estimate;
                    var right = enabled ? CrewLine(quote) + "  →" : T("Why?  →", "Почему?  →");
                    var leftWidth = Math.Clamp(Mathf.Ceil(Body.GetStringSize(left,fontSize:19).X)+2,155,242);
                    var rightX = 1210 + leftWidth + 9;
                    Text(left,1210,y+51,leftWidth,19,!enabled || quote.AtRisk ? Burgundy : Ink,Body);
                    if (warning) Fill(rightX-3,y+29,1580-rightX,28,Burgundy);
                    Text(right,rightX,y+51,1571-rightX,19,warning ? Chalk : Burgundy,Body,true);
                    Hit("quote"+i,QuoteDetails(quote),1199,y,393,58,() => read(quote));
                }
            }
            else
            {
                var target = closed ? T("Open records  →","Открыть архив  →") : T("Read the season  →","Книга сезона  →");
                Text(target,1210,208,358,25,Burgundy);
                Hit("day-book",target,1200,144,391,95,closed ? game.OpenArchiveCabinet : game.OpenHeadquartersWeek);
            }

            // Keep the entire fixture list in one chronological strip. The first
            // row itself opens the match, rather than a duplicate first-match tile.
            Text(T("FIXTURES","МАТЧИ КЛУБА"),1211,288,358,26,Chalk);
            int index = 0;
            foreach (var fixture in dates.Take(3))
            {
                int y = 297 + index++ * 60;
                var home = game._simulator.MatchdayVenueFor(group.Id,fixture.Id) == MatchdayVenue.Home;
                Rule(1209,y,370,new Color("635e55"));
                bool crossYear=fixture.Date.Year!=World.CurrentDate.Year;
                Text(fixture.Date.ToString("dd.MM"),1211,y+(crossYear?25:38),83,22,Brass,Mono);
                if(crossYear) Text(fixture.Date.Year.ToString(),1211,y+49,83,19,Dust,Mono);
                Badge(fixture.HomeClubId == group.ClubId ? fixture.AwayClubId : fixture.HomeClubId,1300,y+8,43);
                Text(Opponent(fixture),1355,y+25,218,23,Chalk);
                Text(home ? T("Home", "Дома") : City(fixture),1355,y+50,223,19,Dust,Body);
                Hit(index == 1 ? "match" : "date"+index,Date(fixture)+" · "+FixtureName(fixture),1200,y,393,59,() => Inspect(fixture));
            }
            if (next == null)
            {
                Text(T("No fixtures","Матчей нет"),1212,350,360,26,Dust);
                Text(T("Calendar  →","Календарь  →"),1212,400,360,25,Brass);
                Hit("match",FixtureName(null),1200,308,393,130,game.OpenNoticeboard);
            }
        }

        private void ClubPremises()
        {
            var programme = game._simulator.InspectRoomProgramme(group.Id);
            var (tier, key) = RoomDevelopment(rented, programme);
            var place = game.PremisesTitle(rented, programme);
            var premises = game._simulator.PreviewHeadquarters(group.Id);
            var plate = UseRoomLibrary ? PhaseSixArt.Environment(key) : null;
            var photo = new TextureRect
            {
                Name = "hq-front-plate",
                Texture = plate ?? Room, MouseFilter = Control.MouseFilterEnum.Ignore, ShowBehindParent = true,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                SelfModulate = RoomDaylight(World.CurrentDate), AccessibilityName = place
            };
            page.AddChild(photo);
            photo.SetAnchor(Side.Left, 264 / Width, false);
            photo.SetAnchor(Side.Right, 1192 / Width, false);
            photo.SetAnchor(Side.Bottom, 384 / Height, false);
            if (plate != null)
                RoomTextiles(photo, key).SetShaderParameter("dye", colours.Palette.Accent);
            Fade(264,0,928,130,.91f,.0f);
            Fade(264,248,928,136,.0f,.97f);
            // The blank plaster is specific to the basement photograph.
            if (plate != null && key == "01-basement") HangGroupFlag();

            // The same club thread runs through the title, the room tier and the sewn end of the scarf.
            var dye = colours.Palette;
            Fill(264,0,13,384,dye.Deep);
            Fill(277,0,4,384,dye.Accent);
            Fill(281,0,2,384,Chalk);
            var city = game.AtlasCityLabel(group.Locality ?? club.City);
            Text(T("HEADQUARTERS", "ШТАБ-КВАРТИРА") + "   /   " + city.ToUpperInvariant(),304,33,662,19,Dust,Mono);
            Text(game.OrganizationName(group.Id).ToUpperInvariant(),301,84,857,45,Chalk);
            Fill(980,5,199,46,dye.Deep);
            for (int stripe = 0; stripe < 3; stripe++) Fill(987 + stripe*10,5,5,46,colours.TextOnDeep);
            Text($"0{tier} / 04",1025,37,139,26,colours.TextOnDeep,Mono,true);
            Text(place.ToUpperInvariant(),304,316,570,27,Chalk);
            Fill(907,284,268,45,new Color("111517dc"));
            Text(T("Enter the room   →", "Зайти в комнату   →"), 913,315,245,23,Brass,null,true);
            var cost = rented ? premises.WeeklyRent : premises.CostToRent;
            var note = rented && premises.NextRentDueOn is { } due
                ? T("Rent due ", "Платёж за аренду ") + game.OverviewDate(due) + "  ·  " + game.Money(cost)
                : !rented ? T("Deposit and first week", "Залог и первая неделя") + "  ·  " + game.Money(cost)
                : T("Weekly rent", "Аренда за неделю") + "  ·  " + game.Money(cost);
            var after = group.Cash - cost;
            var balance = after < 0 ? T("Short by ", "Не хватает ") + game.Money(-after)
                : T("After payment ", "После оплаты ") + game.Money(after);
            if (rented && programme.Fitted)
                note += "   /   " + T("Places ", "Мест ") + premises.IndoorCapacity;
            Text(note,304,360,575,22,Chalk,Body);
            Text(balance,884,360,285,22,after < 0 ? new Color("ffa28b") : Chalk,Body,true);
            Hit("room", place + " · " + note + " · " + balance,264,0,928,384,() => read(null));
            CoverRecord();
        }

        // Pin a real accession, issue or trip. With no past record the key holder's file leads to the council.
        private void CoverRecord(bool sidebar = false)
        {
            var collection = game.MuseumEntries(group.Id);
            var held = game._simulator.CurrentHeadquartersCase(group.Id);
            var item = held == null ? collection.LastOrDefault() : collection.FirstOrDefault(e => e.Id == held.Item);
            var paper = game._simulator.FanzineIssuesOf(group.Id).LastOrDefault();
            var awayStamp = World.PassportStamps.LastOrDefault(s => s.OrganizationId == group.Id && s.Venue == MatchdayVenue.Away);
            Texture2D portrait = null;
            string material = "membership_card";
            string kind = T("MEMBERS", "СОСТАВ");
            string description = game.OrganizationName(group.Id);
            string action = T("Council", "В совет");
            Action open = game.OpenMeetingTable;
            if (group.LeaderId is { } leader && World.Characters.TryGetValue(leader, out var person))
            {
                kind = T("GROUP LEADER", "РУКОВОДИТЕЛЬ ГРУППЫ");
                portrait = game.SupporterMark(leader);
                description = game.CharacterName(person.Id);
                action = T("Profile", "Личное дело");
                open = () => game.OpenMemberProfile(leader);
            }
            if (held == null && awayStamp != null && (paper == null || awayStamp.Date >= paper.PublishedOn)
                && (item == null || awayStamp.Date >= item.AccessionedOn))
            {
                material = "ticket";
                kind = T("LAST AWAY TRIP", "ПОСЛЕДНИЙ ВЫЕЗД") + "   /   " + game.MatchDate(awayStamp.Date);
                var played = World.Fixtures.FirstOrDefault(f => f.Id == awayStamp.FixtureId);
                portrait = played == null ? null : StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(
                    World.GroundIdOf(played)?.Value));
                description = game.AtlasCityLabel(awayStamp.City) + "   /   " +
                    (played == null ? awayStamp.Ground : game.GroundName(played));
                action = T("Matchday", "День матча");
                open = () => game.OpenMatchday(awayStamp.FixtureId);
            }
            else if (held == null && paper != null && (item == null || paper.PublishedOn >= item.AccessionedOn))
            {
                material = "fanzine";
                kind = T("IN PRINT", "ВЫШЕЛ НОМЕР") + "   /   " + game.MatchDate(paper.PublishedOn);
                portrait = PhaseSixArt.Environment("print-workshop");
                description = paper.Title;
                action = T("Read", "Читать");
                open = () => game.OpenPrintedFanzine(paper.Id);
            }
            else if (item != null)
            {
                material = item.Gift != null ? "ticket" : "museum_label";
                kind = (held != null ? T("HQ CASE", "ВИТРИНА ШТАБА") : T("IN THE COLLECTION", "В КОЛЛЕКЦИИ"))
                    + "   /   " + game.MatchDate(held?.Since ?? item.AccessionedOn);
                // A stored object must never inherit the leader portrait from the empty-desk fallback.
                portrait = item.Source != null ? game.EventPlate(item.Source).Texture :
                    item.Gift is { } ticket ? StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(
                        World.GroundIdOf(World.Fixtures.Single(f => f.Id == ticket.Fixture))?.Value)) : null;
                description = item.Name;
                action = held != null ? T("Inspect", "Осмотреть") : T("Museum", "В музей");
                open = () => game.OpenCaseObject(group.Id,item.Id);
            }
            if (sidebar)
            {
                Fill(9,314,238,138,new Color("e5d9bb"));
                Photo(Art(material),9,314,238,138);
                Fill(9,314,238,138,new Color("eddfc3dc"));
                if (portrait != null) Photo(portrait,17,322,67,67);
                else Badge(club.Id,17,322,67);
                string tag = material switch
                {
                    "museum_label" => held != null ? T("HQ CASE","ВИТРИНА") : T("COLLECTION","КОЛЛЕКЦИЯ"),
                    "ticket" => T("TICKET","БИЛЕТ"),
                    "fanzine" => T("FANZINE","ФАНЗИН"),
                    _ => portrait != null ? T("LEADER","РУКОВОДИТЕЛЬ") : T("MEMBERS","СОСТАВ")
                };
                Text(tag,93,344,146,18,Burgundy);
                Text(action + " →",93,378,146,21,Burgundy);
                Rule(18,399,219,new Color("aa957c"));
                Text(description,18,434,218,25,Soot);
                Hit("keepsake",kind + " · " + description + " · " + action,9,314,238,138,open);
                return;
            }
            Fill(264,386,928,91, new Color("e4d7b8"));
            Photo(Art(material),264,386,928,91);
            Fill(264,386,928,91,new Color("e8d9bcaa"));
            if (portrait != null) Photo(portrait,273,392,78,78);
            else Badge(club.Id,273,392,78);
            Text(kind,371,419,581,19,colours.Palette.Deep,Mono);
            Text(description,370,459,581,30,Soot);
            for (int i = 0; i < 7; ++i) Fill(965,390+i*13,2,7,new Color("857967"));
            Text(action + "   →",984,445,185,24,colours.Palette.Deep,null,true);
            Hit("keepsake", kind + " · " + description + " · " + action,264,386,928,91,open);
        }

        private void Meter(int y, string title, int value)
        {
            Text(title,17,y,149,25,Chalk);
            Text(value.ToString()+"/100",158,y,89,20,Dust,Mono,true);
            Fill(18,y+13,228,15,new Color("383937"));
            Fill(18,y+13,228*Math.Clamp(value,0,100)/100f,15,Grass);
            Frame(18,y+13,228,15,new Color("9b9b8e"));
            for (var tick = 1; tick < 10; tick++)
                Fill(18 + tick * 22.8f, y+14, 2, 13, new Color("111717b3"));
        }

        private void Quotes(int x, int y, int width, int height, Color ink, Color line, Color figure, bool balance = false)
        {
            if (options.Count == 0)
            {
                Text(T("Season book  →","Книга сезона  →"),x+10,y+38,width-20,25,ink);
                Hit("week-book",Topic,x,y,width,height,game.OpenHeadquartersWeek);
                return;
            }
            int i = 0;
            foreach (var quote in options.Take(2))
            {
                var top = y + height*i++;
                Rule(x,top,width,line);
                var amount = game.Money(quote.Price);
                var cost = quote.Reason != null ? "×  " + amount : amount;
                var available = quote.Reason == null && quote.Cutoff >= World.CurrentDate;
                Text(quote.Label,x+6,top+(available ? 25 : height/2+9),width-(balance ? 224 : 95),26,ink);
                if (available)
                    Text(CrewLine(quote)+"   ·   "+quote.Cutoff.ToString("dd.MM"),x+6,top+height-8,
                        width-(balance ? 224 : 95),19,display && !quote.Sketch.Complete ? figure : ink,Body);
                Text(cost,x+width-(balance ? 211 : 90),top+height/2+9,82,25,figure,Mono,true);
                if (balance) Text(game.Money(quote.After),x+width-117,top+height/2+9,105,25,ink,Mono,true);
                Hit("quote"+i,QuoteDetails(quote),x,top,width,height,() => read(quote));
            }
        }

        private void ClubStrip()
        {
            var visits = game._simulator.OrganizationPassport(group.Id);
            Photo(Cut("ref16",269,207,904,320) ?? Art("world_ground_gate")
                ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"),0,486,362,202,.72f);
            var trip = away == null ? null : game._simulator.MatchdayPlanFor(group.Id,away.Id);
            var road = away != null && (trip != null
                ? JourneyProgramme.Cover(trip.OptionId) == ProgrammeVehicle.Coach
                : CityJourneyRegistry.RegularBus(World,club.Id,away));
            if ((road ? CoachPrint() ?? Art("world_ground_gate") :
                    Cut("prod_hq",477,724,292,109) ?? Art("world_station_platform")) is { } travel)
                Photo(travel,369,486,319,202);
            else
                RailPrint();
            if ((Cut("ref07",558,239,753,261) ?? PhaseSixArt.Environment("print-workshop")) is { } tifo)
                Photo(tifo,695,486,319,202);
            else
            {
                var palette = TerraceDesign.ResolveClubTheme(club).Palette;
                Fill(695,486,319,202,palette.Deep);
                for (var stripe = 0; stripe < 7; stripe++) Fill(704+stripe*45,486,19,202,palette.Accent);
                Badge(club.Id,805,534,100);
            }
            Fade(0,486,1014,63,.95f,.04f);
            Fade(0,576,1014,112,0,.99f);
            Text(T("MATCH ALBUM","АЛЬБОМ МАТЧЕЙ"),16,522,330,30,Chalk);
            var visit = visits.Entries.LastOrDefault();
            var albumTitle = visit == null ? T("Open the first page","Открыть первую страницу")
                : game.AtlasCityLabel(visit.City) + "   /   " + visit.Score;
            Text(albumTitle,17,642,327,26,Chalk);
            Text(T("Tickets ","Билеты ") + visits.Entries.Count + T("   /   Grounds ","   /   Арены ") +
                visits.Grounds.Count,17,677,330,21,Dust,Body);
            Hit("album",albumTitle,0,486,362,202,() =>
            {
                if (visit != null) game.OpenVisit(visit.FixtureId);
                else
                {
                    game.ShowWorkspace(Workspace.Museum);
                    game.ReadPaper(game._collectionBook,"visits");
                }
            });
            Text(T("AWAY","ВЫЕЗД"),386,522,280,30,Chalk);
            Text(City(away),386,645,285,31,Chalk);
            var action = away == null ? T("View the calendar","Календарь")
                : trip != null ? T("Open booking","К брони") : T("Travel terms","Условия поездки");
            Text(action + "   →",386,676,285,22,Dust,Body);
            Hit("away",FixtureName(away),369,486,319,202,() => Inspect(away));
            Text(T("TIFO","ПЕРФОРМАНС"),711,522,285,30,Chalk);
            Text(T("Open workshop  →","В мастерскую  →"),711,668,285,26,Chalk);
            Hit("workshop",T("Workshop","Мастерская"),695,486,319,202,game.OpenWorkBench);

            Text(T("CONTACTS","ОТНОШЕНИЯ"),1036,522,296,30,Chalk);
            int i = 0;
            var contacts = World.Organizations.Values.Where(o => o.Id != group.Id);
            if (World.CircuitOrigin is { } pin && CircuitRegister.For(pin.Key).Schedule != null)
            {
                var opponents = game._simulator.UpcomingMatchdays(group.Id)
                    .Select(f => f.HomeClubId == group.ClubId ? f.AwayClubId : f.HomeClubId).Distinct().ToList();
                contacts = contacts.OrderByDescending(o => o.ClubId == group.ClubId)
                    .ThenByDescending(o => World.Clubs[o.ClubId].City == club.City)
                    .ThenBy(o => opponents.IndexOf(o.ClubId) is var ix && ix >= 0 ? ix : int.MaxValue)
                    .ThenBy(o => o.Id.Value);
            }
            foreach (var org in contacts.Take(3))
            {
                var contact = game._simulator.ViewIceberg(group.Id,org.Id);
                var y = 535 + 50*i++;
                Rule(1036,y,299,new Color("787569"));
                Badge(org.ClubId,1035,y+5,41);
                Text(game.OrganizationName(org.Id),1084,y+23,244,20,Chalk);
                Text(game.TierName(contact.Tier.Visible),1084,y+46,244,19,Dust,Body);
            }
            if (i < 3) Text(T("Open iceberg  →","К айсбергу  →"),1036,668,285,23,Dust);
            Hit("contacts",T("Contacts","Отношения"),1021,486,328,202,() => game.ShowWorkspace(Workspace.Relationships));
            MiniMap();
            foreach (var (x,w) in new[] { (1,360),(369,319),(695,319),(1021,328),(1356,242) })
                Frame(x,486,w,202,new Color("a69d88"),1.5f);
        }

        private void RailPrint()
        {
            Fill(369,486,319,202,new Color("312f30"));
            for (int i = 0; i < 10; i++)
            {
                var x = 373 + i*32;
                Fill(x,486,16,202,new Color("39373a"));
            }
            Rule(382,559,292,Chalk,3);
            Rule(382,571,292,Chalk,3);
            for (int i = 0; i < 3; i++)
            {
                var x = 384 + i*100;
                Fill(x,541,88,49,Red);
                Frame(x,541,88,49,Chalk,2);
                for (int j = 0; j < 4; j++) Fill(x+7+j*20,548,13,16,Chalk);
                layers.Add(() => {
                    page.DrawCircle(new Vector2(x+15,592),7,Chalk);
                    page.DrawCircle(new Vector2(x+72,592),7,Chalk);
                });
            }
        }

        private void MiniMap()
        {
            Fill(1356,486,242,202,new Color("111619"));
            Vector2 Point(Vector2 p) => new Vector2(1358,523) + p*7.7f;
            if (PilotAtlasData.Cities.ContainsKey(club.City))
            {
                foreach (var shape in PilotAtlasData.Land)
                {
                    var path = shape.Select(Point).ToArray();
                    layers.Add(() => page.DrawColoredPolygon(path,new Color("625e56")));
                }
                for (var x = 1371; x < 1593; x += 31) Fill(x,525,1,160,new Color("ffffff23"));
                for (var y = 535; y < 688; y += 28) Rule(1358,y,238,new Color("ffffff23"));
                var origin = Point(PilotAtlasData.Cities[club.City]);
                if (away != null && PilotAtlasData.Cities.TryGetValue(World.VenueOf(away).City,out var destination))
                    layers.Add(() => page.DrawDashedLine(origin,Point(destination),Chalk,3,6));
                foreach (var city in PilotAtlasData.Cities.Where(c => World.Clubs.Values.Any(t => t.City == c.Key)))
                {
                    var p = Point(city.Value);
                    layers.Add(() => {
                        page.DrawCircle(p,7,Chalk);
                        page.DrawCircle(p,5,city.Key == club.City ? Brass : Red);
                    });
                }
            }
            else if (club.HomeVenueId is { } ground && World.Venues.TryGetValue(ground,out var venue)
                && CityJourneyRegistry.Positions.TryGetValue(venue.CityId,out var own))
            {
                var places = CityJourneyRegistry.Positions.Values.Where(p => p.Country == own.Country).ToArray();
                double west = places.Min(p => p.Longitude), north = places.Max(p => p.Latitude);
                double dx = places.Max(p => p.Longitude) - west, dy = north - places.Min(p => p.Latitude);
                var ratio = Math.Min(205/dx,119/dy);
                Vector2 Project(CityPosition p) => new(1476f + (float)((p.Longitude-west-dx/2)*ratio),
                    590f + (float)((north-p.Latitude-dy/2)*ratio));
                var origin = Project(own);
                if (away != null && World.GroundIdOf(away) is { } target && World.Venues.TryGetValue(target,out var end)
                    && CityJourneyRegistry.Positions.TryGetValue(end.CityId,out var stop) && stop.Country == own.Country)
                    layers.Add(() => page.DrawDashedLine(origin,Project(stop),Brass,3,6));
                foreach (var marker in places)
                    layers.Add(() => page.DrawCircle(Project(marker),marker == own ? 6 : 3,marker == own ? Brass : Chalk));
            }
            else Photo(Art("world_station_hall") ?? GD.Load<Texture2D>("res://art/world-land.svg"),1356,486,242,202,.65f);
            Fade(1357,612,240,74,0,.92f);
            Text(T("Routes  →","Маршруты  →"),1371,667,210,23,Chalk);
            Text(T("ATLAS","КАРТА"),1370,522,210,30,Chalk);
            Hit("atlas",T("Travel map","Карта выездов"),1356,486,242,202,game.OpenTravelMap);
        }

        private void PressPage()
        {
            var black = new Color("201f1a");
            var vermilion = new Color("902219");
            var stock = new Color("e1d3b8");
            Fill(0,0,Width,692,stock);
            if (Art("material_paper") is { } grain)
                layers.Add(() => page.DrawTextureRect(grain,new Rect2(0,0,1600,692),true,new Color(1,1,1,.51f)));
            Edge(17,11,1565,black,4);
            Text(T("THE STAND","ТРИБУНА"),20,132,650,138,black,Serif);
            Fill(681,26,6,115,black);
            Text(game.OrganizationName(group.Id).ToUpperInvariant(),712,67,563,43,black);
            Text((game.AtlasCityLabel(group.Locality ?? club.City)) + "   /   " + World.CurrentDate.ToString("dd.MM.yyyy"),713,110,550,27,vermilion,Mono);
            Hit("council",game.OrganizationName(group.Id),689,17,583,131,game.OpenMeetingTable);
            Frame(1295,26,274,112,vermilion,4);
            Text(T("GROUP FUNDS","КАССА ГРУППЫ"),1313,62,236,23,vermilion,Mono);
            Text(Cash,1310,119,237,53,vermilion,null,true);
            Hit("cash",T("Accounts","Касса"),1292,21,283,122,() => game.OpenAccounts("audit"));
            Rule(19,155,1560,black,7);
            Rule(19,168,1560,black,2);

            Photo(Cut("ref13",496,180,839,341) ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"),22,186,939,365);
            Fade(22,400,939,151,0,.98f);
            Fill(22,186,258,47,vermilion);
            Text(T("NEXT MATCH","БЛИЖАЙШИЙ МАТЧ"),36,220,229,26,Chalk);
            Text(FixtureName(next),43,525,895,61,Chalk,Serif);
            Hit("match",FixtureName(next),22,186,939,365,() => Inspect(next));
            Text(Date(next) + "   /   " + City(next),25,599,484,34,black);
            Text(next == null ? "" : game.GroundName(next),495,598,464,26,black,Serif,true);
            Rule(22,618,939,black,2);
            Text(T("IN THE GROUP","В СОСТАВЕ") + "   "+Members,24,664,328,25,vermilion,Mono);
            var names = group.Members.Where(m => WorldState.IsCurrentMember(m.Value))
                .Select(m => game.CharacterName(m.Key));
            Text(string.Join("   /   ",names),321,665,634,27,black,Serif,true);
            Hit("roster",T("Members","Участники"),22,620,939,64,() => game.ShowWorkspace(Workspace.Group));

            Fill(984,185,2,493,black);
            Text(Topic.ToUpperInvariant(),1011,240,554,52,black);
            Text(Limit+"   "+(decision == null ? "" : " /   " + Opponent(decision)),1012,285,547,26,vermilion,Serif);
            Text(T("PROPOSAL","ВАРИАНТ"),1014,332,281,21,black,Mono);
            Text(T("PRICE","ЦЕНА"),1310,332,120,21,black,Mono,true);
            Text(T("LEFT","ОСТАТОК"),1438,332,124,21,black,Mono,true);
            Quotes(1008,346,565,62,black,black,vermilion,true);
            Rule(1008,474,565,black,5);
            Text(T("ON THE ROAD","ВЫЕЗД"),1011,537,272,45,vermilion);
            Text(Date(away),1268,532,296,29,black,Serif,true);
            Text(City(away),1011,597,552,43,black,Serif);
            Hit("away",FixtureName(away),1008,482,563,132,() => Inspect(away));
            Fill(1008,620,565,58,black);
            Text(T("Read the season book   →","Книга сезона   →"),1025,661,517,30,Chalk);
            Hit("week",T("Season book","Книга сезона"),1008,620,565,58,game.OpenHeadquartersWeek);
        }

        private void MatchPage()
        {
            var stock = new Color("efd8a4");
            var dark = new Color("111923");
            Fill(0,0,Width,692,dark);
            Photo(Cut("ref02",570,3,683,756) ?? Art("world_ground_gate") ?? Room,0,0,1054,692);
            Fade(0,0,1054,256,.88f,0);
            Fade(0,262,1054,430,0,.98f);
            Fill(0,0,12,692,Red);
            Text(game.OrganizationName(group.Id).ToUpperInvariant(),49,61,760,36,Chalk);
            Text((game.AtlasCityLabel(group.Locality ?? club.City)).ToUpperInvariant(),49,103,620,24,Brass,Mono);
            Hit("group",game.OrganizationName(group.Id),25,5,755,119,game.OpenMeetingTable);
            if (next != null)
            {
                Badge(next.HomeClubId,809,22,94);
                Badge(next.AwayClubId,916,22,94);
            }
            Text((next == null ? T("Calendar","Календарь") : FixtureName(next)).ToUpperInvariant(),45,510,970,92,Chalk);
            Text(Date(next) + "    /    " + City(next) + (next == null ? "" : "    /    " + game.GroundName(next)),
                51,567,949,33,Chalk,Body);
            Hit("match",FixtureName(next),20,125,1011,461,() => Inspect(next));
            Rule(49,593,957,Chalk,2);
            Text(next == null ? T("CALENDAR   →","КАЛЕНДАРЬ   →") : T("MATCH CENTRE   →","К МАТЧУ   →"),49,661,373,38,Brass);
            Hit("stadium",FixtureName(next),33,600,390,84,() => Inspect(next));
            Text(T("Away","Выезд")+"   /   "+City(away)+"   "+ Date(away),437,658,572,26,Chalk,Body,true);
            Hit("away",FixtureName(away),434,600,597,84,() => Inspect(away));

            Fill(1054,0,546,692,stock);
            if (Art("material_paper") is { } grain)
                layers.Add(() => page.DrawTextureRect(grain,new Rect2(1054,0,546,692),true,new Color(1,1,1,.48f)));
            for (int j=0;j<23;j++)
            {
                int y = j*31;
                layers.Add(() => page.DrawCircle(new Vector2(1054,y),7,dark));
            }
            Fill(1079,19,500,78,dark);
            Text(options.Count == 0 ? T("WEEK","НЕДЕЛЯ") : T("ORDER FORM","ЗАЯВКА"),1098,74,327,43,stock);
            Text(decision?.Date.ToString("dd.MM") ?? "—",1406,73,154,37,stock,Mono,true);
            Text(Topic.ToUpperInvariant(),1084,171,486,49,dark);
            Text(decision == null ? game.OrganizationName(group.Id) : Opponent(decision),1086,227,486,36,dark,Serif);
            Text(Limit.ToUpperInvariant(),1086,278,474,26,Red,Mono);
            Text(T("COST","ЦЕНА"),1313,324,124,20,dark,Mono,true);
            Text(T("LEFT","ОСТАТОК"),1446,324,124,20,dark,Mono,true);
            Quotes(1080,338,497,60,dark,dark,Red,true);
            Rule(1081,460,496,dark,3);
            Text(T("FUNDS","КАССА"),1087,512,206,27,dark,Mono);
            Text(Cash,1310,516,254,39,dark,Mono,true);
            Hit("cash",T("Accounts","Касса"),1079,464,498,69,() => game.OpenAccounts("audit"));
            layers.Add(() => page.DrawDashedLine(new Vector2(1055,548),new Vector2(1600,548),dark,2,9));
            Fill(1081,571,494,92,Red);
            Text(options.Count == 0 ? T("JOURNAL  →","ЖУРНАЛ  →") : T("COMPARE OPTIONS  →","СРАВНИТЬ ВАРИАНТЫ  →"),1105,633,452,38,Chalk);
            Hit("compare",T("Read the journal","Открыть журнал"),1081,571,494,92,() => read(null));
        }
    }
}
