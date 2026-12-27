using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OrganizationId? _cityHost;
    private DateOnly? _visitDate;
    private CityActivity? _townFilter;
    private string ActivityTitle(CityActivity kind) => kind switch
    {
        CityActivity.PrintTable => BiographyText("At the print table","За печатным столом"),
        CityActivity.Training => BiographyText("Supporters’ training","Тренировка болельщиков"),
        CityActivity.SupportersPub => BiographyText("Pub quiz · Club history","Викторина в пабе · История клуба"),
        CityActivity.ClubShop => BiographyText("Club shop · Scarf care","Клубный магазин · Уход за шарфами"),
        CityActivity.Square => BiographyText("Poster exchange","Обмен афишами"),
        _ => BiographyText("Exhibition tour","Экскурсия по выставке")
    };

    private string CityReason(CityBlock block) => block switch
    {
        CityBlock.WrongCity => BiographyText("This meeting is outside your home town.","Встреча за пределами вашего города."),
        CityBlock.MembersOnly => BiographyText("Only members can visit the group collection.","В коллекцию допускают только участников группы."),
        CityBlock.NoExhibition => BiographyText("The group has no open exhibition.","У группы сейчас нет открытой выставки."),
        CityBlock.Fixture => BiographyText("Matchday. The hosts are unavailable.","День матча. Организаторы заняты."),
        CityBlock.Reserved => BiographyText("Another gathering is already scheduled.","На этот день уже назначена встреча."),
        CityBlock.Stocktake => BiographyText("Inventory after the takeover. No workshops this week.",
            "Идёт инвентаризация после смены владельца. На этой неделе занятий нет."),
        CityBlock.Renovation => BiographyText("The work tables are being refitted.","Идёт переоборудование рабочих мест."),
        CityBlock.Full => BiographyText("All places are taken.","Мест не осталось."),
        CityBlock.NoHost => BiographyText("No local host is available.","Сегодня некому провести встречу."),
        CityBlock.Hours => BiographyText("Two free hours are needed.","Нужны два свободных часа."),
        CityBlock.Funds => BiographyText("Your personal funds fall short.","Не хватает личных средств."),
        CityBlock.AlreadyVisited => BiographyText("A visit is on your record for today.","Сегодня вы уже были на встрече."),
        CityBlock.AlreadyMet => BiographyText("You have already met today's host.","Сегодня вы уже встречались с ведущим."),
        CityBlock.Dissolved => BiographyText("The host group has closed.","Группа прекратила работу."),
        _ => BiographyText("Closed.","Закрыто.")
    };

    private string VisitTitle(CityVisit visit) =>
        ActivityTitle(visit.Activity) + "   /   " + FiledPlace(visit.Place) + "   ·   " + _world.Characters[visit.Host].Name;

    private string CityReplyText(CityVisit visit,HistoricalEvent reply)
    {
        if (reply.Type == CityVisit.Declined) return BiographyText("You left after the meeting.","Вы ушли после встречи.");
        return visit.Activity switch
        {
            CityActivity.SupportersPub => BiographyText("You helped check the quiz answers against old programmes.",
                "Вы помогли сверить ответы викторины со старыми программками."),
            CityActivity.ClubShop => BiographyText("You stayed to sort the donated scarves.","Вы остались разобрать подаренные шарфы."),
            CityActivity.Square => BiographyText("You stayed to take down the poster tables.","Вы помогли убрать столы после обмена афишами."),
            CityActivity.PrintTable => BiographyText("You stayed for a volunteer shift at the print table.",
                "Вы остались помогать в печатной мастерской."),
            CityActivity.Training => BiographyText("You attended a logistics class after training.",
                "После тренировки вы сходили на занятие по логистике."),
            _ => BiographyText("You worked a group shift after the tour.",
                "После экскурсии вы отработали смену в мастерской группы.")
        };
    }

    // Keep the speaker, the separator and the fee in UI order. Isolates
    // are presentation only and never enter a personal entry or a save.
    private static string PrintRun(string value) =>
        value?.Any(c=>c is >= '\u0590' and <= '\u08ff')==true ? "\u2067"+value+"\u2069" : value;
    private static string ProofLanguages(NeighbourhoodVoices.TwoTexts pair) =>
        PrintRun(pair.EditorText)+" + "+PrintRun(pair.ReaderText);

    private string InterviewCaption(OralLeaf page)
    {
        var subject=NeighbourhoodVoices.Subject(_world,page.Group);
        var line=BiographyText(subject.Title,subject.Ru)+"   ·   "+_world.Characters[page.Host].Name;
        if(page.Partner is not { } partner) return line+BiographyText("   /   Private notebook","   /   Личная тетрадь");
        line+=" + "+_world.Characters[partner].Name+"   /   ";
        if(page.Bilingual(_world) && NeighbourhoodVoices.Pair(_world,page.Host,partner) is { } pair)
            line+=ProofLanguages(pair)+(page.Edition==OralEdition.CoEdited ? BiographyText(" · with "," · вычитка с ")+
                _world.Characters[pair.Reader].Name : "")+"   /   ";
        else if(page.Edition==OralEdition.Parallel)
            line+=NeighbourhoodVoices.JointLanguage(_world,page.Host,partner)+"   /   ";
        if(page.Derby is { } match)
        {
            var game=_world.Fixtures.Single(f=>f.Id==match);
            if(page.Edition==OralEdition.BenchInvitation)
                return line+LongDate(game.Date)+" · "+(page.BenchReport(_world) switch
                {
                    {Met:true} => BiographyText("Iara and Gil met · mutual trust +3","Иара и Гил встретились · взаимное доверие +3"),
                    null => BiographyText("Invitation sent · each side needs its own booking","Приглашение отправлено · каждой стороне нужна своя бронь"),
                    _ => BiographyText("Missed meeting · no change in trust","Встреча не состоялась · доверие без изменений")
                });
            return line+LongDate(game.Date)+(page.DerbyReport(_world) is { } done
                ? BiographyText(" · published "," · напечатано ")+done.Signed.Count+" / 2"
                : BiographyText(" · waiting for signatures"," · ждём подписи"));
        }
        if(OralLeaf.Local(page.Edition))
        {
            var limit=page.Day.AddDays(page.Lifetime());
            var pending=_world.CurrentDate>limit ? BiographyText("expired","срок истёк")
                : BiographyText("by ","до ")+LongDate(limit);
            if(page.Edition==OralEdition.BootSizes)
            {
                if(page.Loan(_world) is { } loan)
                    return line+BiographyText("First cup · pairs lent ","Первый турнир · выдано пар ")+loan.Debutants.Length+
                        " / "+OralLeaf.PairLimit+" · "+LongDate(loan.Cup.EventDate);
                if(page.BootCollection(_world)!=null)
                    return line+BiographyText("Pairs ready · play a cup ","Пары собраны · провести турнир ")+pending;
                var cutoff=page.Day.AddDays(OralLeaf.CollectionDays);
                return line+(_world.CurrentDate>cutoff ? BiographyText("No pairs collected","Собрать пары не успели")
                    : BiographyText("Sort at the food drive by ","Разобрать бутсы на сборе продуктов до ")+LongDate(cutoff));
            }
            if(page.Edition==OralEdition.RotationCard)
                return line+(page.FirstUse(_world,page.Host) is { } cup
                    ? BiographyText("Rotation used · place ","Замены по плану · место ")+cup.Outcome!.TournamentPlace+" / 4 · "+LongDate(cup.EventDate)
                    : BiographyText("Play the cup from ","Турнир с ")+LongDate(page.Day.AddDays(OralLeaf.PracticeDays))+" · "+pending);
            if(page.Edition==OralEdition.ParcelList)
                return line+(page.FirstUse(_world,page.Host) is { } drive
                    ? BiographyText("Four extra food parcels · ","Четыре дополнительных набора · ")+LongDate(drive.EventDate)
                    : BiographyText("Food drive · ","Сбор продуктов · ")+pending);
            string Reading(CharacterId id) => _world.Characters[id].Name+" · "+
                (page.FirstUse(_world,id) is { } use ? LongDate(use.EventDate) : pending);
            return BiographyText(subject.Title,subject.Ru)+BiographyText("   /   Separate readings · ","   /   Отдельные чтения · ")+
                Reading(page.Host)+"   /   "+Reading(partner);
        }
        if(page.Drill(_world) is { } practice)
        {
            var dated=line+BiographyText("Practice · ","Тренировка · ")+LongDate(practice.On);
            return dated+(page.PassingCup(_world) is { } earned
                ? BiographyText(" · Cup place "," · Место на турнире ")+earned.Outcome!.TournamentPlace+" / 4"
                : _world.CurrentDate>=page.Day.AddDays(OralLeaf.Days)
                    ? BiographyText(" · No cup together"," · Вместе не выступили")
                    : BiographyText(" · Three of you at a cup by "," · Сыграйте втроём до ")+LongDate(page.Day.AddDays(OralLeaf.Days)));
        }
        if(page.FirstReading(_world) is { } evening)
            return line+BiographyText("Read together on ","Прочитали вместе ")+LongDate(evening.EventDate)+
                BiographyText(" · +2 stories"," · +2 истории");
        if(_world.CurrentDate.DayNumber-page.Day.DayNumber>OralLeaf.Days)
            return line+BiographyText("No joint reading in six weeks","За шесть недель вместе не выступили");
        if(page.PassingCard(_world) && _world.CurrentDate<=page.Day.AddDays(OralLeaf.DrillDays))
            return line+BiographyText("Reading by ","Чтение до ")+LongDate(page.Day.AddDays(OralLeaf.Days))+
                BiographyText(" or passing drill on Thursday, last date "," или пасы в четверг, последний день ")+LongDate(page.Day.AddDays(OralLeaf.DrillDays));
        return line+BiographyText("Read together by ","Совместное чтение до ")+LongDate(page.Day.AddDays(OralLeaf.Days));
    }

    private void PrintTestimony(VBoxContainer parent,OralLeaf page,string key,CommunityEventId? exhibit=null)
    {
        void Quote(CharacterId id,string part)
        {
            if(exhibit!=null && (page.Edition is OralEdition.ParcelList or OralEdition.BootSizes || page.FirstUse(_world,id)?.Id!=exhibit)) return;
            if(NeighbourhoodVoices.Public(_world,id) is not {Memory:not null} witness) return;
            var text=BiographyText("“"+witness.Memory+"”","«"+witness.MemoryRu+"»");
            if(page.Edition is OralEdition.Parallel or OralEdition.CoEdited)
                text=witness.Original==(_russian ? witness.MemoryRu : witness.Memory)
                    ? PrintRun(witness.Language)+"\n"+text : PrintRun(witness.Language)+"   /   "+PrintRun(witness.Original)+"\n"+text;
            OverviewLabel(parent,_world.Characters[id].Name+"   /   "+text,19,Ink).Name=key+part;
        }
        Quote(page.Host,"-first");
        if(page.Partner is { } partner) Quote(partner,"-second");
    }

    private string LocalPrintContext(CityVisit visit) => visit.City switch
    {
        "São Paulo" when visit.Group==EditorialRegister.Group(1501)=>BiographyText(
            "In the 1980s, Democracia Corinthiana brought votes into club decisions. Here a fictional print room has to decide who gets to sign a banner.",
            "В 1980-х участники движения Democracia Corinthiana голосовали по делам клуба. В этой вымышленной типографии спорят, кто может подписать баннер."),
        "Porto Alegre" when visit.Group==EditorialRegister.Group(1502)=>BiographyText(
            "In March 2015, supporters could invite a friend from the opposing stand into a mixed section. Here two friends draw up their own invitation.",
            "В марте 2015 года болельщики могли позвать друга с трибуны соперников в смешанный сектор. Здесь двое друзей составляют своё приглашение."),
        "Porto Alegre" when visit.Group==EditorialRegister.Group(1503)=>BiographyText(
            "In July 2016, fans from both sides shared a derby bus. These fictional passengers want to agree on a photograph before boarding.",
            "В июле 2016 года болельщики соперников приехали на дерби в одном автобусе. Здесь вымышленные пассажиры ещё до посадки решают, что делать с фотографией."),
        "Salvador" when visit.Group==EditorialRegister.Group(1504)=>BiographyText(
            "Bahia has trained staff in accessible communication. This fictional team tests signs at the ramp. A printed phrase cannot stand in for Libras.",
            "В «Баии» учили сотрудников доступному общению. Эта вымышленная группа проверяет указатели на пандусе. Надпись не заменяет бразильский жестовый язык Libras."),
        "Haifa" when visit.Group==EditorialRegister.Group(1401)=>BiographyText(
            "In Jerusalem, a neighbourhood league began pairing teams for Hebrew and Arabic football practice in 2017. This fictional Haifa group writes its own cards.",
            "В Иерусалиме с 2017 года команды лиги районов вместе учат футбольные слова на иврите и арабском. Вымышленная группа из Хайфы готовит свои карточки."),
        "Sakhnin" when visit.Group==EditorialRegister.Group(1402)=>BiographyText(
            "Bnei Sakhnin won the Israeli Cup in May 2004. The shop, photograph and two recollections are fictional. Each person chooses what to sign.",
            "В мае 2004 года «Бней Сахнин» выиграл Кубок Израиля. Лавка, снимок и оба воспоминания вымышлены. Каждый решает, под чем подписаться."),
        "Nazareth" when visit.Group==EditorialRegister.Group(1415)=>BiographyText(
            "In Jerusalem, supporters founded their own club in 2007. This meeting is fictional. A reader can translate a proposal and still keep a vote private.",
            "В 2007 году болельщики в Иерусалиме создали собственный клуб. На этом вымышленном собрании можно перевести предложение и оставить свой голос в тайне."),
        "Turin" when visit.Group==EditorialRegister.Group(1301)=>BiographyText(
            "In 2014 supporters of Torino and Fiorentina joined an inclusion appeal. The friends here must agree how to account for their own collection.",
            "В 2014 году болельщики «Торино» и «Фиорентины» вместе поддержали инициативу по интеграции. Герои этой истории сами решают, как отчитаться за сбор."),
        "Florence" when visit.Group==EditorialRegister.Group(1302)=>BiographyText(
            "The 2014 appeal followed decades of friendship between sections of the two crowds. The local school and the letters on this table are fictional.",
            "Обращению 2014 года предшествовали десятилетия дружбы между частью болельщиков двух клубов. Местная школа и письма на столе вымышлены."),
        "Livorno" when visit.Group==EditorialRegister.Group(1321)=>BiographyText(
            "A 2013 study by Mark Doidge follows left-wing activists among Livorno supporters. Enzo and Giada have different ideas about signing an appeal.",
            "В 2013 году Марк Дойдж описал левых активистов среди болельщиков Ливорно. У Энцо и Джады разные взгляды на подпись под обращением."),
        "Pisa" when visit.Group==EditorialRegister.Group(1322)=>BiographyText(
            "Mark Doidge wrote about the Pisa and Livorno rivalry in 2013. The shirt collection is a fictional choice for these two groups.",
            "В 2013 году Марк Дойдж писал о соперничестве Пизы и Ливорно. Сбор футболок — вымышленная история этих двух групп."),
        "Lviv" when visit.Group==EditorialRegister.Group(1201)=>BiographyText(
            "In May 2014 Shakhtar played its last match in Donetsk before having to move. Lviv was one of its hosts. Here, two fictional supporters keep different addresses on a match ticket.",
            "В мае 2014 года «Шахтёр» провёл последний матч в Донецке перед вынужденным переездом. Одним из городов, где клуб принимал соперников, стал Львов. Здесь своя вымышленная история."),
        "Lviv" when visit.Group==EditorialRegister.Group(1202)=>BiographyText(
            "In February 2014 groups from rival clubs in Ukraine agreed a truce. The two neighbours at this table decide for themselves what they still want to share.",
            "В феврале 2014 года группы болельщиков соперничающих клубов Украины заключили перемирие. Двое соседей за этим столом сами решают, что им сегодня делать вместе."),
        "Kyiv" when visit.Group==EditorialRegister.Group(1219)=>BiographyText(
            "UEFA’s 2018/19 report describes open football schools for displaced children and their local peers in Ukraine. This group runs its own fictional equipment exchange.",
            "В отчёте УЕФА за 2018/19 описаны открытые футбольные школы в Украине для местных детей и детей из семей переселенцев. У этой вымышленной группы своя история обмена формой."),
        "Diyarbakır"=>BiographyText(
            "Amedspor · In interviews published in 2025, supporters described the importance of Kurdish culture, belonging and encounters with discrimination. Each writer here speaks for themselves.",
            "Amedspor · В интервью, опубликованных в 2025 году, болельщики говорили о значении курдской культуры, чувстве общности и опыте дискриминации. Здесь каждый автор говорит за себя."),
        "Trabzon"=>BiographyText(
            "Trabzonspor · A study of young people in Trabzon traces how stories of the club shape attachment to the city. This scarf carries two different memories.",
            "Trabzonspor · В исследовании о молодёжи Трабзона проследили, как рассказы о клубе влияют на привязанность к городу. С этим шарфом связаны две разные истории."),
        "Van"=>BiographyText(
            "Lake Van · In 2025 Metin Eren described the many ways the lake appears in local tales and songs. A photograph arrives with the away tickets.",
            "Озеро Ван · В 2025 году Метин Эрен описал, как по-разному озеро предстаёт в местных сказаниях и песнях. С билетами на выезд пришёл снимок."),
        "Nicosia"=>BiographyText(
            "Nicosia derby · Omonoia and APOEL. The left–right split in Greek Cypriot football goes back to the late 1940s. Ask each writer where they stand today.",
            "Дерби Никосии · «Омония» и АПОЭЛ. Разделение на левых и правых в футболе греков-киприотов уходит в конец 1940-х. О сегодняшних взглядах спросите самих авторов."),
        "Pýla"=>BiographyText(
            "In 2016 local Greek Cypriot and Turkish Cypriot clubs helped organise a tournament in Pyla. The two tables in this story belong to a fictional event.",
            "В 2016 году местные клубы греков-киприотов и турок-киприотов помогли провести турнир в Пиле. История о двух столах относится к вымышленной встрече."),
        "Beograd"=>BiographyText(
            "In Bari in 1991 Belgrade’s Crvena zvezda won the European Cup on penalties after a goalless final.",
            "В 1991 году в Бари белградская «Црвена звезда» выиграла Кубок европейских чемпионов по пенальти после нулевой ничьей."),
        "Pristina"=>BiographyText(
            "The FFK dates the opening of a separate championship to a game in Pristina on 13 September 1991.",
            "По хронике FFK, 13 сентября 1991 года матчем в Приштине стартовал отдельный чемпионат."),
        "Tirana"=>BiographyText(
            "The first Albanian championship in 1930 had six teams. KF Tirana was one of them.",
            "В первом чемпионате Албании в 1930 году среди шести команд играла «Тирана»."),
        "Glasgow"=>BiographyText(
            "Celtic grew out of relief work in the East End, among families with Irish roots. Rangers remember four young founders from 1872.",
            "У истоков «Селтика» в Ист-Энде стояла помощь бедным, в том числе семьям из Ирландии. В «Рейнджерс» помнят четырёх юношей, основавших клуб в 1872 году."),
        "Belfast"=>BiographyText(
            "East Belfast has Glentoran. Off the Falls Road, a supporters’ museum preserves the green and white hoops of Belfast Celtic, who left the league in 1949.",
            "На востоке города играет «Гленторан». У Фолс-роуд болельщики хранят в музее память о бело-зелёных полосах «Белфаст Селтик». Клуб покинул лигу в 1949 году."),
        "Barcelona"=>BiographyText("In 1919 a Barcelona supporters’ group asked for a space to hold a dance.",
            "В 1919 году болельщики в Барселоне попросили у клуба помещение для танцев."),
        "Bilbao" or "Donostia / San Sebastián"=>BiographyText(
            "At Atotxa in 1976 the two derby captains carried the Ikurriña together.",
            "В 1976 году на дерби на «Атотче» капитаны двух команд вместе вынесли икурринью."),
        "Mostar"=>BiographyText("Velež began as a workers’ club in 1922. Zrinjski traces its roots to 1905 and resumed play in 1992.",
            "В 1922 году рабочие основали «Вележ». «Зриньски» ведёт историю с 1905 года и возобновил выступления в 1992-м."),
        "Sarajevo"=>BiographyText("Railway workers’ families helped form Željezničar. The team entered competition in 1921.",
            "В создании «Железничара» участвовали семьи железнодорожников. В 1921 году команда вышла на соревнования."),
        "Banja Luka"=>BiographyText("Borac began as a workers’ club in 1926 and won the Yugoslav Cup in 1988.",
            "«Борац» появился в 1926 году как рабочий клуб. В 1988-м команда выиграла Кубок Югославии."),
        _=>""
    };

    private void InterviewChoices(VBoxContainer desk,OralOffer note,string blocked)
    {
        var visit=note.Work.Visit;
        var shared=_simulator.InterviewOffer(OralEdition.Shared);
        Rule(desk,Burgundy,1);
        var title=NeighbourhoodVoices.Subject(_world,visit.Group);
        BoldLabel(desk,BiographyText(title.Title,title.Ru)+BiographyText("   /   On this shift instead",
            "   /   Варианты той же смены"),19,Burgundy);
        var row=Columns(desk,8);
        void Choice(OralOffer offer,string label)
        {
            var action=AddButton(row,label,()=>RunCareerAction(()=>
                InterviewCaption(_simulator.RecordInterview(offer)),"read-city-life"));
            action.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            action.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            action.Name="city-oral-"+offer.Edition;
            action.TextDirection=Control.TextDirection.Ltr;
            SetAvailability(action,blocked ?? (offer.Affordable ? null : CityReason(CityBlock.Funds)));
        }
        Choice(note,BiographyText("Private notebook · host trust +2","В тетрадь · доверие ведущего +2"));
        if(shared?.Partner is { } partner)
        {
            var name=_world.Characters[partner].Name;
            Choice(shared,BiographyText("Two voices · −","Два голоса · −")+Money(shared.Fee));
            if(NeighbourhoodVoices.Pair(_world,visit.Host,partner) is { } pair)
            {
                var reader=_world.Characters[pair.Reader].Name;
                var own=_simulator.InterviewOffer(OralEdition.Parallel);
                var sharedProof=_simulator.InterviewOffer(OralEdition.CoEdited);
                if(own!=null || sharedProof!=null) row=Columns(desk,8);
                if(own!=null)
                    Choice(own,(ProofLanguages(pair)==pair.Label ? "" : BiographyText("Solo · ","Самому · "))+ProofLanguages(pair)+BiographyText(" · +1h · −"," · +1 ч · −")+Money(own.Fee));
                if(sharedProof!=null)
                    Choice(sharedProof,BiographyText("Proofread with ","Вычитать с ")+reader+" · −"+Money(sharedProof.Fee));
                var help=sharedProof==null ?
                    BiographyText($"{reader} can proofread the {pair.ReaderText} original. You need {pair.EditorText} for the other page.",
                        $"{reader} берёт на себя текст на языке {pair.ReaderText}. Для второй страницы нужен {pair.EditorText}.")
                    : own==null ? BiographyText($"To work alone you also need {pair.ReaderText} and one more hour.",
                        $"Для самостоятельной вычитки нужны ещё {pair.ReaderText} и один час.")
                    : BiographyText("Both copies keep the original words. Sharing the proof saves you one hour.",
                        "В обоих вариантах сохранятся оригиналы. Совместная вычитка сэкономит вам час.");
                OverviewLabel(desk,help,17,MutedInk).Name="city-proof-terms";
            }
            else if(NeighbourhoodVoices.JointLanguage(_world,visit.Host,partner) is { } lang)
            {
                if(_simulator.InterviewOffer(OralEdition.Parallel) is { } transcript)
                    Choice(transcript,lang+BiographyText(" + translation · +1h · −"," + перевод · +1 ч · −")+Money(transcript.Fee));
                else
                    OverviewLabel(desk,BiographyText($"Copying both originals takes one extra hour and requires {lang} in your profile.",
                        $"Для расшифровки нужен ещё час и язык {lang} в профиле."),17,MutedInk);
            }
            OverviewLabel(desk,name+"   /   "+DisclosedProfile(partner)+BiographyText(
                " · Trust +2. Two voices · +2 stories if both speak at the same story evening within 42 days.",
                " · Доверие +2. «Два голоса» добавят две истории, если оба выступят в один вечер за 42 дня."),17,Ink);
            if(title.LocalEdition is { } local && _simulator.InterviewOffer(local) is { } offer)
            {
                row=Columns(desk,8);
                var derby=OralLeaf.ForDerby(local) ? OralLeaf.NextDerby(_world,visit.Group,visit.On) : null;
                bool rotation=local==OralEdition.RotationCard;
                bool bags=local==OralEdition.ParcelList;
                bool boots=local==OralEdition.BootSizes;
                bool bench=local==OralEdition.BenchInvitation;
                Choice(offer,(bench ? BiographyText("Print an invitation · −","Напечатать приглашение · −")
                    : derby!=null ? BiographyText("Derby captions · −","Подписи к дерби · −")
                    : rotation ? BiographyText("Print two rotation cards · −","Две копии плана замен · −")
                    : boots ? BiographyText("Print sizes only · −","Напечатать только размеры · −")
                    : bags ? BiographyText("Shopping list · −","Список покупок · −")
                    : BiographyText("Separate slips · −","Два листка · −"))+Money(offer.Fee));
                var text=bench && derby!=null ? MatchDate(derby.Date)+BiographyText(
                    " · Iara and Gil want to meet before the derby. If both get in with their own groups, mutual trust rises by 3. No tickets included. No photographs or stories go to print.",
                    " · Иара и Гил хотят встретиться перед дерби. Если каждый пройдёт со своей группой, взаимное доверие вырастет на 3. Билеты отдельно. Снимки и рассказы останутся у вас.")
                    : derby!=null ? MatchDate(derby.Date)+"   /   "+FixtureLabel(derby)+BiographyText(
                    ". Only writers who arrive with the group can sign. Each printed caption earns +2 trust from its writer. If nobody comes, the page stays blank.",
                    ". Подписать текст смогут только те, кто придёт с группой. Каждая публикация даёт +2 к доверию автора. Никто не придёт — полоса останется пустой.")
                    : boots ? BiographyText(
                    "Both sorters must join a food drive within 14 days. Bring one of them to the cup within 42 days of printing. Up to two first-time players borrow boots, +1 each for one cup. No stories go to print.",
                    "За 14 дней соберите обоих помощников на сборе продуктов. Один из них должен прийти на турнир в течение 42 дней со дня печати. До двух дебютантов получат бутсы и дадут по +1 к игре на один кубок. Рассказы останутся у вас.")
                    : rotation ? BiographyText(
                    "One copy for the bench, one for the timekeeper. Bring both authors to a five-a-side cup in 4–21 days for +3 team performance, once. Their stories stay private.",
                    "Один лист на скамейку, второй — хронометристу. Если оба автора придут на турнир с 4-го по 21-й день, команда получит +3 к игре. План действует один раз. Рассказы останутся в тетради.")
                    : bags ? BiographyText(
                    "Print only the shopping list. If both help at a food drive within 14 days, four more bags reach the depot. The stories stay private.",
                    "Печатаем только список. Если за 14 дней оба придут на сбор продуктов, соберут ещё четыре набора. Рассказы останутся в тетради.")
                    : BiographyText(
                    "Each speaker can read once within 42 days, on different nights if needed. Only the words read aloud enter the museum.",
                    "За 42 дня каждый может выступить один раз. Вечера могут быть разными. В музей попадёт только прочитанное вслух.");
                OverviewLabel(desk,text,17,Ink).Name="city-print-terms";
            }
            if(!shared.Affordable) OverviewLabel(desk,CityReason(CityBlock.Funds),17,Burgundy);
        }
        else OverviewLabel(desk,BiographyText("A joint copy needs permission from two people at the table.",
            "Для общей публикации нужно согласие двух собеседников за столом."),17,Ink);
        var city=AtlasCityLabel(visit.City);
        if(NeighbourhoodVoices.Subject(_world,visit.Group)?.History is { } history)
        {
            var context=OverviewLabel(desk,city+"   /   "+BiographyText(history.En,history.Ru),17,MutedInk);
            context.Name="city-context";
            var scope=history.Confidence=="context" ? BiographyText("Background","Контекст") :
                BiographyText("Documented","Подтверждено");
            var source=OverviewLabel(desk,$"{scope} · {history.Outlet} · {history.Published:dd.MM.yyyy}   /   "+
                BiographyText("Fictional interviews","Беседы вымышлены"),16,MutedInk);
            source.Name="city-reference";
            source.MouseFilter=MouseFilterEnum.Pass;
            var checkedOn=BiographyText("Checked ","Проверено ")+history.Checked.ToString("dd.MM.yyyy");
            var url=history.Url;
            int split=url.LastIndexOf('/',url.Length-2)+1;
            source.TooltipText=checkedOn+"\n"+(url.Length>90 && split>8 ? url.Insert(split,"\n") : url);
            source.AccessibilityDescription=checkedOn+"\n"+url;
            return;
        }
        OverviewLabel(desk,city+"   /   "+LocalPrintContext(visit),17,MutedInk).Name="city-context";
    }

    private string ReflectionCaption(SharedReflection source)
    {
        var speaker=CharacterName(source.Host);
        var position=Subjects()[(int)source.Statement.Topic]+" · "+Positions()[2+2*source.Statement.Direction];
        return speaker+"   /   "+position;
    }

    private void ShowShiftReflection(VBoxContainer desk,CityVisit visit)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.Career?.Descriptions?.Find(r=>r.Reflection?.Visit==visit.Receipt) is { } recorded)
        {
            OverviewLabel(desk,SelfSummary(recorded),18,Ink).Name="shift-view-recorded";
            return;
        }
        var offers=_simulator.AfterWorkingTogether().Where(o=>o.Evidence.Visit==visit.Receipt).ToArray();
        if (offers.Length==0) return;
        Rule(desk,RuleInk,1);
        BoldLabel(desk,T("AFTER THE SHIFT","ПОСЛЕ СМЕНЫ"),18,Burgundy);
        OverviewLabel(desk,T("You worked together despite disagreeing. You can leave things as they are or revise one position privately. An earlier public record stays in the archive.",
            "Вы сработались, хотя мнения разные. Можно оставить всё как есть или пересмотреть одну позицию для себя. Прежние заявления останутся в архиве."),17,Ink);
        foreach (var group in offers.GroupBy(o=>o.Evidence.Statement.Topic))
        {
            var first=group.First();
            var credit=first.Evidence.Statement.Source==StatementSource.Interview
                ? T("Interview","Интервью") : T("Open statement","Открытая позиция");
            OverviewLabel(desk,credit+" · "+ReflectionCaption(first.Evidence),18,Burgundy).Name="shift-voice-"+group.Key;
            OverviewLabel(desk,T("My view · ","Моя позиция · ")+Positions()[first.Previous.Value+2],17,Ink);
            if (group.All(o=>o.Evidence.Choice!=ReflectionChoice.Reconsider))
                OverviewLabel(desk,T("With a firm conviction, one meeting is too little to change your mind.",
                    "Уверенность высокая. Одной встречи мало, чтобы изменить мнение."),17,MutedInk);
            foreach (var option in group)
            {
                string text=option.Evidence.Choice==ReflectionChoice.Reconsider
                    ? T("Reconsider · ","Пересмотреть · ")+Positions()[option.Next.Value+2]
                    : T("Stand by it, give it less weight","Сохранить мнение, снизить важность");
                RoomLink(desk,text,()=>RunCareerAction(()=>
                {
                    _simulator.NoteDifference(option);
                    return T("Private reflection filed.","Личная заметка записана.");
                },"read-city-life")).Name="shift-"+option.Evidence.Choice+"-"+group.Key;
            }
        }
    }

    private void ShowCityEncounter(VBoxContainer desk,CityVisit visit)
    {
        var host = _world.Characters[visit.Host].Name;
        var reply = _simulator.CityReply(visit);
        if (reply != null)
        {
            OverviewLabel(desk,CityReplyText(visit,reply),20,Burgundy).Name = "city-answer";
            if (reply.Type==CityVisit.FollowUp) ShowShiftReflection(desk,visit);
            if(_world.Career?.OralHistory?.Find(leaf=>leaf.Visit==visit.Receipt) is { } page)
                PrintTestimony(desk,page,"oral-desk");
            return;
        }
        var offer = _simulator.CurrentCityInvitation();
        if (offer == null)
        {
            OverviewLabel(desk,BiographyText("The visit is over.","Встреча окончена."),19,Burgundy);
            return;
        }
        string question = visit.Activity switch
        {
            CityActivity.SupportersPub => BiographyText("“Someone remembers a different score. Help check the old programmes?”",
                "«Про тот матч называют два разных счёта. Поможешь свериться с программками?»"),
            CityActivity.ClubShop => BiographyText("“The donated scarves need sorting by fabric. Stay for a shift?”",
                "«Нам передали шарфы. Поможешь разобрать их по составу ткани?»"),
            CityActivity.Square => BiographyText("“The posters are packed. Can you help us take the tables down?”",
                "«Афиши упаковали. Поможешь убрать столы?»"),
            CityActivity.PrintTable => BiographyText("“We still have a stack to fold. Can you do a volunteer shift?”",
                "«У нас ещё целая стопка. Останешься помочь с фальцовкой?»"),
            CityActivity.Training => BiographyText("“There’s a logistics class after training. Want to come along?”",
                "«После тренировки занятие по логистике. Пойдём вместе?»"),
            _ => BiographyText("“We need a hand with the display mounts. Can you work a group shift?”",
                "«Надо помочь с креплениями для экспонатов. Выйдешь на смену в мастерской?»")
        };
        var exchange = Columns(desk,12);
        AddCareerPortrait(exchange,_world.Characters[visit.Host],100);
        var voice = ColumnBody(exchange);
        BoldLabel(voice,host,20,Burgundy).Name = "city-speaker";
        var interview=_simulator.InterviewOffer(OralEdition.Notebook);
        if(interview!=null && NeighbourhoodVoices.Subject(_world,visit.Group) is { } subject)
        {
            OverviewLabel(voice,DisclosedProfile(visit.Host),17,MutedInk);
            question=BiographyText("“"+subject.Question+"”","«"+subject.QuestionRu+"»");
        }
        OverviewLabel(voice,question,21,Ink);
        var terms = BiographyText($"Stay · {offer.Hours}h",$"Остаться · {offer.Hours} ч");
        if (offer.Cost > 0) terms += BiographyText(" · fee "," · оплата ") + Money(offer.Cost);
        if (offer.Fatigue > 0) terms += BiographyText(" · health −"," · здоровье −") + offer.Fatigue;
        void Reply(bool stay) => RunCareerAction(() => CityReplyText(visit,_simulator.AnswerCityInvitation(offer,stay)),"read-city-life");
        var choices = Columns(desk,8);
        if(interview!=null)
        {
            OverviewLabel(voice,terms,18,Burgundy);
            terms=BiographyText("Work without an interview","Смена без интервью");
        }
        var agree = AddButton(choices,terms,() => Reply(true));
        agree.Name = "city-stay";
        agree.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        agree.SizeFlagsStretchRatio = 2f;
        var blocked = CareerRestrictionText(offer.Blocked);
        SetAvailability(agree,blocked);
        SeasonLink(choices,BiographyText("Leave","Уйти"),"city-leave",() => Reply(false));
        if (blocked != null) OverviewLabel(desk,blocked,18,Burgundy);
        if (interview!=null) InterviewChoices(desk,interview,blocked);
    }

    private void ReadLocalMeeting(CityVisit visit)
    {
        _storyOwner = _world.Career!.CharacterId;
        _storyFilter = StoryKind.All;
        _storySelection = visit.Meeting;
        ReadPaper(_journalDesk,"career-path");
    }

    // Four fictional club prints. Match a registered ground, never the visitor's
    // citizenship or even the city name. Two different clubs use Porto Alegre.
    private sealed record LocalGround(Guid Venue, string Key, int Plate, string En, string Ru);
    private static readonly LocalGround[] VarzeaPrints =
    [
        new(new("73000000-0000-0008-000f-000000000001"),"letters",0,
            "The night shift hangs its ballot box under the sawtooth roof.",
            "Ночная смена вешает урну для голосования под зубчатой крышей."),
        new(new("73000000-0000-0008-000f-000000000002"),"bench",5,
            "The long bench has a seat for a guest from across the water.",
            "На длинной скамье оставляют место гостю с другого берега."),
        new(new("73000000-0000-0008-000f-000000000003"),"ferry",3,
            "At the ferry landing, two scarves stand in for the riders in the club photo.",
            "На пристани для клубного снимка вывешивают два шарфа вместо портретов."),
        new(new("73000000-0000-0008-000f-000000000004"),"ramp",4,
            "A second signal at the bend lets the back row see the start.",
            "За поворотом пандуса дублируют сигнал старта для задних рядов.")
    ];

    // A small screen print on the empty bank. Coordinates are in the printer's
    // 300 by 100 plate, with the caption and pointer targets outside the print.
    private static void MountLocalPrint(Control frame, LocalGround ground)
    {
        frame.SetMeta("local_print",ground.Key);
        frame.SetMeta("local_venue",ground.Venue.ToString("D"));
        // PrintPhoto already hooks resize on this exact frame.
        frame.Draw += () =>
        {
            var s = MathF.Min((frame.Size.X-24)*.46f/300f,(frame.Size.Y-16)*.5f/100f);
            if (s < .55f) return;
            Vector2 Point(float x,float y) => new(frame.Size.X-14+(x-300)*s,9+y*s);
            var paper = new Color("e9d8b8");
            var ink = new Color("202527");
            var red = new Color("9c282c");
            void Stroke(float x,float y,float end,float top,float weight=2) =>
                frame.DrawLine(Point(x,y),Point(end,top),ink,weight*s,true);
            void Tile(float x,float y,float w,float h,Color colour) =>
                frame.DrawRect(new Rect2(Point(x,y),new Vector2(w,h)*s),colour);
            Tile(2,5,297,94,new Color("11111188"));
            Tile(0,0,296,95,paper);
            Tile(7,7,5,81,red);
            for (int i=0;i<8;i++) Tile(282,9+i*10,6,6,ink);
            Stroke(21,83,275,83,3);
            // The common ink edge and ticket teeth surround a different elevation.
            switch (ground.Key)
            {
                case "letters":
                    for (int x=25;x<260;x+=61)
                    {
                        Stroke(x,45,x+55,15,4);
                        Stroke(x+55,15,x+55,43,4);
                        Tile(x,46,57,36,ink);
                        for (int i=0;i<4;i++) Tile(x+4+i*13,50,10,12,paper);
                        for (int i=0;i<4;i++) Stroke(x+32+i*5,39,x+32+i*5,34-i*3);
                    }
                    Tile(103,64,28,18,red);
                    Tile(109,68,16,2,paper);
                    break;
                case "bench":
                    Stroke(24,18,270,18,5);
                    for (int x=31;x<265;x+=46)
                    {
                        Stroke(x,21,x,72,3);
                        Stroke(x,22,x+22,37);
                        Stroke(x+22,37,x+44,22);
                        Stroke(x,37,x+44,37);
                    }
                    Tile(44,48,202,9,red);
                    Tile(40,61,210,6,ink);
                    for (int x=48;x<246;x+=47) Tile(x,67,6,15,ink);
                    for (int y=70;y<=78;y+=4) Stroke(22,y,270,y,1);
                    break;
                case "ferry":
                    Stroke(23,39,69,21,4);
                    Stroke(68,21,124,39,4);
                    Tile(30,40,87,27,ink);
                    for (int x=38;x<104;x+=18) Tile(x,44,12,10,paper);
                    for (int x=35;x<120;x+=25) Tile(x,66,5,15,ink);
                    Stroke(115,34,258,23);
                    for (int x=134;x<=155;x+=21)
                    {
                        Tile(x,32,14,34,x==134 ? ink : red);
                        Tile(x,57,14,3,paper);
                        for (int i=0;i<5;i++) Tile(x+i*3,66,1,4,ink);
                    }
                    Tile(194,47,51,13,ink);
                    Tile(208,39,9,9,ink);
                    Stroke(179,61,190,71,4);
                    Stroke(190,71,246,71,4);
                    Stroke(246,71,260,61,4);
                    for (int x=127;x<257;x+=32) Stroke(x,77,x+22,77);
                    break;
                case "ramp":
                    Tile(222,14,46,68,ink);
                    Tile(232,36,26,46,paper);
                    for (int i=0;i<=6;i++)
                    {
                        Stroke(33+i*31,35+i*4,33+i*31,47+i*4);
                        Stroke(33+i*31,34-i*3,33+i*31,46-i*3);
                    }
                    for (int i=0;i<2;i++)
                    {
                        Stroke(30,35+i*12,232,15+i*12,i==0?2:4);
                        Stroke(30,35+i*12,267,67+i*12,i==0?2:4);
                    }
                    for (int i=0;i<2;i++)
                    {
                        var x = 28+i*107;
                        var y = 16+i*21;
                        Tile(x,y,21,12,red);
                        Tile(x+3,y+5,14,2,paper);
                        Stroke(x,y+12,x,y+21);
                    }
                    break;
            }
        };
    }

    private void GroundNeighbourhood(VBoxContainer board, CitySession room)
    {
        if (room.Activity is not (CityActivity.PrintTable or CityActivity.Training)) return;
        var club = _world.Clubs[_world.Organizations[room.Group].ClubId];
        if (club.HomeVenueId is not { } home || !_world.Venues.TryGetValue(home,out var stadium)
            || !_world.Cities.TryGetValue(stadium.CityId,out var town) || town.Name != room.City
            || VarzeaPrints.FirstOrDefault(p => p.Venue == home.Value) is not { } print) return;
        var title = club.Name+"   /   "+stadium.Name;
        var story = OverviewLabel(board,title+"   ·   "+BiographyText(print.En,print.Ru),18,Ink);
        story.Name = "city-ground-note";
        story.SetMeta("venue",home.Value.ToString("D"));
        if (room.Activity == CityActivity.Training) return;
        var sessions = _simulator.CityCalendar(room.Group,14).Where(s => s.Activity==CityActivity.Training &&
            s.Venue==home.Value && s.City==room.City && s.Day>=room.Day).ToArray();
        if ((sessions.FirstOrDefault(s => s.Block==null) ?? sessions.FirstOrDefault()) is not { } next) return;
        var reason = next.Block is { } why ? CityReason(why) :
            BiographyText($"Free places {next.Capacity-next.Crew.Count}",$"Свободно {next.Capacity-next.Crew.Count}");
        var link = SeasonLink(board,ActivityTitle(next.Activity)+"   /   "+MatchDate(next.Day)+"   ·   "+reason,
            "city-ground-date",() =>
            {
                _cityHost = next.Group;
                _townFilter = next.Activity;
                _visitDate = next.Day;
                ReadPaper(_journalDesk,"city-life");
            });
        link.SetMeta("day",next.Day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
    }

    private void PlaceBoard(VBoxContainer desk,VBoxContainer photo,CitySession date,CityVisit recent)
    {
        if (date.Block is CityBlock.WrongCity or CityBlock.Closed or CityBlock.Dissolved or
            CityBlock.MembersOnly or CityBlock.NoExhibition) return;
        // An earlier same-day visit still refers to the place on the receipt.
        if (recent != null && (recent.Tenancy != date.Tenancy || recent.Venue != date.Venue ||
            recent.Place != date.Place || recent.City != date.City)) return;

        string T(string en,string ru) => BiographyText(en,ru);
        var board = new VBoxContainer { Name="city-place-page", Visible=false };
        desk.AddChild(board);
        var bar = new HBoxContainer { SizeFlagsHorizontal=SizeFlags.ShrinkBegin };
        photo.AddChild(bar);
        photo.MoveChild(bar,0);
        var tab = new Button { Name="city-place-open", ToggleMode=true, Text=T("Notice board","Доска объявлений"),
            CustomMinimumSize=new Vector2(0,44) };
        bar.AddChild(tab);
        if (recent != null)
        {
            var memory = AddButton(bar,T("Today's entry","Запись за сегодня"),()=>ReadLocalMeeting(recent));
            memory.Name = "city-place-today";
        }
        tab.Toggled += opened =>
        {
            board.Visible = opened;
            if (!opened || board.GetChildCount() != 0) return;
            var file = _simulator.CityPlace(date.Group,date.Activity,date.Day);
            var room = file.Session;
            string description = file.Kind switch
            {
                CityPlaceKind.SupportersPub => T("The Turnstile · Monday tea and quiz","«Турникет» · Чай и викторина по понедельникам"),
                CityPlaceKind.ClubShop => T("Club counter · Tuesday sewing circle","Прилавок клуба · По вторникам швейный кружок"),
                CityPlaceKind.Square => T("Station forecourt · Friday stalls","У вокзала · Обмен по пятницам"),
                CityPlaceKind.Court => T("Practice court · Open air","Тренировочная площадка · На открытом воздухе"),
                CityPlaceKind.Gallery => T("Collection · Members' tour","Коллекция · Экскурсия для участников"),
                CityPlaceKind.Workshop => T("Rented room · Shared tables","Арендованная комната · Общие столы"),
                CityPlaceKind.Renovating => T("Tables out of use · Work due ","Столы на ремонте · Окончание ")+MatchDate(file.ReadyOn.Value),
                CityPlaceKind.Fitted => T("Extra workstations since ","Новые рабочие места с ")+MatchDate(file.ReadyOn.Value),
                _ => T("Borrowed space · Small group","Временная площадка · Малый круг")
            };
            var identity = description + T($"   /   {room.Capacity} places",$"   /   Мест {room.Capacity}");
            if (file.Since is { } since) identity += T("   ·   Leased since ","   ·   В аренде с ")+MatchDate(since);
            var header = BoldLabel(board,identity,18,Burgundy);
            header.Name = "city-place-condition";
            header.SetMeta("kind",file.Kind.ToString());
            header.SetMeta("capacity",room.Capacity);
            header.SetMeta("visits",file.Visits.Count);
            GroundNeighbourhood(board,room);
            if (date.Activity == CityActivity.ClubShop)
            {
                var operatorLabel = OverviewLabel(board,T("Club members’ trust","Общество пайщиков клуба"),18,Ink);
                operatorLabel.Name = "city-place-operator";
                if (Terrace.Core.CivicPlace.Handover(_world,room.Day) is { TransferId: { } deed } change)
                {
                    operatorLabel.Text = change.IncomingOwner + T("   ·   Took over ","   ·   Смена владельца ")+
                        MatchDate(change.TransferOn);
                    operatorLabel.SetMeta("transfer",deed.Value.ToString("N"));
                    if (_world.Career?.CityVisits?.LastOrDefault(v => v.Activity==room.Activity &&
                        v.Group==room.Group && v.On < change.TransferOn && v.Place==Terrace.Core.CivicPlace.Shop) is { } earlier)
                    {
                        var old = SeasonLink(board,T("Before the takeover · ","До смены владельца · ")+MatchDate(earlier.On)+
                            "   /   "+FiledPlace(earlier.Place),"city-place-previous",()=>ReadLocalMeeting(earlier));
                        old.SetMeta("receipt",earlier.Receipt.Value.ToString("N"));
                    }
                }
            }
            foreach (var next in file.Dates)
            {
                if (next.Day == date.Day) continue;
                var state = next.Block is { } reason ? CityReason(reason)
                    : T($"{next.Capacity-next.Crew.Count} free",$"Свободно {next.Capacity-next.Crew.Count}")+
                        (next.Host is { } host ? "   ·   "+_world.Characters[host].Name : "")+
                        T("   ·   Fee ","   ·   Взнос ")+Money(next.Cost);
                var text = MatchDate(next.Day)+"   /   "+state;
                var route = SeasonLink(board,text,"city-place-date-"+next.Day.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture),() =>
                {
                    _visitDate = next.Day;
                    ReadPaper(_journalDesk,"city-life");
                });
                route.Alignment = HorizontalAlignment.Left;
                route.TooltipText = T("Review this date without booking","Посмотреть дату без записи");
            }
            if (file.Visits.FirstOrDefault(v => v.On < date.Day) is { } last)
            {
                var note = SeasonLink(board,T("Last time here · ","Прошлая встреча здесь · ")+MatchDate(last.On)+"   /   "+
                    _world.Characters[last.Host].Name,"city-place-memory",()=>ReadLocalMeeting(last));
                note.SetMeta("receipt",last.Receipt.Value.ToString("N"));
            }
            if (date.Activity == CityActivity.PrintTable && StandPrinter.Available(_world) &&
                date.City == _world.Clubs[DepotPlacement.Club].City && _world.Career is { } writer)
            {
                var shop = StandPrinter.Book(_world,writer,writer.Press?.Publication ?? [],_world.CurrentDate);
                Rule(board,RuleInk,1);
                var hours = PrinterName(PrintSupplier.StandPress)+"   /   "+MatchDate(_world.CurrentDate)+"   ·   "+PrintStandHours(shop);
                OverviewLabel(board,hours,18,Ink).Name="city-place-press";
                OverviewLabel(board,PrintStandAccounts(shop),17,MutedInk);
                if (writer.Press?.Reports.Any(r => r.Post != null && r.Circle == null) == true)
                    SeasonLink(board,T("Open my reports","Перейти к моим репортажам"),"city-place-reports",() =>
                        ReadPaper(_journalDesk,"reporting"));
            }
            Rule(board,RuleInk,1);
        };
    }

    private void CityOutingBoard(VBoxContainer calendar)
    {
        if(_simulator.NeighbourhoodBulletin() is not { } notice) return;
        var card=notice.Outing;
        var topic=card.Interest switch
        {
            CareerAim.Photography=>BiographyText("Photo walk","Фотопрогулка"),
            CareerAim.LocalSport=>BiographyText("Kickabout","Дворовый футбол"),
            CareerAim.Collecting=>BiographyText("Ticket swap","Обмен билетами"),
            _=>BiographyText("Fanzine circle","Редакция фанзина")
        };
        var status=notice.Present==null?BiographyText("Planned","В планах"):
            notice.Present.Length<2?BiographyText("Called off","Не собрались"):BiographyText("Met","Встретились");
        BoldLabel(calendar,topic+"   /   "+LongDate(card.Due),19,Burgundy).Name="outing-topic";
        var line=status;
        if(notice.Present is not {Length:<2})
            line+="   ·   "+string.Join(", ",(notice.Present??card.Crew).Select(p=>CharacterName(p)));
        OverviewLabel(calendar,line,17,Ink).Name="outing-roll";
        if(notice.Present!=null && _simulator.ShiftOnBulletin(card))
            OverviewLabel(calendar,BiographyText("A late shift changed the line-up.",
                "Из-за подработки состав изменился."),16,Ink).Name="outing-shift";
        IntroductionDesk(calendar,notice);
        if(notice.Contact is { } neighbour)
        {
            var name=CharacterName(neighbour);
            RoomLink(calendar,BiographyText("Meet a contributor · ","Поговорить с участником · ")+name+
                BiographyText(" · 2 h"," · 2 ч"),()=>RunCareerAction(()=>
                {
                    _simulator.MeetCityContributor(notice);
                    return topic+"   /   "+name;
                },"read-city-life")).Name="outing-follow";
        }
        Rule(calendar,Burgundy,1);
    }

    private void BuildCityLife(VBoxContainer page,PersonalCareer career,Character supporter)
    {
        if (_personalReport is { } number)
        {
            PersonalReportShelf(page,number);
            return;
        }
        var city = supporter.Locality ?? _world.Clubs[supporter.ClubAffinity].City;
        var hosts = _simulator.LocalHosts(city).ToList();
        var spread = Columns(page,9);
        var calendar = DocumentSurface(spread,"document",Sheet,1,16,14);
        var desk = DocumentSurface(spread,"fanzine",Newsprint,1.53f,17,14);
        var cash = _world.PersonalBalance(supporter.Id);
        var hours = _simulator.PersonalFreeHours(_world.CurrentDate);
        CareerKicker(calendar,BiographyText($"MY TOWN   /   {hours}h FREE   ·   {Money(cash)} IN HAND",
            $"МОЙ ГОРОД   /   СВОБОДНО {hours} Ч   ·   НА РУКАХ {Money(cash)}"),Burgundy);
        var cityHeader = Columns(calendar,8);
        EditorialLabel(cityHeader,AtlasCityLabel(city),34,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        RoomLink(cityHeader,BiographyText("Match reports","Протоколы"),
            ()=>OpenPersonalReport(Matchbook.First.Reports[0].Number)).Name="city-reports";
        Rule(calendar,Ink,2);
        CityOutingBoard(calendar);
        if (hosts.Count == 0)
        {
            MemberPrint(desk,"local-activity",TerraceKitArt.Photo("world_station_hall"),supporter.Name,
                BiographyText("Club calendar","Календарь клуба"),212,34);
            FixtureSlips(desk,_simulator.UpcomingPersonalFixtures().Take(3),"city-fixture-",id =>
            {
                _personalFixture = id;
                CloseReading();
                RefreshPersonalCareer();
                ReadPaper(_journalDesk,"day");
            });
            OverviewLabel(calendar,BiographyText("No local group for your club has posted dates here.",
                "В городе нет расписания групп вашего клуба."),20,Ink);
            if (career.IsPersonalMode && _simulator.PreviewHouseholdMove() is { } offer)
                RoomLink(calendar,MoveTitle(offer),()=>
                {
                    ReadPaper(_journalDesk,"day");
                    FocusCareer("move-terms");
                }).Name="city-move";
        }
        else
        {
            var choose = new OptionButton { Name = "city-group", FitToLongestItem = false };
            foreach (var group in hosts) choose.AddItem(group.Name);
            calendar.AddChild(choose);
            var today = career.CityVisits?.LastOrDefault(v => v.On == _world.CurrentDate);
            var position = Math.Max(0,hosts.FindIndex(g => g.Id == (_cityHost ?? today?.Group ?? _careerGroup)));
            choose.Select(position);
            choose.ItemSelected += index =>
            {
                _cityHost = hosts[(int)index].Id;
                _visitDate = null;
                ReadPaper(_journalDesk,"city-life");
            };
            var owner = hosts[position];
            var filter = new OptionButton { Name = "city-type", FitToLongestItem = false };
            bool listings = Terrace.Core.CivicPlace.Covers(_world,owner.Id,city);
            if (!listings && _townFilter is { } civic && Terrace.Core.CivicPlace.For(civic)!=null) _townFilter=null;
            filter.AddItem(listings ? BiographyText("Group dates · Choose a city activity","Встречи группы · Выбрать занятие в городе")
                : BiographyText("All activities","Все встречи"));
            foreach (var kind in Enum.GetValues<CityActivity>())
                if (listings || Terrace.Core.CivicPlace.For(kind)==null) filter.AddItem(ActivityTitle(kind));
            filter.Select(_townFilter is { } selectedKind ? (int)selectedKind + 1 : 0);
            calendar.AddChild(filter);
            filter.ItemSelected += index =>
            {
                _townFilter = index == 0 ? null : (CityActivity)(index - 1);
                _visitDate = null;
                ReadPaper(_journalDesk,"city-life");
            };
            bool publicOnly = _townFilter is { } selectedActivity && Terrace.Core.CivicPlace.For(selectedActivity) != null;
            var dates = _simulator.CityCalendar(owner.Id,14,publicOnly).Where(d => _townFilter == null || d.Activity == _townFilter).ToList();
            var allDates = dates.ToArray();
            var seek = Columns(calendar,8);
            var search = new LineEdit
            {
                Name = "city-search", ClearButtonEnabled = true, MaxLength = 90,
                PlaceholderText = BiographyText("Place, host, date or club","Место, ведущий, дата или клуб"),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            search.AccessibilityName = search.PlaceholderText;
            seek.AddChild(search);
            var available = new CheckButton { Name = "city-open-only",
                Text = BiographyText("Open dates","Есть места") };
            available.TooltipText = BiographyText("Hide unavailable meetings. Fixtures are listed separately.",
                "Скрыть недоступные встречи. Матчи показаны отдельно.");
            seek.AddChild(available);
            var list = NewList(Math.Max(92,dates.Count * 39 + 10));
            StyleRegisterIndex(list);
            list.Name = "city-calendar";
            calendar.AddChild(list);
            string SessionName(CitySession session) => OralLeaf.Thursday(session.Activity,session.Day)
                ? BiographyText("Two calls for a pass","Как попросить пас") : ActivityTitle(session.Activity);
            var matches = new VBoxContainer { Name = "city-fixtures" };
            calendar.AddChild(matches);
            OverviewLabel(calendar,BiographyText("Next two weeks. Seats and costs are checked again at the door.",
                "Ближайшие две недели. Места и стоимость проверяем в день встречи."),17,MutedInk);
            void Show(int index,CharacterId? preferred = null)
            {
                ClearChildren(desk);
                var slot = dates[index];
                var date = preferred == null ? slot :
                    _simulator.PreviewCitySession(owner.Id,slot.Activity,slot.Day,preferred);
                var lastEntry = career.CityVisits?.LastOrDefault();
                var recent = lastEntry != null && lastEntry.On == date.Day && lastEntry.Group == date.Group &&
                    lastEntry.Activity == date.Activity ? lastEntry : null;
                var tenancy = recent == null ? date.Tenancy : recent.Tenancy;
                var fit = tenancy is { } lease ? _world.HeadquartersImprovementOf(lease) : null;
                var ground = date.Activity == CityActivity.Training
                    ? VarzeaPrints.FirstOrDefault(p=>p.Venue == (recent?.Venue ?? date.Venue)) : null;
                var art = date.Activity switch
                {
                    CityActivity.SupportersPub => PhaseSixArt.Environment("meeting-room"),
                    CityActivity.ClubShop => PhaseSixArt.Environment("02-established"),
                    CityActivity.Square => TerraceKitArt.Photo("world_station_hall"),
                    CityActivity.Training when ground != null => StandSectionProof.GroundPhoto(StandSectionProof.Venues[ground.Plate]),
                    CityActivity.Training => StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(recent?.Venue ?? date.Venue)),
                    CityActivity.Exhibition => PhaseSixArt.Environment("gallery"),
                    _ when fit != null && fit.ReadyOn <= date.Day => PhaseSixArt.Environment("print-workshop"),
                    _ when fit != null && fit.StartedOn <= date.Day => PhaseSixArt.Environment("workshop-threshold"),
                    _ when tenancy != null => PhaseSixArt.Environment("02-established"),
                    _ when date.Place == "a back room of the station cafe" => TerraceKitArt.Photo("world_station_hall"),
                    _ => TerraceKitArt.Photo("hq_native")
                };
                var groundCaption = LongDate(date.Day) + "    /    " + owner.Name;
                if (ground != null && art != null) groundCaption += BiographyText("    /    Club print","    /    Клубная графика");
                var photo = MemberPrint(desk,"local-activity",art,groundCaption,SessionName(date),212,34);
                if (ground != null) MountLocalPrint(photo.GetParent<Control>(),ground);
                EditorialLabel(desk,FiledPlace(recent?.Place ?? date.Place),25,Ink).Name="city-visit-place";
                PlaceBoard(desk,photo,date,recent);
                if (date.Activity == CityActivity.ClubShop && TerraceKitArt.Active &&
                    TerraceKitArt.VerifiedPng("city/sample-scarf",System.IO.Path.Combine(TerraceKitArt.LibraryRoot,"1.0","scarf_01.png"),
                    "DEB5AC86F6E8F1C7B294BE6665B57220D83A022FADCB1A69A7463E7F6079DEAB") is { } textile)
                {
                    var example = new TextureRect { Name="city-sample-scarf", Texture=textile,
                        CustomMinimumSize=new Vector2(188,108), ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
                        MouseFilter=MouseFilterEnum.Ignore, SizeFlagsHorizontal=SizeFlags.ShrinkEnd };
                    photo.AddChild(example);
                    photo.MoveChild(example,0);
                }
                if (recent != null) ShowCityEncounter(desk,recent);
                else
                {
                    var terms = date.Activity switch
                    {
                        CityActivity.SupportersPub => BiographyText("Club-history quiz in the back room. Afternoon tea, no alcohol. Entry",
                            "За чаем обсуждают историю клуба. Дневная встреча без алкоголя. Вход"),
                        CityActivity.ClubShop => BiographyText("Learn to repair a loose fringe on a sample. Your own scarves stay untouched. Thread",
                            "Учимся восстанавливать бахрому на образце. Личные шарфы остаются без изменений. Нитки"),
                        CityActivity.Square => BiographyText("Bring an extra copy or browse the poster tables by the station. Table share",
                            "Загляните к столам с афишами у вокзала. Можно прийти без своей афиши. Взнос за стол"),
                        CityActivity.PrintTable => BiographyText("Fold and stitch a sample issue. Practice counts once a week. Supplies",
                            "Сложите и сшейте пробный выпуск. Практика засчитывается раз в неделю. Материалы"),
                        CityActivity.Training when OralLeaf.Thursday(date.Activity,date.Day) =>
                            BiographyText("Use the handout here instead of the reading. Play the cup with both speakers for +2. Court hire",
                                "Отдайте листки на тренировку вместо чтения. Сыграйте на турнире с обоими авторами, чтобы получить +2. Аренда"),
                        CityActivity.Training => BiographyText("Meet a supporter at the training court beside the ground. Court hire",
                            "Познакомьтесь с болельщиком на площадке у стадиона. Доля аренды"),
                        _ => BiographyText("Meet the host of the group's current exhibition. Programme",
                            "Встретьтесь с ведущим действующей выставки группы. Программка")
                    };
                    var statement=OverviewLabel(desk,terms + " · " + Money(date.Cost),19,Ink);
                    if(OralLeaf.Thursday(date.Activity,date.Day))
                    {
                        statement.Name="city-drill-terms";
                        if(date.Crew.Count==2)
                            OverviewLabel(desk,string.Join("  /  ",date.Crew.Select(id=>_world.Characters[id].Name)),19,Burgundy);
                    }
                    Rule(desk,RuleInk,1);
                    if (date.Activity == CityActivity.PrintTable)
                    {
                        var practice = _simulator.CareerPractice();
                        PrintLine(desk,BiographyText("Workshop weeks","Недель практики"),practice.HasWorkshopRoutine
                            ? BiographyText("Experienced","Есть опыт")
                            : $"{practice.WorkshopWeeks} / {PersonalPractice.WorkshopWeekTarget}");
                    }
                    if (date.Activity == CityActivity.Exhibition && date.Venue is { } show &&
                        _simulator.MuseumExhibitionsOf(owner.Id).FirstOrDefault(e => e.Id.Value == show) is { } current)
                    {
                        var first = current.ArtifactIds.First();
                        var artifactName = _world.Banners.FirstOrDefault(b => b.Id.Value == first)?.Name ??
                            _world.Collectibles.FirstOrDefault(c => c.Id.Value == first)?.Name;
                        if (artifactName == null && _simulator.MuseumTicketsOf(owner.Id).FirstOrDefault(t => t.Id == first) is { } ticket)
                            artifactName = MuseumStubLabel(ticket);
                        if (artifactName != null) PrintLine(desk,BiographyText("On display","На выставке"),artifactName);
                    }
                    if (date.Host is { } person)
                    {
                        var regulars = date.Block == null && career.CityVisits is { Count: >= 2 }
                            ? _simulator.CityCircle(owner.Id,date.Activity,date.Day) : [];
                        var choices = regulars.Where(r => r.Person != slot.Host).Select(r => r.Person).ToList();
                        if (choices.Count > 0 && date.Day == _world.CurrentDate && slot.Host is { } firstHost)
                        {
                            choices.Insert(0,firstHost);
                            var hostsRow = Columns(desk,10);
                            var caption = BoldLabel(hostsRow,BiographyText("Whom to join","С кем заниматься"),18,Burgundy);
                            caption.AutowrapMode = TextServer.AutowrapMode.Off;
                            caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                            var pick = new OptionButton { Name = "city-regular", FitToLongestItem = false,
                                SizeFlagsHorizontal = SizeFlags.ExpandFill };
                            foreach (var candidate in choices)
                                pick.AddItem(_world.Characters[candidate].Name + (candidate == firstHost
                                    ? BiographyText("   ·   on duty","   ·   дежурит") : ""));
                            pick.Select(choices.IndexOf(person));
                            pick.ItemSelected += n => Show(index,n == 0 ? null : choices[(int)n]);
                            hostsRow.AddChild(pick);
                        }
                        else PrintLine(desk,BiographyText("Host","Ведущий"),_world.Characters[person].Name);
                        if (regulars.FirstOrDefault(r => r.Person == person) is { } regular)
                        {
                            var text = BiographyText($"Together {regular.Visits} times · Hosted {regular.Hosted} · Last on ",
                                $"Общих встреч {regular.Visits} · В роли ведущего {regular.Hosted} · Последняя ") +
                                MatchDate(regular.LastTogether.On);
                            SeasonLink(desk,text,"city-last-together",() => ReadLocalMeeting(regular.LastTogether));
                        }
                        PrintLine(desk,BiographyText("Places remaining","Свободно мест"),
                            $"{date.Capacity - date.Crew.Count} / {date.Capacity}");
                    }
                    var reason = date.Block is { } blocked ? CityReason(blocked) :
                        date.Day > _world.CurrentDate ? BiographyText("Come back on the day.","Приходите в день встречи.") : null;
                    if (reason != null) OverviewLabel(desk,reason,18,Burgundy).Name = "city-reason";
                    var label = OralLeaf.Thursday(date.Activity,date.Day)
                        ? BiographyText("Use handout · 2h · personal expense ","Отдать листки · 2 ч · из личных средств ")+Money(date.Cost)
                        : BiographyText("Attend · 2h · personal expense ","Прийти · 2 ч · из личных средств ") + Money(date.Cost);
                    var visit = AddButton(desk,label,() => RunCareerAction(() =>
                    {
                        var recorded = _simulator.AttendCitySession(date);
                        _cityHost = owner.Id;
                        _visitDate = null;
                        return VisitTitle(recorded);
                    },"read-city-life"));
                    visit.Name = "city-attend";
                    SetAvailability(visit,reason);
                    if (date.Block != null && career.IsPersonalMode && preferred == null)
                    {
                        var options = _simulator.CityAlternatives(date);
                        if (options.Count > 0)
                        {
                            var first = options[0];
                            Rule(desk,RuleInk,1);
                            var when = first.Day == date.Day
                                ? BiographyText("Another place","Другое место")
                                : BiographyText("Next opening","Ближайшая встреча");
                            CareerKicker(desk,when+"   /   "+LongDate(first.Day),Burgundy);
                            int ordinal = 0;
                            foreach (var other in options.Take(3))
                            {
                                var mentor = _world.Characters[other.Host!.Value].Name;
                                var seats = other.Capacity-other.Crew.Count;
                                var location = FiledPlace(other.Place);
                                var hostGroup = _world.Organizations[other.Group].Name;
                                var open = RoomLink(desk,hostGroup+"   /   "+location+"   ·   "+mentor,() =>
                                {
                                    _cityHost = other.Group;
                                    _visitDate = other.Day;
                                    ReadPaper(_journalDesk,"city-life");
                                });
                                open.Name = "city-alternative-" + ordinal++;
                                open.SetMeta("day",other.Day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
                                open.SetMeta("place",location);
                                open.SetMeta("seats",seats);
                                open.SetMeta("host",mentor);
                                open.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                                open.Alignment = HorizontalAlignment.Left;
                                open.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                                var quote = BiographyText($"Free places {seats} of {other.Capacity}   ·   2h   ·   Your share ",
                                    $"Свободно {seats} из {other.Capacity}   ·   2 ч   ·   С вас ");
                                OverviewLabel(desk,quote+Money(other.Cost),18,Ink);
                            }
                        }
                    }
                }
            }

            // Search the current fortnight in memory. Selecting an alternative or
            // opening a fixture always leads to a fresh quote on the destination.
            var fixtures = _simulator.UpcomingPersonalFixtures()
                .Where(game => game.Date.DayNumber - _world.CurrentDate.DayNumber is >= 0 and < 14).ToList();
            var linksByDate = fixtures.Select((game,index) =>
            {
                var caption = game.Date.ToString("dd.MM",UiCulture) + "   /   " + FixtureLabel(game);
                var key = index == 0 ? "city-next-match" : "city-match-" + index;
                var link = SeasonLink(matches,caption,key,() =>
                {
                    _personalFixture = game.Id;
                    CloseReading();
                    RefreshPersonalCareer();
                    ReadPaper(_journalDesk,"day");
                });
                link.Alignment = HorizontalAlignment.Left;
                link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                return (link, words:caption+" "+MatchDate(game.Date));
            }).ToArray();
            CitySession shown = null;
            list.ItemSelected += n =>
            {
                shown = dates[(int)n];
                _visitDate = shown.Day;
                Show((int)n);
            };
            void Narrow()
            {
                string query = search.Text.Trim();
                bool Match(string value) => value.Contains(query,StringComparison.OrdinalIgnoreCase);
                foreach (var (link,words) in linksByDate) link.Visible = Match(words);
                matches.Visible = linksByDate.Any(pair => pair.link.Visible);
                list.Clear();
                dates.Clear();
                foreach (var row in allDates)
                {
                    if (available.ButtonPressed && row.Block != null) continue;
                    string digits = row.Day.ToString("dd.MM",UiCulture);
                    string status = row.Day == _world.CurrentDate ? BiographyText("TODAY","СЕГОДНЯ") : digits;
                    var line = status + "    /    " + SessionName(row);
                    string place = FiledPlace(row.Place);
                    string host = row.Host is { } id ? _world.Characters[id].Name : "";
                    var notes = row.Block is { } why ? CityReason(why) : place+"   /   "+host;
                    if (!Match($"{line} {digits} {LongDate(row.Day)} {place} {host} {notes}")) continue;
                    dates.Add(row);
                    var item = list.AddItem(line);
                    list.SetItemTooltip(item,line + "  ·  " + notes);
                }
                list.Visible = dates.Count > 0;
                if (dates.Count == 0)
                {
                    shown = null;
                    ClearChildren(desk);
                    var hint = matches.Visible
                        ? BiographyText("A club fixture matches. Open its date to plan attendance.",
                            "Найден матч клуба. Откройте дату, чтобы спланировать посещение.")
                        : BiographyText("No meetings match these filters in the next two weeks. Try another date or group.",
                            "За ближайшие две недели подходящих встреч нет. Попробуйте другую дату или группу.");
                    EditorialLabel(desk,hint,24,Ink).Name = "city-no-results";
                    return;
                }
                list.CustomMinimumSize = new Vector2(list.CustomMinimumSize.X, Math.Max(58,dates.Count * 39 + 10));
                int selected = Math.Max(0,dates.FindIndex(d => d.Day == _visitDate));
                list.Select(selected);
                if (shown != dates[selected])
                {
                    shown = dates[selected];
                    Show(selected);
                }
            }
            search.TextChanged += _ => Narrow();
            available.Toggled += _ => Narrow();
            Narrow();
        }
        if (career.CityVisits is not { Count: > 0 } visits) return;
        Rule(calendar,Ink,2);
        var last = visits[^1];
        BoldLabel(calendar,LongDate(last.On) + "   /   " + ActivityTitle(last.Activity),18,Burgundy).Name = "city-recent";
        OverviewLabel(calendar,FiledPlace(last.Place) + "  ·  " + _world.Characters[last.Host].Name,18,Ink);
        var links = Columns(calendar,8);
        SeasonLink(links,BiographyText("Meeting","Встреча"),"city-meeting",() => ReadLocalMeeting(last));
        SeasonLink(links,BiographyText("Receipt","Оплата") + "   −" + Money(CityVisit.Quote(last.Activity,last.Rate)),"city-payment",() =>
        {
            ReadPaper(_journalDesk,"personal-money");
            _showStoryPayment?.Invoke(last.Payment);
        });
        if(career.OralHistory?.LastOrDefault() is { } pageProof)
        {
            Rule(calendar,Burgundy,1);
            OverviewLabel(calendar,LongDate(pageProof.Day)+"   /   "+InterviewCaption(pageProof),18,Ink).Name="oral-latest";
            if(pageProof.Derby is { } derby && GetSelectedOrganization().Id==pageProof.Group)
            {
                var open=SeasonLink(calendar,_world.Fixtures.Single(f=>f.Id==derby).Result==null
                    ? BiographyText("Group · plan the derby","Группа · подготовка к дерби")
                    : BiographyText("Group · read the programme","Группа · читать программку"),"oral-derby",()=>
                {
                    if(_world.Career?.IsPersonalMode==true) ToggleCareerMode();
                    OpenMatchday(derby);
                });
                open.SetMeta("fixture_id",derby.Value.ToString());
            }
            if(pageProof.Payment is { } payment)
                SeasonLink(calendar,(pageProof.Edition switch
                {
                    OralEdition.CoEdited=>BiographyText("Two-language proof","Вычитка двух текстов"),
                    OralEdition.BenchInvitation=>BiographyText("Derby invitation","Приглашение на дерби"),
                    OralEdition.DerbyCaptions=>BiographyText("Derby captions","Подписи к дерби"),
                    OralEdition.BootSizes=>BiographyText("Anonymous sizes","Размеры без имён"),
                    OralEdition.RotationCard=>BiographyText("Team rotation","План замен"),
                    OralEdition.ParcelList=>BiographyText("Shopping list","Список покупок"),
                    OralEdition.SeparateSlips=>BiographyText("Separate slips","Два листка"),
                    _=>BiographyText("Second copy","Второй экземпляр")
                })+"   −"+Money(OralLeaf.Charge(pageProof.Edition)),"oral-payment",()=>
                {
                    ReadPaper(_journalDesk,"personal-money");
                    _showStoryPayment?.Invoke(payment);
                });
        }
    }
}
