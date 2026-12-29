using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;
using IO = System.IO;

public partial class StartScene
{
    private Button _sandboxOpen;
    // Returning to change the slot or seed must also preserve unfinished and invalid fields.
    private SupporterSandbox _draft;
    private int _countryRow, _homeRow;
    private string[] _pendingText;
    private int _pendingRule;
    private int[] _pendingPlay;
    private bool _draftChanged;
    private Control _editor;

    private void SandboxEntrance(Container top)
    {
        _sandboxOpen = new Button {Name="sandbox-open"};
        TerraceDesign.Command(_sandboxOpen,"secondary",16,7);
        top.AddChild(_sandboxOpen);
        _sandboxOpen.Pressed += OpenLocalWorld;
    }

    private void OpenLocalWorld()
    {
        if (_launching || IsInstanceValid(_editor)) return;
        string L(string en,string ru)=>_russian ? ru : en;
        var shade = new ColorRect {Name="sandbox",Color=new Color("080b0ef5"),MouseFilter=MouseFilterEnum.Stop};
        _editor=shade;
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var centre=new CenterContainer();
        shade.AddChild(centre);
        centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var sheet=new PanelContainer {CustomMinimumSize=new Vector2(1020,0)};
        TerracePresentation.UseStyle(sheet,"panel",TerraceDesign.FlatStyle(Asphalt,GroundRule,24,18));
        centre.AddChild(sheet);
        var body=new VBoxContainer();
        body.AddThemeConstantOverride("separation",10);
        sheet.AddChild(body);
        var focus=new List<Control>();
        HBoxContainer Row()
        {
            var row=new HBoxContainer();
            row.AddThemeConstantOverride("separation",10);
            body.AddChild(row);
            return row;
        }
        Label Line(Container host,string text,int size=16,bool heading=false)
        {
            var l=new Label {Text=text,SizeFlagsHorizontal=SizeFlags.ExpandFill};
            l.AddThemeFontOverride("font",heading ? TerraceKitArt.Typeface("oswald",_sans) : _sans);
            l.AddThemeFontSizeOverride("font_size",size);
            l.AddThemeColorOverride("font_color",heading ? new Color("f1cf98") : TerracePresentation.Text);
            host.AddChild(l);
            return l;
        }
        Button Command(Container host,string key,string text,Action action)
        {
            var b=new Button {Name="sandbox-"+key,Text=text,CustomMinimumSize=new Vector2(132,38)};
            TerraceDesign.Command(b,"secondary",16,7);
            host.AddChild(b);
            b.Pressed+=action;
            focus.Add(b);
            return b;
        }
        VBoxContainer Column(Container host,string label)
        {
            var box=new VBoxContainer{SizeFlagsHorizontal=SizeFlags.ExpandFill};
            host.AddChild(box);
            Line(box,label);
            return box;
        }
        LineEdit Entry(Container host,string key,string caption,int length=36)
        {
            var edit=new LineEdit {Name="sandbox-"+key,MaxLength=length, AccessibilityName=caption,
                CustomMinimumSize=new Vector2(155,35)};
            edit.AddThemeFontOverride("font",_sans);
            edit.AddThemeFontSizeOverride("font_size",17);
            Column(host,caption).AddChild(edit);
            focus.Add(edit);
            return edit;
        }
        OptionButton Picker(Container host,string key,string caption)
        {
            var picker=new OptionButton{Name="sandbox-"+key,FitToLongestItem=false,AccessibilityName=caption,
                CustomMinimumSize=new Vector2(185,35)};
            StyleField(picker);
            Column(host,caption).AddChild(picker);
            focus.Add(picker);
            return picker;
        }

        var project=_draft??SandboxFactory.Example();
        var index=_countryRow;
        var rowIndex=_homeRow;
        LocalWorldFile pendingImport=null;
        var head=Row();
        Line(head,L("WORLD EDITOR   /   LOCAL LEAGUES","РЕДАКТОР МИРА   /   МЕСТНЫЕ ЛИГИ"),29,true);
        void Close()
        {
            _draft=project;
            _countryRow=index;
            _homeRow=rowIndex;
            _pendingText=focus.OfType<LineEdit>().Select(field=>field.Text).ToArray();
            _pendingRule=focus.OfType<OptionButton>().Single(field=>field.Name=="sandbox-rule").Selected;
            _pendingPlay=focus.OfType<OptionButton>().Where(field=>field.Name.ToString() is
                "sandbox-interval" or "sandbox-intake" or "sandbox-automatic" or "sandbox-allocation").Select(field=>field.Selected).ToArray();
            _editor=null;
            shade.QueueFree();
            _sandboxOpen.GrabFocus();
        }
        Command(head,"back",L("Back","Назад"),Close);
        Line(body,L("Local fiction only. Choose a starting group. The pilot plays alongside your leagues.",
            "Вымышленный мир для личной игры. Выберите группу для старта. Пилотная лига продолжит играть."));
        var settings=Row();
        var gatherings=Picker(settings,"interval",L("NPC season gatherings","Встречи других групп"));
        gatherings.AddItem(L("Every season","Каждый сезон"));
        gatherings.AddItem(L("Every other year","Раз в два года"));
        gatherings.AddItem(L("Every third year","Раз в три года"));
        var intake=Picker(settings,"intake",L("Supporter generations","Поколения болельщиков"));
        intake.AddItem(L("New supporters each year","Новички каждый год"));
        intake.AddItem(L("Existing population","Текущий состав мира"));
        var planning=Picker(settings,"automatic",L("NPC matchday bookings","Бронь других групп"));
        planning.AddItem(L("Automatic","Автоматически"));
        planning.AddItem(L("No new bookings","Без новых броней"));
        var level=Picker(settings,"difficulty",L("Country costs","Сложность по ценам"));
        int[] levels=[75,100,125,150];
        level.AddItem(L("Custom","Свои цены"));
        level.AddItem(L("Low · 75%","Низкие · 75%"));
        level.AddItem(L("Standard · 100%","Обычные · 100%"));
        level.AddItem(L("High · 125%","Высокие · 125%"));
        level.AddItem(L("Severe · 150%","Предельные · 150%"));
        level.AccessibilityDescription=level.TooltipText=L(
            "Sets travel and material costs for every club in this country. Starting funds are unchanged. Preview before playing.",
            "Задаёт цены на поездки и материалы для всех клубов этой страны. Касса не меняется. Проверьте расходы перед стартом.");
        var section=Row();
        var region=Picker(section,"country",L("Country","Страна"));
        var countryName=Entry(section,"name",L("Country name","Название страны"));
        var league=Entry(section,"league",L("League  /  6 rounds","Лига  /  6 туров"));
        var costs=Entry(section,"rates",L("Travel & materials %","Дорога и материалы, %"),3);
        void SyncLevel()
        {
            level.Select(int.TryParse(costs.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var value)
                ? Array.IndexOf(levels,value)+1 : 0);
        }
        var town=Row();
        var end=Picker(town,"end",L("Club  /  start","Клуб  /  старт"));
        var city=Entry(town,"city",L("City","Город"));
        var venue=Entry(town,"ground",L("Home ground","Стадион"));
        var club=Entry(town,"club",L("Club name","Название клуба"));
        var bench=Row();
        var group=Entry(bench,"group",L("Supporter group","Группа"));
        var founder=Entry(bench,"founder",L("Organizer","Организатор"));
        var partner=Entry(bench,"partner",L("Artist","Художник"));
        var origin = Row();
        var birth = Entry(origin, "origin", L("Founded · YYYY-MM-DD (optional)", "Основана · ГГГГ-ММ-ДД (необязательно)"), 10);
        var aimEn = Entry(origin, "aim-en", L("Founding purpose · EN", "Цель при основании · EN"));
        var aimRu = Entry(origin, "aim-ru", L("Founding purpose · RU", "Цель при основании · RU"));
        var press=Row();
        var english=Entry(press,"paper-en",L("Local paper · EN","Газета лиги · EN"));
        var russian=Entry(press,"paper-ru",L("Local paper · RU","Газета лиги · RU"));
        var author=Entry(press,"editor",L("Editor · artist of club 1–4","Редактор · художник клуба 1–4"),1);
        var rules=Row();
        var governance=Picker(rules,"rule",L("Decision making","Управление"));
        governance.AddItem(L("One leader","Один лидер"));
        governance.AddItem(L("Council","Совет"));
        governance.AddItem(L("Member vote","Голосование"));
        var cash=Entry(rules,"cash",L("Group funds  /  0–5000","Касса группы  /  0–5000"),4);
        var seats=Picker(rules,"allocation",L("League tickets","Билеты лиги"));
        seats.AddItem(L("Standard terms","Обычные правила"));
        seats.AddItem(L("Small end · 2 away","Малая · гостей 2"));
        seats.AddItem(L("Large end · 8 away","Большая · гостей 8"));
        LocalAllocation ChosenSeats()=>seats.Selected switch
        {
            1=>LocalAllocation.Small,2=>LocalAllocation.Expanded,
            3=>project.Countries[index].Ends[rowIndex].Allocation,_=>null
        };
        void SeatHint()
        {
            var a=ChosenSeats();
            seats.TooltipText=seats.AccessibilityDescription=a==null
                ? L("No special exchanges or visitors’ queue at this ground.",
                    "На этом стадионе нет особого обмена и гостевой очереди.")
                : L($"Home swaps · public {a.Public}, gallery {a.Gallery}, step-free {a.Level}. Visitors {a.Visitors}. One individual place held until {a.ReleaseDays} days before the game.",
                    $"Обмен дома · обычные {a.Public}, галерея {a.Gallery}, без ступеней {a.Level}. Гостям {a.Visitors}. Личная бронь на одно место снимается за {a.ReleaseDays} дн. до игры.");
        }
        var files=Picker(rules,"file",L("Local files  /  user://worlds","Пакеты  /  user://worlds"));
        files.ItemSelected+=_=>pendingImport=null;
        var note=Line(body,"",17,true);
        note.Name="sandbox-note";
        note.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize=new Vector2(0,54);
        var commands=Row();
        var dir=ProjectSettings.GlobalizePath("user://worlds");
        bool busy=false;
        void ListFiles(string select=null)
        {
            files.Clear();
            foreach (var name in SandboxFiles.Names(dir))
            {
                files.AddItem(name);
                if (name==select) files.Select(files.ItemCount-1);
            }
        }
        void ShowRow()
        {
            busy=true;
            region.Clear();
            foreach (var item in project.Countries) region.AddItem($"{item.Number}   {item.Name}");
            region.Select(index);
            var c=project.Countries[index];
            var policy=project.Rules??SandboxRules.Standard;
            gatherings.Select(policy.GatheringInterval-1);
            intake.Select(policy.AnnualIntake ? 0 : 1);
            planning.Select(policy.AutomaticMatchdays ? 0 : 1);
            end.Clear();
            foreach (var side in c.Ends) end.AddItem($"{side.Number}   {side.Club}");
            end.Select(rowIndex);
            var t=c.Ends[rowIndex];
            if (seats.ItemCount>3) seats.RemoveItem(3);
            if(t.Allocation is {} a && a!=LocalAllocation.Small && a!=LocalAllocation.Expanded)
                seats.AddItem(L($"Custom · {a.Visitors} away",$"Из пакета · гостей {a.Visitors}"));
            seats.Select(t.Allocation==null ? 0 : t.Allocation==LocalAllocation.Small ? 1 :
                t.Allocation==LocalAllocation.Expanded ? 2 : 3);
            SeatHint();
            countryName.Text=c.Name;league.Text=c.League;costs.Text=c.CostPercent.ToString(CultureInfo.InvariantCulture);
            city.Text=t.City;venue.Text=t.Ground;club.Text=t.Club;group.Text=t.Group;
            founder.Text=t.Founder;partner.Text=t.Partner;cash.Text=t.Treasury.ToString("0",CultureInfo.InvariantCulture);
            birth.Text = t.Charter?.Founded.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            aimEn.Text = t.Charter?.English ?? "";
            aimRu.Text = t.Charter?.Russian ?? "";
            governance.Select((int)t.Governance);
            english.Text=c.Publication?.English??"";
            russian.Text=c.Publication?.Russian??"";
            author.Text=c.Publication?.EditorEnd.ToString(CultureInfo.InvariantCulture)??"";
            SyncLevel();
            busy=false;
        }
        void Changed()
        {
            if (busy) return;
            pendingImport=null;
            _draftChanged=true;
            note.Text=L("Preview to check the latest changes. Save a copy before opening another file.",
                "Проверьте изменения. Перед открытием другого пакета сохраните копию.");
        }
        foreach (var field in focus.OfType<LineEdit>()) field.TextChanged+=_=>Changed();
        costs.TextChanged+=_=>SyncLevel();
        level.ItemSelected+=i=>
        {
            if (busy) return;
            if (i==0)
            {
                costs.GrabFocus();
                costs.SelectAll();
                return;
            }
            costs.Text=levels[(int)i-1].ToString(CultureInfo.InvariantCulture);
            Changed();
        };
        seats.ItemSelected+=_=>{ SeatHint();Changed(); };
        governance.ItemSelected+=_=>Changed();
        gatherings.ItemSelected+=_=>Changed();
        intake.ItemSelected+=_=>Changed();
        planning.ItemSelected+=_=>Changed();
        void Capture()
        {
            int Number(LineEdit line,string field)
            {
                if (!int.TryParse(line.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var number))
                    throw new IO.InvalidDataException(field);
                return number;
            }
            var policy = new SandboxRules(1,gatherings.Selected+1,intake.Selected==0,planning.Selected==0);
            var active = project.Upgrade();
            var countries=active.Countries.ToArray();
            var c=countries[index];
            var teams=c.Ends.ToArray();
            LocalCharter charter = null;
            if (birth.Text.Trim().Length + aimEn.Text.Trim().Length + aimRu.Text.Trim().Length > 0)
            {
                if (!DateOnly.TryParseExact(birth.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var founded))
                    throw new IO.InvalidDataException("Charter");
                charter = new(founded, aimEn.Text.Trim(), aimRu.Text.Trim());
            }
            teams[rowIndex]=new SandboxEnd(teams[rowIndex].Number,city.Text.Trim(),venue.Text.Trim(),club.Text.Trim(),
                group.Text.Trim(),founder.Text.Trim(),partner.Text.Trim(),Number(cash,"Treasury"),(GovernanceKind)governance.Selected) { Charter = charter, Allocation=ChosenSeats() };
            LocalPublication paper=null;
            if (english.Text.Trim().Length+russian.Text.Trim().Length+author.Text.Trim().Length>0)
            {
                paper=new LocalPublication(english.Text.Trim(),russian.Text.Trim(),Number(author,"Editor"));
            }
            countries[index]=c with { Name=countryName.Text.Trim(),League=league.Text.Trim(),
                CostPercent=Number(costs,"Cost"),Ends=teams,Publication=paper };
            var draft=active with {Countries=countries,StartCountry=c.Number,StartEnd=teams[rowIndex].Number,Rules=policy};
            draft.Validate();
            project=draft;
        }
        void Attempt(Action work)
        {
            try {work();}
            catch (Exception ex) when (ex is IO.IOException or IO.InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
            {
                pendingImport=null;
                region.Select(index); end.Select(rowIndex);
                note.Text=ex.Message switch {
                    "Checksum"=>L("Missing or different SHA-256. Restore both files from one export. The draft is unchanged.",
                        "Нет суммы SHA-256 или она не совпала. Возьмите оба файла из одной копии. Черновик сохранён в редакторе."),
                    "Local path"=>L("Choose a regular JSON file directly in the worlds folder. Links cannot be opened.",
                        "Выберите обычный файл JSON в папке worlds. Ссылки не открываются."),
                    "Local change"=>L("The file changed while being read. Check the copy before opening it again.",
                        "Файл изменился при чтении. Проверьте копию перед повторным открытием."),
                    "Allocation"=>L("Check the league ticket allocation in this pack.",
                        "Проверьте квоты лиги в пакете."),
                    "Charter" => L("Enter a founding date through 2026-07-01 and both purposes, or leave all three fields blank.",
                        "Укажите дату не позднее 2026-07-01 и цель на двух языках или оставьте все три поля пустыми."),
                    "Seed"=>L("Back out and enter a valid campaign seed.","Вернитесь в меню и проверьте сид кампании."),
                    "Cost"=>L("Travel and materials must be 75–150%.","Дорога и материалы должны быть в пределах 75–150%."),
                    "Treasury"=>L("Choose a whole number from 0 to 5000.","Укажите целую сумму от 0 до 5000."),
                    "Schedule"=>L("Each league needs four clubs and six rounds.","В каждой лиге нужны четыре клуба и шесть туров."),
                    "Country ID" or "Team ID" or "Start"=>L("Check the unique country and team numbers and starting group.","Проверьте номера стран, клубов и стартовой группы."),
                    "Schema" or "Duplicate field" or "Size"=>L("Expected a local world v1 or v2, no repeated fields, up to 64 KiB.","Нужен пакет мира v1 или v2 без повторения полей, до 64 КиБ."),
                    "Paper" or "Paper RU"=>L("Enter both unique newspaper titles or clear all three publication fields.",
                        "Укажите оба уникальных названия газеты или очистите все три поля издания."),
                    "Editor"=>L("Use the number of the founding editor’s club, from 1 to 4.",
                        "Укажите номер клуба редактора от 1 до 4."),
                    "Play rules"=>L("Unsupported simulation rules or gathering interval.",
                        "Неизвестная версия правил или неверный интервал встреч."),
                    "League register"=>L("Check the league namespace, version, pilot dependency and competition ID.",
                        "Проверьте код лиги, версию, зависимость от пилотного мира и номер турнира."),
                    "League collision"=>L("This country number is already in use. The original league is unchanged.",
                        "Номер страны уже занят. Исходная лига сохранена."),
                    "One league"=>L("Select a single league copy to add.","Выберите отдельный пакет лиги."),
                    "Full world"=>L("Both league slots are occupied.","Обе лиги уже заняты."),
                    "Person" or "City" or "Country" or "League" or "Ground" or "Club" or "Group" =>
                        L("Enter unique names for each field. Check the other clubs too.","Заполните поля уникальными названиями и именами. Проверьте и другие клубы."),
                    _=>L("Check the file, permissions and reserved place or club names.","Проверьте пакет, доступ к файлу и совпадения с названиями пилотной лиги.")
                };
            }
        }
        region.ItemSelected+=i=>{if(!busy) Attempt(()=>{Capture();index=(int)i;rowIndex=0;ShowRow();Changed();});};
        end.ItemSelected+=i=>{if(!busy) Attempt(()=>{Capture();rowIndex=(int)i;ShowRow();Changed();});};
        int Seed()=>TryParseSeed(_seed.Text,out var seed) ? seed??CampaignFactory.PilotRandomSeed : throw new IO.InvalidDataException("Seed");
        void Preview(bool play)
        {
            Capture();
            var seed=Seed();
            var world=SandboxFactory.Create(project,seed);
            ShowRow();
            var g=world.Organizations[world.SelectedOrganizationId.Value];
            var start=world.Fixtures.Where(f=>f.HomeClubId==g.ClubId || f.AwayClubId==g.ClubId).MinBy(f=>f.Date);
            var rival=world.Clubs[start.HomeClubId==g.ClubId ? start.AwayClubId : start.HomeClubId];
            note.Text=$"{g.Name}   /   {start.Date:dd.MM.yyyy}   /   {rival.Name}   /   {g.Cash:0}   ·   "+L("sandbox","песочница");
            if (!play)
            {
                var sim=CampaignSimulator.ForLivePilot(world);
                var home=world.Fixtures.Where(f=>f.HomeClubId==g.ClubId).MinBy(f=>f.Date);
                var away=world.Fixtures.Where(f=>f.AwayClubId==g.ClubId).MinBy(f=>f.Date);
                if (world.LocalGate(home) is {} terms)
                    note.Text+=L($"   ·   Home swaps {terms.Public}/{terms.Gallery}/{terms.Level}   ·   Visitors {terms.Visitors}",
                        $"   ·   Обмен дома {terms.Public}/{terms.Gallery}/{terms.Level}   ·   Гостям {terms.Visitors}");
                var banner=sim.PreviewMatchdayOptions(g.Id,home.Id).FirstOrDefault(p=>p.Option.Id==MatchdayPlanCatalog.HomeBanner);
                var rail=sim.PreviewMatchdayOptions(g.Id,away.Id).FirstOrDefault(p=>p.Option.Id==MatchdayPlanCatalog.AwayRail);
                if (banner!=null && rail!=null)
                {
                    var rest=g.Cash-banner.Option.Cost-rail.Option.Cost;
                    string Price(decimal amount)=>amount.ToString("0.##",UiCulture);
                    note.Text+="\n"+L("At opening prices","По стартовым ценам")+
                        $"   /   {L("Banner","Баннер")} {home.Date:dd.MM} · {Price(banner.Option.Cost)}"+
                        $"   /   {L("Train","Поезд")} {away.Date:dd.MM} · {Price(rail.Option.Cost)}"+
                        "   /   "+(rest<0 ? L("Short by ","Не хватает ") : L("Left ","Останется "))+Price(Math.Abs(rest));
                }
                return;
            }
            if (FileAccess.FileExists(SelectedSavePath))
            {
                note.Text=L("Occupied slot. Go back and choose an empty slot.","Слот занят. Вернитесь и выберите свободный слот.");
                return;
            }
            Launch(seed,false,CampaignFormat.Classic,sandbox:world);
        }
        Command(commands,"check",L("Preview","Проверить"),()=>Attempt(()=>Preview(false)));
        string CheckText(LocalWorldFile file) => (file.Checked
            ? L("checksum matches", "сумма совпадает") : L("no checksum", "без контрольной суммы")) +
            "  ·  " + file.Sha256[..10];
        void CopyWorld(bool one)
        {
            Capture();
            var next = project.Upgrade();
            var payload = one ? next.SingleLeague(next.StartCountry,next.StartEnd) : next;
            SandboxFactory.Create(payload,Seed());
            var copy = SandboxFiles.Write(dir,payload,one);
            ListFiles(copy.Name);
            project=next;
            if (!one || next.Countries.Count == 1) _draftChanged=false;
            pendingImport=null;
            note.Text=L("Local v2 copy   /   ","Локальная копия v2   /   ")+copy.Name+
                L("   ·   Keep the .sha256 file alongside it.", "   ·   Оставьте рядом файл .sha256.");
        }
        Command(commands,"export",L("Save a copy","Сохранить копию"),()=>Attempt(()=>CopyWorld(false)));
        Command(commands,"league-copy",L("Copy league","Копия лиги"),()=>Attempt(()=>CopyWorld(true)));
        Command(commands,"import",L("Open file","Открыть пакет"),()=>Attempt(()=>
        {
            if (files.Selected<0) {note.Text=L("No local files yet.","Пока нет локальных пакетов.");return;}
            var prior=pendingImport;
            pendingImport=null;
            var incoming=SandboxFiles.Read(dir,files.GetItemText(files.Selected));
            var candidate=incoming.Project;
            SandboxFactory.Create(candidate,Seed());
            if (_draftChanged && prior!=incoming.File)
            {
                pendingImport=incoming.File;
                var leagueTitle=candidate.Countries.Single(c=>c.Number==candidate.StartCountry).League;
                var caution=prior?.Name==incoming.File.Name
                    ? L("The file changed. Review it again.", "Файл изменился. Проверьте копию ещё раз.")
                    : L("Unsaved changes.", "Есть изменения.");
                note.Text=caution+"   /   "+leagueTitle+"  ·  "+CheckText(incoming.File)+"\n"+
                    L("Press Open file again to replace this draft, or save a copy.",
                        "Чтобы заменить черновик, снова нажмите «Открыть пакет». Можно сохранить копию.");
                return;
            }
            project=candidate;
            _draftChanged=false;
            index=project.Countries.ToList().FindIndex(c=>c.Number==project.StartCountry);
            rowIndex=project.Countries[index].Ends.ToList().FindIndex(t=>t.Number==project.StartEnd);
            ShowRow();
            Preview(false);
            note.Text+="   /   "+CheckText(incoming.File);
            if (candidate.Version==1)
                note.Text+=L("   ·   v1. Save a copy to upgrade.","   ·   v1. Для обновления сохраните копию.");
        }));
        Command(commands,"merge",L("Add league","Добавить лигу"),()=>Attempt(()=>
        {
            pendingImport=null;
            if (files.Selected<0) {note.Text=L("No local files yet.","Пока нет локальных пакетов.");return;}
            var source=SandboxFiles.Read(dir,files.GetItemText(files.Selected));
            Capture();
            var candidate=project.WithLeague(source.Project);
            SandboxFactory.Create(candidate,Seed());
            project=candidate;
            _draftChanged=true;
            ShowRow();
            var added=project.Countries.Last();
            note.Text=L("League added to draft","Лига добавлена в черновик")+"   /   "+added.Name+"   ·   "+added.League+"   /   "+CheckText(source.File);
        }));
        Command(commands,"play",L($"Start in slot {_slot}",$"Начать в слоте {_slot}"),()=>Attempt(()=>Preview(true)));
        for(int i=0;i<focus.Count;i++)
        {
            focus[i].FocusNext=focus[i].GetPathTo(focus[(i+1)%focus.Count]);
            focus[i].FocusPrevious=focus[i].GetPathTo(focus[(i+focus.Count-1)%focus.Count]);
        }
        ShowRow();
        Attempt(()=>ListFiles());
        if (_pendingText!=null)
        {
            var fields=focus.OfType<LineEdit>().ToArray();
            for(var i=0;i<fields.Length;i++) fields[i].Text=_pendingText[i];
            SyncLevel();
            governance.Select(_pendingRule);
            if (_pendingPlay is { Length: 4 })
            {
                gatherings.Select(_pendingPlay[0]);
                intake.Select(_pendingPlay[1]);
                planning.Select(_pendingPlay[2]);
                seats.Select(_pendingPlay[3]);
                SeatHint();
            }
            note.Text=L("Draft restored. Check the starting slot before playing.",
                "Черновик восстановлен. Перед стартом проверьте номер слота.");
        }
        else Attempt(()=>Preview(false));
        countryName.GrabFocus();
    }
}
