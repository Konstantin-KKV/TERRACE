extends "matchday_pointer_route.gd"

func named_control(key: String) -> Node:
    return current_scene.find_child(key,true,false)

func key_in(panel: Window, code: Key) -> void:
    for down in [true,false]:
        var event := InputEventKey.new()
        event.pressed = down
        event.keycode = code
        panel.push_input(event,true)
        await process_frame

func type_query(panel: Window, text: String) -> void:
    for letter in text:
        var event := InputEventKey.new()
        event.pressed = true
        event.keycode = letter.to_upper().unicode_at(0)
        event.unicode = letter.unicode_at(0)
        panel.push_input(event,true)
        await process_frame

# The register has no approved flag or seal for several playable countries.
# Also check the transition from a known issuer to an empty search result.
func cleared_issuers() -> bool:
    for key in ["directory-official","directory-union"]:
        var box:=named_control(key) as TextureRect
        var info:=named_control(key+"-info") as Button
        if not check(box!=null and not box.visible and box.texture==null and box.get_meta("plate","?")=="" and
            box.tooltip_text.is_empty() and info!=null and not info.visible and info.tooltip_text.is_empty(),
            "A missing issuer retained a drawing or its source: "+key):return false
    return true

func run() -> void:
    var profile := "terrace-circuit-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file() == profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var inland := OS.get_cmdline_user_args().has("--inland")
    var linked := OS.get_cmdline_user_args().has("--linked")
    var de := OS.get_cmdline_user_args().has("--rhine")
    var rs := OS.get_cmdline_user_args().has("--danube")
    var by_region:=OS.get_cmdline_user_args().has("--berezina")
    var proofreading:=OS.get_cmdline_user_args().has("--two-languages")
    var lower:=OS.get_cmdline_user_args().has("--second")
    var target := ("Slutsk" if lower else "Minsk") if by_region else "Dresden" if de else "Niš" if rs else "Alto Cobre" if inland else "Belvarre"
    var alias := ("Слуцк" if lower else "Минск") if by_region else "Дрезден" if de else "Ниш" if rs else "Альто-Кобре" if inland else "Бельвар"
    if proofreading and rs:
        target="Beograd"
        alias="Белград"
    var firth:=OS.get_cmdline_user_args().has("--firth")
    var lough:=OS.get_cmdline_user_args().has("--lough")
    var channel:=firth or lough
    if firth:
        target="Greenock" if lower else "Glasgow"
        alias="Гринок" if lower else "Глазго"
    if lough:
        target="Ballyclare" if lower else "Belfast"
        alias="Балликлэр" if lower else "Белфаст"
    var es:=OS.get_cmdline_user_args().has("--ibai")
    var biscay:=OS.get_cmdline_user_args().has("--biscay")
    if es:
        target="Getxo" if lower else "Bilbao" if biscay else "Barcelona"
        alias="Гечо" if lower else "Бильбао" if biscay else "Барселона"
    var ba:=OS.get_cmdline_user_args().has("--neretva")
    var other:=OS.get_cmdline_user_args().has("--lights")
    var kos:=OS.get_cmdline_user_args().has("--drini")
    var alb:=OS.get_cmdline_user_args().has("--lana")
    var rivers:=kos or alb
    var morocco:=OS.get_cmdline_user_args().has("--zellij")
    var capital:=OS.get_cmdline_user_args().has("--capital")
    if morocco:
        target="Rabat" if lower or capital else "Agadir" if other else "Casablanca"
        alias="Рабат" if lower or capital else "Агадир" if other else "Касабланка"
    var brazil:=OS.get_cmdline_user_args().has("--varzea")
    var salvador:=OS.get_cmdline_user_args().has("--tile")
    var ferry:=OS.get_cmdline_user_args().has("--ferry")
    if brazil:
        # Both bank and ferry clubs play in Porto Alegre.
        other = other or ferry
        target="Pelotas" if lower else "Salvador" if salvador else "Porto Alegre" if other else "São Paulo"
        alias="Пелотас" if lower else "Салвадор" if salvador else "Порту-Алегри" if other else "Сан-Паулу"
    var carmel:=OS.get_cmdline_user_args().has("--carmel")
    if carmel:
        target="Nazareth" if lower else "Sakhnin" if other else "Haifa"
        alias="Назарет" if lower else "Сахнин" if other else "Хайфа"
    var italy:=OS.get_cmdline_user_args().has("--italy")
    if italy:
        target="Pisa" if lower and other else "Livorno" if lower else "Florence" if other else "Turin"
        alias="Пиза" if lower and other else "Ливорно" if lower else "Флоренция" if other else "Турин"
    var vatra:=OS.get_cmdline_user_args().has("--vatra")
    if vatra:
        target="Kyiv" if lower else "Lviv"
        alias="Киев" if lower else "Львов"
    var turna:=OS.get_cmdline_user_args().has("--turna")
    if turna:
        target="Van" if lower else "Trabzon" if other else "Diyarbakır"
        alias="Ван" if lower else "Трабзон" if other else "Амед"
    var island:=OS.get_cmdline_user_args().has("--mesaoria")
    if island:
        target="Pýla" if lower else "Nicosia"
        alias="Пила" if lower else "Никосия"
    if rivers:
        target=("Krujë" if alb else "Dragash") if lower else ("Tirana" if alb else "Pristina")
        alias=("Круя" if alb else "Драгаш") if lower else ("Тирана" if alb else "Приштина")
    if ba:
        target="Tuzla" if lower else "Mostar"
        alias="Тузла" if lower else "Мостар"
    var press:=""
    if de:
        for option in ["Hall","Appeal","BackPage"]:
            if OS.get_cmdline_user_args().has("--issue="+option):
                press=option
                target="Hamburg"
                alias="Гамбург"
    var overseas:=by_region and OS.get_cmdline_user_args().has("--letters")
    if overseas:
        target="Novopolotsk"
        alias="Новополоцк"
    var count := 32 if morocco else 40 if brazil else 30 if carmel else 40 if italy else 32 if vatra else 38 if turna else 20 if island else 16 if es or channel else 14 if ba or rivers else 12 if by_region else 67 if linked else 48 if de else 19 if rs else 12 if inland else 8
    var menu := str(ProjectSettings.get_setting("application/run/main_scene"))
    change_scene_to_file(menu)
    await scene_changed
    var setup := named_control("start-setup") as FoldableContainer
    setup.folded = false
    var format := named_control("start-format") as OptionButton
    format.select(format.get_item_index(23 if morocco else 22 if brazil else 21 if carmel else 20 if italy else 19 if vatra else 18 if turna else 17 if island else 16 if alb else 15 if kos else 14 if lough else 13 if firth else 12 if es else 11 if ba else 10 if by_region else 8 if linked else 7 if de else 6 if rs else 5 if inland else 4))
    format.item_selected.emit(format.selected)
    (named_control("start-seed") as LineEdit).text = "99"
    for tick in 4: await process_frame
    if not await click("start-home-end",true):return
    for tick in 3: await process_frame
    var panel := named_control("start-directory") as Window
    var query := named_control("directory-filter") as LineEdit
    var rows := named_control("directory-list") as ItemList
    var submit := named_control("directory-choose") as Button
    if not check(panel != null and panel.visible and rows.item_count == count, "Circuit not open"):return
    if not await capture("01-register.png"):return
    await type_query(panel,"zzzz")
    await process_frame
    if not check(rows.item_count == 0 and submit.disabled,"An invalid city can be selected"):return
    if not cleared_issuers():return
    query.select_all()
    await type_query(panel,choose(("الرباط" if lower or capital else "أكادير" if other else "الدار البيضاء") if morocco else ("الناصرة" if lower else "سخنين" if other else "חיפה") if carmel else ("Київ" if lower else "Львів") if vatra else ("Wan" if lower else "Trebizond" if other else "Amed") if turna else ("Πύλα" if lower else "Λευκωσία" if other else "Lefkoşa") if island else "Nis" if rs and not proofreading else "Tiranë" if alb and not lower else "Priština" if kos and not lower else target,alias))
    for tick in 4: await process_frame
    if morocco:
        if not check(rows.item_count==2,"A second club did not match the query"):return
        await type_query(panel," Calque" if lower else " Navette" if capital else " Abrid" if other else " Bobine")
    elif brazil and not lower:
        if not check(rows.item_count==2,"Lost a second stand from the same city"):return
        await type_query(panel," Azulejo" if salvador else " Travessia" if ferry else " Remo" if other else " Linotipo")
    elif carmel and not lower and not other:
        if not check(rows.item_count==2,"Lost a Haifa group"):return
        await type_query(panel," Ropewalk")
    elif italy and not lower and not other:
        if not check(rows.item_count==2,"Lost a Turin neighbour"):return
        await type_query(panel," Telaio")
    elif vatra:
        if not check(rows.item_count==(3 if lower else 2),"Missing a host town group"):return
        await type_query(panel," Субота" if lower else " Брама" if other else " Донецьк")
    elif island and not lower:
        if not check(rows.item_count==2,"A Nicosia rival is missing"):return
        await type_query(panel," Keras" if other else " Platanos")
    elif rivers and not lower:
        if not check(rows.item_count==2,"Stands in the capital must stay distinct"):return
        await type_query(panel,(" Nga" if other else " Shtypi") if alb else (" Ora" if other else " Fleta"))
    elif channel and not lower:
        if not check(rows.item_count==(3 if lough else 2),"Stands in the same city must remain separate"):return
        await type_query(panel,(" Hook" if other else " Ledger") if lough else (" Shuttle" if other else " Gantry"))
    elif es and not biscay and not lower:
        if not check(rows.item_count==2,"Lost a Barcelona stand"):return
        await type_query(panel," Corda" if other else " Rotlle")
    elif ba and not lower:
        if not check(rows.item_count==2,"Mostar groups have been merged"):return
        await type_query(panel," Stara" if other else " Druga")
    elif not press.is_empty():
        if not check(rows.item_count>=4,"Lost a Hamburg club or group"):return
        await type_query(panel," Fleetbogen")
        if not check(rows.item_count==3,"Missing alternatives for one club"):return
        await type_query(panel, " Hausanteil" if press=="Hall" else " Hinterhofdruck" if press=="Appeal" else " Klappst")
    elif rs and proofreading:
        if not check(rows.item_count>=2,"Lost a Belgrade group"):return
        await type_query(panel," Zadnja")
    elif de or rs:
        if not check(rows.item_count == 2, "Two supported groups must be distinguishable in this city "+query.text+" / "+str(rows.item_count)):return
        await type_query(panel, " Papierkahn" if de else " Rani")
    if not check(rows.item_count == 1 and not submit.disabled,"Alias does not resolve"):return
    var text_map:=(de or rs) and not linked and not lower and press.is_empty() and not proofreading
    if text_map:
        if not cleared_issuers():return
        var line:=named_control("directory-official").get_parent()
        var place:=line.get_child(-1) as Label
        var venue:=named_control("directory-union").get_parent().get_child(-1) as Label
        var country:=choose("Germany","Германия") if de else choose("Serbia","Сербия")
        if not check(place!=null and place.is_visible_in_tree() and country in place.text and choose(target,alias) in place.text
            and venue!=null and venue.is_visible_in_tree() and venue.text.get_slice("\n",2).strip_edges()!="",
            "Unillustrated country, city or association lost its name"):return
    if not await capture("02-choice.png"):return
    submit.grab_focus()
    await key_in(panel,KEY_ENTER)
    for tick in 3: await process_frame
    if not check(not is_instance_valid(panel),"Did not confirm the starting club"):return
    var charter:="--public-records" in OS.get_cmdline_user_args()
    if charter:
        var preset:=named_control("start-regional-civic") as OptionButton
        if not check(preset!=null and preset.is_visible_in_tree() and preset.selected==0,
            "The regional register must start as an explicit choice"):return
        preset.select(2)
        preset.item_selected.emit(2)
        for i in 3:await process_frame
    if not await capture("03-launch.png"):return
    if not await click("start-new",true):return
    for tick in 12: await process_frame
    if not await capture("04-headquarters.png"):return
    if not await click(choose("+1 day","+1 день")):return
    var save := await read_pointer_save()
    var origin: Dictionary = save.get("CircuitOrigin",{})
    var cities: Array = save.get("Cities",[]).filter(func(c):return c.Name == target)
    if not check(save.get("FormatVersion")==(304 if charter else 151 if morocco else 149 if brazil else 147 if carmel else 145 if italy else 143 if vatra else 142 if turna else 139 if island else 120 if by_region else 49 if linked else 44 if de or rs or ba or es or channel or rivers else 43) and save.get("CurrentDate")=="2026-07-02" and origin.get("Seed")==99 and origin.get("Inland")==inland and cities.size()==1 and cities[0].Id==origin.City and origin.Group==save.SelectedOrganizationId,"Wrong dated regional start"):return
    change_scene_to_file(menu)
    await scene_changed
    for tick in 4: await process_frame
    if not await click("start-continue",true):return
    for tick in 15: await process_frame
    if not await click(choose("+1 day","+1 день")):return
    var loaded := await read_pointer_save()
    if not check(loaded.get("CurrentDate")=="2026-07-03" and loaded.get("CircuitOrigin")==origin and loaded.SelectedOrganizationId==origin.Group, "Regional reload drift"):return
    if not await capture("05-reloaded.png"):return
    if not press.is_empty():
        if not await check_hamburg(loaded,press):return
        print("GODOT FLEETBOGEN PASS ",choose("EN","RU")," ",root.size," edition=",press,
            " paid=",48 if press=="Hall" else 18 if press=="Appeal" else 4," local=",23 if press=="Hall" else 35,
            " attended=",2 if press=="BackPage" else 5," reload=2 receipt=1")
        root.close_requested.emit()
        return
    if by_region and OS.get_cmdline_user_args().has("--imprint"):
        if not await check_imprint(loaded,lower):return
        print("GODOT IMPRINT PASS ",choose("EN","RU")," ",root.size," start=",target," refused=1 paid=12 reload=2 receipt=1")
        root.close_requested.emit()
        return
    if italy and OS.get_cmdline_user_args().has("--gate-collection"):
        if not await gate_collection(lower):return
        print("GODOT GATE COLLECTION PASS ",choose("EN","RU")," ",root.size," parcels=",2 if lower else 4," letters=1 drives=1 reload=2")
        root.close_requested.emit()
        return
    if overseas:
        if not await check_letters(loaded,lower):return
        print("GODOT ARCHIVE LETTERS PASS ",choose("EN","RU")," ",root.size," local=",lower,
            " copies=2 readers=3 grant=35 reply=1 reload=2 plates=",0 if OS.get_cmdline_user_args().has("--without-local-kit") else 3)
        root.close_requested.emit()
        return
    if by_region and OS.get_cmdline_user_args().has("--minutes"):
        if not await check_minutes(loaded,lower):return
        print("GODOT COMPACT PASS ",choose("EN","RU")," ",root.size," start=",target," evenings=2 cost=70 reload=2 ", "held" if lower else "returned")
        root.close_requested.emit()
        return
    if not await click("nav-world",true):return
    for tick in 6:await process_frame
    var booked:=find_button("season-away-action",true)
    var before_city:String="" if booked==null else booked.get_meta("fixture_id","")
    var find := named_control("atlas-find") as LineEdit
    if not check(find != null and find.is_visible_in_tree(),"Atlas unavailable"):return
    find.grab_focus()
    var address := choose("Eibar","Эйбар") if es and biscay and OS.get_cmdline_user_args().has("--plates") else choose("Girona","Жирона") if es else choose("Zenica","Зеница") if ba else choose("Brest","Брест") if by_region else choose("München","Мюнхен") if de else choose("Surdulica","Сурдулица") if rs else choose("Old Customs","Пуэрто-Каландра")
    if morocco:address=choose("Nador","Надор")
    if brazil:address=choose("Cuiaba","Куяба")
    if carmel:address=choose("Akko","Акко")
    if italy:address=choose("Terni","Терни")
    if vatra:address=choose("Lutsk","Луцк")
    if turna:address=choose("İzmir","Измир")
    if island:address=choose("Baf","Пафос")
    if rivers:address=choose("Shkodra","Шкодер") if alb else choose("Peć","Печ")
    if channel:address=choose("Larne","Ларн") if lough else choose("Perth","Перт")
    await type_query(root,address)
    var matches := named_control("atlas-matches") as VBoxContainer
    if not check(matches.get_child_count()==1 and matches.get_child(0) is Button,"Atlas did not resolve the ground or alias"):return
    await key_in(root,KEY_ENTER)
    for tick in 6:await process_frame
    var link := named_control("atlas-registration") as Label
    if not check(link != null and link.is_visible_in_tree() and link.text.contains(choose("fictional circuit","вымышленная лига") if by_region or ba or es or channel or rivers or island or turna or vatra or italy or carmel or brazil or morocco else choose("fictional clubs","вымышленные клубы") if de or rs else choose("Football Union","Футбольный союз")),"Missing association after changing cities"):return
    if channel or rivers or island or turna or vatra or italy or carmel or brazil or morocco:
        var still:=find_button("season-away-action",true)
        if not check(not before_city.is_empty() and still!=null and still.get_meta("fixture_id","")==before_city and
            named_control("regional-journeys").is_ancestor_of(still),"City switch lost the club ticket"):return
    if text_map:
        if not check(named_control("atlas-official")==null and named_control("atlas-association")==null,
            "An absent issuer borrowed another territory's plate"):return
        print("GODOT TEXT MAP PASS ",choose("EN","RU")," ",target," -> ",address)
    if not await capture("06-atlas.png"):return
    if morocco:
        var actor:="Salim Rahali" if lower else "Sara Bennani" if capital else "Nadia Amrane" if other else "Lina Berrada"
        var seasons:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-0010"))
        var planned:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-zellij" and "Zellij" in link.text and seasons.size()==2 and
            seasons.all(func(s):return s.ParticipantClubIds.size()==16 and s.FixtureIds.size()==240) and
            planned.size()==480 and seasons[int(lower)].ParticipantClubIds.has(origin.Club) and
            planned.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==30,
            "Missing Zellij draw, association or group"):return
        if not await calendar_member(loaded,actor):return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            var room:="La Planche" if lower else "Le Troisième Rang" if capital else "Les Deux Plumes" if other else "Le Carbone"
            if not await proof_table(false,false,with_reader,room):return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",room," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        print("GODOT ZELLIJ PASS ",choose("EN","RU")," ",root.size," start=",actor," teams=32 games=480 member=1 reload=2")
        root.close_requested.emit()
        return
    if brazil:
        var actor:="João Peixoto" if lower else "Marta Conceição" if salvador else "Caio Rosa" if ferry else "Noemi Vargas" if other else "Luana Prado"
        var seasons:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000f"))
        var planned:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-varzea" and "Várzea" in link.text and seasons.size()==2 and
            seasons.all(func(s):return s.ParticipantClubIds.size()==20 and s.FixtureIds.size()==190) and
            planned.size()==380 and seasons[int(lower)].ParticipantClubIds.has(origin.Club) and
            planned.all(func(f):return f.Date.begins_with("2026-")) and
            planned.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==19,
            "Missing half-season, association or group"):return
        if not await calendar_member(loaded,actor):return
        if OS.get_cmdline_user_args().has("--invite"):
            if not await start_captions({},true):return
            print("GODOT CITY PRINT PASS ",choose("EN","RU")," ",root.size," start=",actor," debit=4 authors=2 reload=3")
            root.close_requested.emit()
            return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            var room:="Mãos na Grade" if salvador else "Margem de Lá" if ferry else "Banco Comprido" if other else "Tipo Móvel"
            if not await proof_table(false,false,with_reader,room):return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",room," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        print("GODOT VARZEA PASS ",choose("EN","RU")," ",root.size," start=",actor," teams=40 games=380 member=1 reload=2")
        root.close_requested.emit()
        return
    if carmel:
        var actor:="Nour Salim" if lower else "Dalia Daher" if other else "Tamar Naveh"
        var seasons:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000e"))
        var planned:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-carmel" and "Carmel" in link.text and seasons.size()==2 and
            seasons[0].ParticipantClubIds.size()==14 and seasons[1].ParticipantClubIds.size()==16 and planned.size()==422 and
            seasons[int(lower)].ParticipantClubIds.has(origin.Club) and
            planned.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==(30 if lower else 26),
            "Lost club or first-stage draw"):return
        if not await calendar_member(loaded,actor):return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            var room:="The Blue Bench" if lower else "Gate of Figs" if other else "Spare Key"
            if not await proof_table(false,false,with_reader,room):return
            if OS.get_cmdline_user_args().has("--drill"):
                print("GODOT PASSING PASS ",choose("EN","RU")," ",root.size," fee=5 hours=2 group=65 readers=0 place=3 reload=4")
                root.close_requested.emit()
                return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",room," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        print("GODOT CARMEL PASS ",choose("EN","RU")," ",root.size," start=",actor," teams=30 games=422 member=1 reload=2")
        root.close_requested.emit()
        return
    if italy:
        var actor:="Livia Landi" if lower and other else "Viola Mori" if lower else "Martina Neri" if other else "Nadia Barbero"
        var seasons:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000d"))
        var planned:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-filigrana" and "Filigrana" in link.text and seasons.size()==2 and
            seasons.all(func(s):return s.ParticipantClubIds.size()==20) and planned.size()==760 and
            seasons[int(lower)].ParticipantClubIds.has(origin.Club) and
            planned.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==38,
            "Lost club or Italian draw"):return
        if not await calendar_member(loaded,actor):return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            var room:="Riga Blu" if lower and other else "Libro di Bordo" if lower else "Filo Comune" if other else "Banco Otto"
            if not await proof_table(false,false,with_reader,room):return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",room," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        print("GODOT FILIGRANA PASS ",choose("EN","RU")," ",root.size," start=",actor," teams=40 games=760 member=1 reload=2")
        root.close_requested.emit()
        return
    if vatra:
        var actor:="Larysa Bondar" if lower else "Marko Holub" if other else "Olena Horova"
        var seasons:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000c"))
        var planned:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-vatra" and "Vatra" in link.text and seasons.size()==2 and
            seasons.all(func(s):return s.ParticipantClubIds.size()==16) and planned.size()==480 and
            seasons[int(lower)].ParticipantClubIds.has(origin.Club) and
            planned.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==30,
            "Lost host town, club or Ukrainian draw"):return
        if not await calendar_member(loaded,actor):return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            var room:="Після дзвінка" if lower else "Лиштва" if other else "Дві адреси"
            if not await proof_table(false,false,with_reader,room):return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",room," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        if OS.get_cmdline_user_args().has("--boot-loans"):
            if not await kit_exchange():return
            print("GODOT VATRA KIT PASS ",choose("EN","RU")," ",root.size," fee=3 group=125 pairs=2 place=3 reload=3")
            root.close_requested.emit()
            return
        print("GODOT VATRA PASS ",choose("EN","RU")," ",root.size," start=",actor," teams=32 games=480 member=1 reload=2")
        root.close_requested.emit()
        return
    if turna:
        var actor:="Dilan Koç" if lower else "Deniz Eren" if other else "Narin Bulut"
        var seasons:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000b"))
        var planned:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-turna" and "Turna" in link.text and seasons.size()==2 and
            seasons[0].ParticipantClubIds.size()==18 and seasons[1].ParticipantClubIds.size()==20 and
            seasons[int(lower)].ParticipantClubIds.has(origin.Club) and planned.size()==686 and
            planned.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==(38 if lower else 34),
            "Wrong district or Turkish draw"):return
        if not await click("season-away-action",true) or not await click("room-open-fixture-plan",true):return
        if not lower and not other and not check(choose("14 h 25 min","14 ч 25 мин") in named_control("serrandia-journey").text,
            "The 865-minute trip is not shown in hours and minutes"):return
        if not check(find_button("travel-preview-away-rail",true)==null and find_button("travel-preview-shared-bus",true)!=null,
            "Expected local bus and no rail"):return
        if not await click("travel-preview-shared-bus",true) or not await capture("06a-bus.png"):return
        if not await click("travel-pay-shared-bus",true):return
        var paid:=await read_pointer_save()
        var bus:Array=paid.MatchdayPlans.filter(func(p):return p.OrganizationId==origin.Group and p.FixtureId==before_city)
        if not check(bus.size()==1 and bus[0].OptionId=="shared-bus" and bus[0].Capacity==4 and
            paid.Transactions.any(func(t):return t.Id==bus[0].TransactionId and t.Amount==-bus[0].Cost),
            "Paid bus did not match atlas fixture"):return
        if not await calendar_member(paid,actor):return
        var saved:=await read_pointer_save()
        if not check(saved.MatchdayPlans.has(bus[0]),"Personal career lost the group bus"):return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            var room:="Göl Postası" if lower else "Üç Halat" if other else "İki Defter"
            if not await proof_table(false,false,with_reader,room):return
            var final:=await read_pointer_save()
            if not check(final.MatchdayPlans.has(bus[0]),"Lost the bus after the reading"):return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",room," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        print("GODOT TURNA PASS ",choose("EN","RU")," ",root.size," start=",target," teams=38 games=686 member=1 reload=2")
        root.close_requested.emit()
        return
    if island:
        var team:="Two Tables" if lower else "Keras" if other else "Platanos"
        var actor:="Sevim Kaya" if lower else "Kemal Ozkan" if other else "Elli Kyriakou"
        var season:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-000a"))
        var games:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        if not check(origin.Key=="terrace-mesaoria" and "Mesaoria" in link.text and
            season.size()==2 and season[0].ParticipantClubIds.size()==14 and season[1].ParticipantClubIds.size()==6 and
            season[int(lower)].ParticipantClubIds.has(origin.Club) and games.size()==212 and
            games.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==(10 if lower else 26),
            "Wrong island season or association"):return
        if not await click("season-away-action",true) or not await click("room-open-fixture-plan",true):return
        if not check(find_button("travel-preview-away-rail",true)==null and find_button("travel-preview-shared-bus",true)!=null,
            "Expected local bus and no rail"):return
        if not await click("travel-preview-shared-bus",true) or not await capture("06a-bus.png"):return
        if not await click("travel-pay-shared-bus",true):return
        var paid:=await read_pointer_save()
        var bus:Array=paid.MatchdayPlans.filter(func(p):return p.OrganizationId==origin.Group and p.FixtureId==before_city)
        if not check(bus.size()==1 and bus[0].OptionId=="shared-bus" and bus[0].Capacity==4 and
            paid.Transactions.any(func(t):return t.Id==bus[0].TransactionId and t.Amount==-bus[0].Cost),
            "Paid bus did not match atlas fixture"):return
        var rotation:=OS.get_cmdline_user_args().has("--rotation")
        var derby:=OS.get_cmdline_user_args().has("--captions")
        if proofreading or rotation or derby:
            actor="Fikret Yilmaz" if lower else "Aris Savva" if other else "Nikos Markides"
        if not await calendar_member(paid,actor):return
        var saved:=await read_pointer_save()
        if not check(saved.MatchdayPlans.has(bus[0]),"Personal career lost group transport"):return
        if derby:
            if not await start_captions(bus[0]):return
            print("GODOT CITY PRINT PASS ",choose("EN","RU")," ",root.size," start=Stoa17 debit=6 authors=2 reload=3")
            root.close_requested.emit()
            return
        if rotation:
            if not await check_channel_print(false,false,true):return
            var played:=await read_pointer_save()
            if not check(played.MatchdayPlans.has(bus[0]),"Lost the bus after the cup"):return
            print("GODOT CITY PRINT PASS ",choose("EN","RU")," ",root.size," start=Two Tables private=1 debit=7 cup=2 performance=9 reload=3")
            root.close_requested.emit()
            return
        if proofreading:
            var with_reader:=OS.get_cmdline_user_args().has("--read-together")
            if not await proof_table(false,false,with_reader,team):return
            var final:=await read_pointer_save()
            if not check(final.MatchdayPlans.has(bus[0]),"Lost the bus after the reading"):return
            print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",team," debit=",5 if with_reader else 2," originals=2 readers=2 reload=3")
            root.close_requested.emit()
            return
        print("GODOT ISLAND PASS ",choose("EN","RU")," ",root.size," start=",team," teams=20 games=212 bus=4 member=1 reload=2")
        root.close_requested.emit()
        return
    if proofreading:
        if not check(("FSS" if rs else "FSHF" if alb else "FFK") in link.text,"Lost football association"):return
        if not await calendar_member(loaded,"Maša Lazović" if rs else "Elira Basha" if alb else "Arta Kodra"):return
        var paired:=OS.get_cmdline_user_args().has("--read-together")
        if not await proof_table(rs,alb,paired):return
        print("GODOT LANGUAGE PASS ",choose("EN","RU")," ",root.size," start=",target," debit=",5 if paired else 2," originals=2 readers=2 reload=3")
        root.close_requested.emit()
        return
    if rivers:
        var team:=("Tezgjahu" if lower else "Oborri" if other else "Daktilografi") if alb else ("Bora" if lower else "Kulla" if other else "Shtypshkronja")
        var actor:=("Arta Veliu" if lower else "Blendi Luli" if other else "Elira Basha") if alb else ("Elma Ahmeti" if lower else "Drita Aliu" if other else "Arta Kodra")
        var season:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-"+("0009" if alb else "0008")))
        var games:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        var itinerary:=named_control("country-route-caption") as Label
        if not check(origin.Key==("terrace-lana" if alb else "terrace-drini") and ("FSHF" if alb else "FFK") in link.text and
            (alb or "2016" in link.text) and season.size()==2 and season[0].ParticipantClubIds.size()==10 and
            season[1].ParticipantClubIds.size()==4 and season[int(lower)].ParticipantClubIds.has(origin.Club) and
            games.size()==(147 if alb else 192) and games.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==(6 if lower else 27 if alb else 36) and
            itinerary!=null and choose("km","км") in itinerary.text,"Incomplete regional draw, association or journey"):return
        if not await calendar_member(loaded,actor):return
        print("GODOT RIVERS PASS ",choose("EN","RU")," ",root.size," start=",team," teams=14 games=",147 if alb else 192," member=1 reload=2")
        root.close_requested.emit()
        return
    if channel:
        var team:=("Fold" if lower else "Rivet" if other else "Shuttle") if lough else ("Buoy" if lower else "Loom" if other else "Riveters")
        var actor:=("June Lynch" if lower else "Joel Reid" if other else "Orla Kane") if lough else ("Lewis Clark" if lower else "Sara Shah" if other else "Eilidh Mason")
        var union:=choose("Northern Ireland","Северная Ирландия") if lough else choose("Scotland","Шотландия")
        var words := named_control("atlas-note-20000000000000050000%012x" % (706 if lough else 607)) as Label
        var quote := choose("Confirm the return before accepting a late kick-off","Соглашаться на позднее начало матча только после подтверждения обратного рейса") if lough else choose("Sell programmes on market mornings","Продавать программки по утрам в базарные дни")
        if not check(link.text.count(union)==1 and words!=null and words.is_visible_in_tree() and quote in words.text,"Repeated region or wrong public principle"):return
        var code:="0007" if lough else "0006"
        var season:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-"+code))
        var games:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        var itinerary:=named_control("country-route-caption") as Label
        if not check(origin.Key==("terrace-lough" if lough else "terrace-firth") and union in link.text and
            season.size()==2 and season[0].ParticipantClubIds.size()==12 and season[1].ParticipantClubIds.size()==4 and
            season[int(lower)].ParticipantClubIds.has(origin.Club) and games.size()==210 and
            games.filter(func(f):return f.HomeClubId==origin.Club or f.AwayClubId==origin.Club).size()==(6 if lower else 33) and
            itinerary!=null and address in itinerary.text and choose("km","км") in itinerary.text,
            "Incomplete draw, route or association"):return
        if not await calendar_member(loaded,actor):return
        if OS.get_cmdline_user_args().has("--city-print"):
            if not await check_channel_print(lough,other):return
            print("GODOT CITY PRINT PASS ",choose("EN","RU")," ",root.size," start=",team," private=",int(other)," debit=",0 if other else 6 if lough else 3," reload=3")
            root.close_requested.emit()
            return
        print("GODOT CHANNEL PASS ",choose("EN","RU")," ",root.size," start=",team," teams=16 games=210 member=1 reload=2")
        root.close_requested.emit()
        return
    if es:
        var team:="Olatu" if lower else "Itsasargi" if biscay else "Moll" if other else "Volta"
        var actor:="Gorka Ríos" if lower else "Unai Larrea" if biscay else "Pol Costa" if other else "Laia Grau"
        var season:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-0005"))
        var games:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        var itinerary:=named_control("country-route-caption") as Label
        if not check(origin.Key=="terrace-ibai" and season.size()==2 and
            season[0].ParticipantClubIds.size()==12 and season[1].ParticipantClubIds.size()==4 and
            season[int(lower)].ParticipantClubIds.has(origin.Club) and games.size()==144 and
            games.filter(func(f):return f.HomeClubId==origin.Club).size()==(3 if lower else 11) and
            games.filter(func(f):return f.AwayClubId==origin.Club).size()==(3 if lower else 11) and
            itinerary!=null and address in itinerary.text and choose("km","км") in itinerary.text,
            "Incomplete Ibai calendar or city link"):return
        var plates:=OS.get_cmdline_user_args().has("--plates")
        if plates and not await ibai_workshop(biscay):return
        if not await calendar_member(loaded,actor):return
        if plates:
            if not await ibai_books(biscay):return
            if OS.get_cmdline_user_args().has("--transcript"):
                if not await check_transcript(biscay):return
                print("GODOT PARALLEL PASS ",choose("EN","RU")," ",root.size," start=",team," texts=2 debit=2 readers=2 reload=4")
                root.close_requested.emit()
                return
            print("GODOT IBAI BOOK PASS ",choose("EN","RU")," ",root.size," start=",team," language=2 culture=2 flags=3 decision=1 reload=3")
            root.close_requested.emit()
            return
        print("GODOT IBAI PASS ",choose("EN","RU")," ",root.size," start=",team," teams=16 games=144 route=Girona member=1 reload=2")
        root.close_requested.emit()
        return
    if ba:
        var team:="Kristal" if lower else "Svjetlo" if other else "Luk"
        var actor:="Sanja Rašić" if lower else "Toni Zukić" if other else "Mirna Pehar"
        var season:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-0004"))
        var games:Array=loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-"))
        var itinerary:=named_control("country-route-caption") as Label
        if not check(origin.Key=="terrace-neretva" and season.size()==2 and
            season[0].ParticipantClubIds.size()==10 and season[1].ParticipantClubIds.size()==4 and
            season[int(lower)].ParticipantClubIds.has(origin.Club) and games.size()==192 and
            games.filter(func(f):return f.HomeClubId==origin.Club).size()==(3 if lower else 18) and
            games.filter(func(f):return f.AwayClubId==origin.Club).size()==(3 if lower else 18) and
            itinerary!=null and address in itinerary.text and choose("km","км") in itinerary.text,
            "Incomplete Neretva opening or missing route"):return
        if not await calendar_member(loaded,actor):return
        if OS.get_cmdline_user_args().has("--interview"):
            if not await check_interview(other):return
            print("GODOT INTERVIEW PASS ",choose("EN","RU")," ",root.size," start=",team," private=2 visit=1 shift=1 copies=",0 if other else 1," reload=3")
            root.close_requested.emit()
            return
        print("GODOT NERETVA PASS ",choose("EN","RU")," ",root.size," start=",team," teams=14 games=192 route=Zenica member=1 reload=2")
        root.close_requested.emit()
        return
    if by_region:
        if not await check_calendar(loaded,lower):return
        print("GODOT BEREZINA PASS ",choose("EN","RU")," ",root.size," start=",target," teams=12 games=68 route=Brest member=1 reload=2")
        root.close_requested.emit()
        return
    if de or rs:
        var plot := named_control("country-route-plot") as Control
        var route := named_control("country-route-caption") as Label
        if not check(plot != null and plot.is_visible_in_tree() and route != null and route.text.contains(address)
            and route.text.contains(choose("km","км")) and route.text.contains(choose("min","мин")), "Destination or fare missing"):return
        var previous := route.text
        if not await click("atlas-zoom-in",true):return
        if not check(plot.call("Magnification") > 1, "The active map did not zoom"):return
        if not await click("atlas-zoom-reset",true):return
        plot.grab_focus()
        await key_in(root,KEY_PAGEDOWN)
        for tick in 5: await process_frame
        if not check(route.text != previous and plot.has_focus(),"Keyboard city selection did not update the itinerary"):return
        await key_in(root,KEY_PAGEUP)
        for tick in 5: await process_frame
        if not check(route.text == previous, "Lost original itinerary"):return
        if linked:
            if not await switch_country(de,loaded):return
            print("LINKED PASS ",target," ",choose("EN","RU")," ",root.size)
            quit(0)
            return
        if not await click(choose("Personal career","Личная карьера")):return
        var person := "Milan Auerbach" if de else "Teodor Jović"
        var picker := named_control("career-candidate") as OptionButton
        if not check(picker.get_item_text(picker.selected).begins_with(person)
            and picker.item_count < 20, "Career opened on an unrelated club or leader"):return
        for i in picker.item_count:
            if picker.get_item_text(i).begins_with(person):
                picker.select(i)
                picker.item_selected.emit(i)
                break
        if not await click(choose("Begin as ","Начать за: ")+person):return
        if not await capture("07-career.png"):return
        if not await click(choose("+7 days","+7 дней")):return
        var after := await read_pointer_save()
        if not check(after.get("PersonalCareer") != null and after.get("CircuitOrigin")==origin,"Career detached from start"):return
        if OS.get_cmdline_user_args().has("--form"):
            for week in 11:
                # The narrow date strip can reflow after a match. Allow the layout to settle
                # before finding the next control, without ever retrying an advance.
                for idle in 8:await process_frame
                if not await click(choose("+7 days","+7 дней")):return
            var recent := await read_pointer_save()
            if not check(recent.CurrentDate=="2026-09-25","Weekly advance drift"):return
            if not check(recent.History.any(func(e): return e.Type=="FixtureResult" and origin.Club in e.RelatedEntityIds),"No result for our club"):return
            if not await click(choose("Organization mode","Режим группы")):return
            if not await click("nav-matchday",true):return
            for frame in 7:await process_frame
            var note := named_control("matchday-form") as Label
            if not check(note != null and note.is_visible_in_tree() and note.text.contains(choose("expected","прогноз")), "Pre-match report missing"):return
            if not await capture("08-form.png"):return
            print("FORM PASS ",note.text, " on ",recent.CurrentDate)
        if OS.get_cmdline_user_args().has("--roll-year"):
            for week in 50:
                if not await click(choose("+7 days","+7 дней")):return
            var future := await read_pointer_save()
            var moves: Array = future.get("History",[]).filter(func(h):return h.Type == "LeagueDivisionChanges")
            if not check(moves.size()==1,"No promotion "+str(future.get("CurrentDate"))):return
            if not await click(choose("Load","Загрузить")):return
            for frame in 900:
                if named_control("campaign-loading") == null:break
                await process_frame
            if not check(named_control("campaign-loading") == null, "Timed out opening new season"):return
            if not await click(choose("Organization mode","Режим группы")):return
            if not await click("nav-world",true):return
            if not await capture("08-next-season.png"):return
    print("CIRCUIT PASS ", target," ", choose("EN","RU"), " ",root.size, " ",origin.Group)
    quit(0)

func change_stand(group: String) -> bool:
    var picker := named_control("campaign-group") as OptionButton
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with(group+"   /"):
            picker.grab_focus()
            await key_in(root, KEY_SPACE)
            var menu := picker.get_popup()
            if not check(menu.visible,"Group menu not open"):return false
            for frame in 3:await process_frame
            for step_index in picker.item_count+5:
                if menu.get_focused_item() == i:break
                await key_in(root, KEY_DOWN if menu.get_focused_item()<i else KEY_UP)
            if not check(menu.get_focused_item() == i, "Did not reach group"):return false
            await key_in(root,KEY_ENTER)
            for frame in 6:await process_frame
            return check(picker.selected == i, "Did not enter "+group)
    return check(false,"No such group "+group)

func visit_other_country(de: bool, remote: bool) -> bool:
    var find := named_control("atlas-find") as LineEdit
    if not find.is_visible_in_tree() and not await click("nav-world",true):return false
    find.grab_focus()
    find.select_all()
    var target := choose("Nis","Ниш") if de else choose("Dresden","Дрезден")
    await type_query(root,target)
    await key_in(root,KEY_ENTER)
    for frame in 6:await process_frame
    var plate := named_control("atlas-registration") as Label
    var caption := named_control("country-route-caption") as Label
    var expected := choose("Background","Фоновая") if remote else choose("Active","Активная")
    if not check(plate.visible and plate.text.contains(expected) and caption.is_visible_in_tree()
        and caption.text.contains(choose("Niš","Ниш") if de else target),"Country detail failed "+plate.text+" / "+caption.text):return false
    return true

func switch_country(de: bool, previous: Dictionary) -> bool:
    if not check(previous.get("LinkedCircuit",{}).get("Key","") == ("terrace-danube" if de else "terrace-rhine"), "Other country missing"):return false
    if not await visit_other_country(de,true):return false
    if not await capture("07-remote.png"):return false
    var second := "Rani voz" if de else "Der Papierkahn"
    if not await change_stand(second):return false
    if not await visit_other_country(de,false):return false
    var next := await read_pointer_save()
    if not check(next.get("CircuitOrigin")==previous.CircuitOrigin and next.get("LinkedCircuit")==previous.LinkedCircuit
        and previous.Organizations == next.get("Organizations") and previous.CurrentDate == next.get("CurrentDate")
        and previous.SelectedOrganizationId != next.get("SelectedOrganizationId"), "Switch rebuilt the world"):return false
    if not await capture("08-active.png"):return false
    if not await click(choose("Load","Загрузить")):return false
    for frame in 900:
        if named_control("campaign-loading") == null:break
        await process_frame
    if not check(named_control("campaign-loading") == null, "Still loading pair"):return false
    if not await click(choose("+7 days","+7 дней")):return false
    var loaded := await read_pointer_save()
    if not check(loaded.get("SelectedOrganizationId")==next.SelectedOrganizationId and loaded.get("CurrentDate")=="2026-07-10","Lost active country"):return false
    if not await change_stand("Der Papierkahn" if de else "Rani voz"):return false
    var back := await read_pointer_save()
    if not check(back.get("SelectedOrganizationId")==previous.SelectedOrganizationId and back.get("Organizations")==loaded.Organizations
        and back.get("History")==loaded.History, "Altered ledger, membership or history on return"):return false
    return await capture("09-return.png")

func check_calendar(loaded:Dictionary,lower:bool)->bool:
    var origin:Dictionary=loaded.CircuitOrigin
    var season:Array=loaded.Seasons.filter(func(s):return s.CompetitionId.begins_with("77000000-0000-0008-0003"))
    var plot:=named_control("country-route-plot") as Control
    var route:=named_control("country-route-caption") as Label
    if not check(plot!=null and plot.is_visible_in_tree() and route!=null and choose("Brest","Брест") in route.text
        and choose("km","км") in route.text,"No domestic itinerary"):return false
    if not check(origin.Key=="terrace-berezina" and season.size()==2 and
        season[0].ParticipantClubIds.size()==8 and season[1].ParticipantClubIds.size()==4 and
        season[int(lower)].ParticipantClubIds.has(origin.Club) and loaded.Fixtures.filter(func(f):return f.Id.begins_with("8d000000-") and f.Date.begins_with("2026-")).size()==68,"Wrong July opening"):return false
    return await calendar_member(loaded,"Anton Kruk" if lower else "Ira Sianko")

func calendar_member(loaded:Dictionary,person:String)->bool:
    var origin:Dictionary=loaded.CircuitOrigin
    if not await click("campaign-career-mode",true):return false
    var picker:=named_control("career-candidate") as OptionButton
    var seen:=false
    for i in picker.item_count:
        if picker.get_item_text(i).begins_with(person):
            picker.select(i)
            picker.item_selected.emit(i)
            seen=true
            break
    if not check(seen,"No ordinary supporter from selected town"):return false
    if not await click(choose("Begin as ","Начать за: ")+person):return false
    if not await capture("07-career.png") or not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    var who:Dictionary=loaded.Characters.filter(func(c):return c.Name==person)[0]
    if not check(after.PersonalCareer.CharacterId.Value==who.Id and after.CircuitOrigin==origin and
        after.CurrentDate=="2026-07-10","Lost founding city or person"):return false
    if not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await click("read-city-life",true) or not await capture("08-local.png"):return false
    var final:=await read_pointer_save()
    return check(final.PersonalCareer==after.PersonalCareer and final.Seasons==after.Seasons and
        final.CircuitOrigin==origin,"Regional history lost on reload")

func ground_print(team: String) -> bool:
    var teams := ["Tipo Móvel","Banco Comprido","Margem de Lá","Mãos na Grade"]
    var blocks := ["letters","bench","ferry","ramp"]
    var grounds := ["Pátio das Letras","Cais da Cal","Parque da Balsa","Largo da Oficina"]
    var i := teams.find(team)
    var before := await read_pointer_save()
    var home := "73000000-0000-0008-000f-00000000000"+str(i+1)
    if i<0 or not await click("city-place-open",true):return false
    for frame in 5: await process_frame
    var line := named_control("city-ground-note") as Label
    var training := find_button("city-ground-date",true)
    if not check(line!=null and line.is_visible_in_tree() and grounds[i] in line.text
        and line.get_meta("venue","")==home and training!=null and not training.disabled,
        "Posting was for another club or has no training link"):return false
    var date: String=training.get_meta("day","")
    if not await capture_folio("10a-ground.png",line) or not await click("city-ground-date",true):return false
    for frame in 5: await process_frame
    var print_frame := named_control("local-activity") as Control
    var list := named_control("city-calendar") as ItemList
    var selector := named_control("city-type") as OptionButton
    var attend := find_button("city-attend",true)
    if not check(print_frame!=null and print_frame.get_meta("local_print","")==blocks[i]
        and print_frame.get_meta("local_venue","")==home and not print_frame.has_meta("illustration")
        and list!=null and list.get_selected_items().size()==1 and selector.selected==2
        and list.get_item_text(list.get_selected_items()[0]).begins_with(date.substr(8,2)+"."+date.substr(5,2))
        and attend!=null and attend.disabled and before==await read_pointer_save(),
        "Wrong ground, unexpected charge, date jump or admission"):return false
    if not await capture_folio("10b-elevation.png",print_frame):return false
    selector.select(1)
    selector.item_selected.emit(1)
    for frame in 5:await process_frame
    var back := named_control("local-activity") as Control
    if not check(back!=null and not back.has_meta("local_print") and before==await read_pointer_save(),
        "Print outlived its venue or the visit was booked early"):return false
    print("CITY PRINT ",team," ",grounds[i]," ",blocks[i]," ",date)
    return true

func verify_local_source(expect_url:String="",retrospective:bool=false)->bool:
    var note:=named_control("city-reference") as Label
    if not check(note!=null and choose("Fictional interviews","Беседы вымышлены") in note.text and
        choose("Checked ","Проверено ") in note.tooltip_text and "https://" in note.accessibility_description and
        (expect_url.is_empty() or expect_url in note.accessibility_description) and
        (choose("Retrospective","Ретроспектива") in note.text)==retrospective,
        "Missing source, scope, date or separation of history and fiction. "+("No note" if note==null else
        note.text+" / "+note.accessibility_description)):return false
    if retrospective and not check("30.10.2026" in note.text,"Missing retrospective publication date"):return false
    if not await capture_folio("12a-evidence.png",note):return false
    return check(note.get_line_count()==note.get_visible_line_count(),"Clipped local source")

func proof_table(rs:bool,alb:bool,paired:bool,team:String="")->bool:
    var one:="Srpski" if rs else "Shqip"
    var two:="Magyar" if rs else "Italiano" if alb else "Srpski"
    var turna:=team in ["İki Defter","Göl Postası","Üç Halat"]
    var vatra:=team in ["Дві адреси","Лиштва","Після дзвінка"]
    var italy:=team in ["Banco Otto","Filo Comune","Libro di Bordo","Riga Blu"]
    var carmel:=team in ["Spare Key","Gate of Figs","The Blue Bench"]
    var brazil:=team in ["Tipo Móvel","Banco Comprido","Margem de Lá","Mãos na Grade"]
    var morocco:=team in ["Le Carbone","Les Deux Plumes","Le Troisième Rang","La Planche"]
    var island:=not team.is_empty() and not turna and not vatra and not italy and not carmel and not brazil and not morocco
    var reverse:=island and team!="Platanos"
    var source:="1930" if alb else "1991"
    if island:
        one="Türkçe" if reverse else "Ελληνικά"
        two="Ελληνικά" if reverse else "Türkçe"
        source="2016" if team=="Two Tables" else "1940"
    if morocco:
        one="العربية"
        two="Français"
        source="2019" if team=="Le Carbone" else choose("Tifinagh","тифинаг") if team=="Les Deux Plumes" else "2022"
    if brazil:
        one="Português"
        two="English" if team in ["Margem de Lá","Mãos na Grade"] else "Español"
        source="Libras" if team=="Mãos na Grade" else "2016" if team=="Margem de Lá" else "2015" if team=="Banco Comprido" else "1980"
    if carmel:
        reverse=team!="Spare Key"
        one="العربية" if reverse else "עברית"
        two="English" if team=="The Blue Bench" else "עברית" if reverse else "العربية"
        source="2007" if team=="The Blue Bench" else "2004" if reverse else "2017"
    if italy:
        one="Italiano"
        two="Français" if team=="Banco Otto" else "Shqip" if team=="Riga Blu" else "English"
        source="2014" if team in ["Banco Otto","Filo Comune"] else "2013"
    if vatra:
        one="Українська"
        two="Русский" if team=="Дві адреси" else "Polski" if team=="Лиштва" else "English"
        source="2018" if team=="Після дзвінка" else "2014"
    if turna:
        reverse=team=="İki Defter"
        one="Kurmancî" if reverse else "Türkçe"
        two="Türkçe" if reverse else "Deutsch" if team=="Üç Halat" else "Kurmancî"
        source="Amedspor" if reverse else "Trabzonspor" if team=="Üç Halat" else "2025"
    if not await click("read-personal-profile",true):return false
    var identity:=named_control("career-citizenships") as LineEdit
    if not await click("self-language-1" if reverse else "self-language-0",true):return false
    if not paired and not await click("self-language-2" if team in ["The Blue Bench","Margem de Lá","Mãos na Grade"] else "self-language-0" if reverse else "self-language-3" if team in ["Після дзвінка","Riga Blu"] else "self-language-2" if team in ["Üç Halat","Лиштва","Banco Otto"] else "self-language-1",true):return false
    if not check(identity.text=="" and named_control("career-ancestries").text=="" and
        named_control("career-languages").text==(one if paired else one+"; "+two),"A private field filled itself"):return false
    if not await capture_folio("09-languages.png",named_control("career-languages")):return false
    if not await click("career-identity-save",true) or not await click("profile-tab-1",true):return false
    if morocco:
        var city:="self-word-1" if team=="Le Carbone" else "self-word-2" if team=="Les Deux Plumes" else "self-word-3"
        if not await click(city,true) or not await click("self-word-0",true):return false
    elif brazil:
        var city:="self-word-1" if team=="Tipo Móvel" else "self-word-3" if team=="Mãos na Grade" else "self-word-2"
        if not await click(city,true) or not await click("self-word-0",true):return false
    elif carmel:
        var city:="self-word-5" if team=="Gate of Figs" else "self-word-6" if team=="The Blue Bench" else "self-word-0"
        if not await click(city,true) or not await click("self-word-1",true):return false
        for field in ["self-faith","self-practice","self-nation","self-ethnicity"]:
            if not check(named_control(field).text=="","Private profile was inherited"):return false
        var practice:=named_control("self-practice") as LineEdit
        practice.grab_focus()
        await type_query(root,"Friday evening")
        if not check(practice.text=="Friday evening","Personal practice entry lost"):return false
        if not await capture_folio("10-private.png",practice):return false
    elif not await click("self-word-0",true) or not await click("self-word-1",true):return false
    if not await click("self-commit",true):return false
    for i in 5:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-city-life",true):return false
    if brazil and OS.get_cmdline_user_args().has("--ground-print") and not await ground_print(team):return false
    if not await click("city-attend",true):return false
    if not await verify_local_source("esporteclubebahia.com.br" if team=="Mãos na Grade" else ""):return false
    var label:=named_control("city-context") as Label
    if team=="Mãos na Grade":
        var story:=named_control("city-story") as Label
        if not check(story!=null and source in story.text and source not in label.text,"Accessibility story presented as history"):return false
        source=choose("Bahia","Баии")
    var pick:=find_button("city-oral-CoEdited" if paired else "city-oral-Parallel",true)
    if not check(label!=null and source in label.text and pick!=null and
        find_button("city-oral-Shared",true)!=null and find_button("city-oral-Notebook",true)!=null and
        find_button("city-oral-CoEdited",true)!=null and (find_button("city-oral-Parallel",true)==null)==paired and
        named_control("city-proof-terms")!=null,"Missing moderator, source or wrong language gate"):return false
    if morocco:
        var note:=named_control("city-reference") as Label
        var rabat:=source=="2022"
        if not check(note!=null and ("03.07.2025" if rabat else "12.02.2024") in note.text and
            choose("Fictional interviews","Беседы вымышлены") in note.text and "17.12.2026" in note.tooltip_text and
            ("cafonline.com" if rabat else "10.4000/clo.10889") in note.tooltip_text,"Source mixed with testimony"):return false
        if not await capture_folio("12b-source.png",note):return false
        var motion:=InputEventMouseMotion.new()
        motion.position=note.get_global_rect().get_center()
        motion.global_position=motion.position
        root.push_input(motion,true)
        if not check(root.gui_get_hovered_control()==note and note.tooltip_text.replace("\n","")==note.accessibility_description.replace("\n",""),
            "Historical reference cannot be reached with the pointer"):return false
    if (carmel or morocco) and not paired and not check(pick.text_direction==Control.TEXT_DIRECTION_LTR and pick.text.begins_with(choose("Solo · ","Самому · ")+"\u2067"+one+"\u2069 + ") and pick.text.ends_with("−2"),"Reordered language or charge"):return false
    if rs and not check(named_control("city-visit-place").text==choose("the last stop kiosk","Киоск на конечной"),
        "Untranslated meeting place"):return false
    if not await capture_folio("12-table.png",pick) or not await click_button(pick):return false
    if not check(named_control("oral-desk-first")!=null and named_control("oral-desk-second")!=null and
        named_control("oral-latest")!=null and not find_button("city-stay",true),"Missing copy or duplicate shift"):return false
    var caption:String=named_control("oral-latest").text
    var first:String=named_control("oral-desk-first").text
    var second:String=named_control("oral-desk-second").text
    var languages:=one+" + "+two
    if carmel or morocco:
        languages="\u2067"+one+"\u2069 + "+(two if two in ["English","Français"] else "\u2067"+two+"\u2069")
        if not check("\u2067"+one+"\u2069" in first and (paired or languages in caption),"Language run leaked into time or fee"):return false
    if not check(one in first and two in second and "\n" in first and "\n" in second and
        languages in caption and ("5" if paired else "2") in find_button("oral-payment",true).text,
        "Original, translation or credit lost"):return false
    if not await capture_folio("13-copy.png",named_control("oral-desk-first")):return false
    if not await click("city-meeting",true) or not check(named_control("oral-entry")!=null and
        named_control("oral-entry").text in caption,"Meeting detached from interview"):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var fees:Array=after.Transactions.filter(func(t):return t.Category in ["Personal: Two-language proof sheets","Personal: Second interview copy"])
    if carmel:
        var card:Dictionary=c.Descriptions[0].Description
        if not check(card.Practice=="Friday evening" and card.Affiliation=="" and card.Nationality=="" and
            card.Politics==0 and not card.ShareCultures and not "Friday evening" in caption+first+second,
            "Private practice changed its audience or inferred a belief"):return false
    if not check(after.FormatVersion==(151 if morocco else 149 if brazil else 147 if carmel else 145 if italy else 143 if vatra else 142 if turna else 139 if island else 134) and c.Identity.Citizenships.is_empty() and c.Identity.Ancestries.is_empty() and
        c.Identity.Languages==([one] if paired else [one,two]) and c.Descriptions[0].Description.Cultures.size()==2 and
        c.OralHistory.size()==1 and c.OralHistory[0].Edition==(5 if paired else 2) and c.CityVisits.size()==1 and
        c.OralHistory[0].Visit==c.CityVisits[0].Receipt and fees.size()==1 and fees[0].Amount==(-5 if paired else -2) and
        fees[0].Id==c.OralHistory[0].Payment,"Inconsistent text, roles or payment"):return false
    if morocco:
        var attendance:=6 if team=="Le Carbone" else 5 if team=="Les Deux Plumes" else 4
        return await check_reading(after,caption,first,second,false,"Unskilled" if team=="Le Troisième Rang" else "Proof",attendance)
    if brazil:
        var attendance:=6 if team=="Tipo Móvel" else 4 if team=="Banco Comprido" else 5
        return await check_reading(after,caption,first,second,false,"Unskilled" if team=="Margem de Lá" else "Proof",attendance)
    return await check_reading(after,caption,first,second,false,"Unskilled" if team in ["Two Tables","Libro di Bordo","Riga Blu","The Blue Bench"] else "Beograd" if rs else "Proof")

func gate_collection(derby:bool)->bool:
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if not await click("readings-open",true):return false
    var extra:=2 if derby else 4
    if not check(named_control("collection-past")!=null and named_control("collection-terms")!=null and
        find_button("readings-Separate",true)!=null and (find_button("readings-Shared",true)==null)==derby,
        "Incorrect signatory options"):return false
    if not await capture_folio("06-letter.png",named_control("readings-open")):return false
    if not await click("readings-Separate" if derby else "readings-Shared",true):return false
    var booked:=await read_pointer_save()
    if not check(booked.FormatVersion==146 and booked.TwinEditions.size()==1 and booked.TwinEditions[0].Result==0 and
        booked.CommunityEvents.size()==2 and not booked.History.any(func(h):return h.Type=="GateCollectionReported"),
        "Payment gave parcels or receipt"):return false
    if not await click("campaign-advance-week",true):return false
    var delivered:=await read_pointer_save()
    if not check(delivered.TwinEditions[0].Result==1 and delivered.TwinEditions[0].Credit==int(not derby),
        "The exchange was not delivered"):return false
    if not await click("nav-world",true) or not await click("world-open-exchange",true):return false
    if not await click("collection-plan",true):return false
    for t in 6:await process_frame
    var pick:=named_control("community-programme-kind") as OptionButton
    var forecast:String=named_control("community-forecast").text
    if not check(pick.selected==1 and (await read_pointer_save()).CommunityEvents.size()==2,
        "Shortcut charged immediately or selected the wrong kind"):return false
    if not check("+"+str(extra) in forecast and choose("returned","с чтения") in forecast,
        "Missing signatory forecast "+forecast):return false
    if not await capture_folio("07-drive.png",named_control("community-reserve")):return false
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
    if not await click("campaign-save-command",true) or not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Missing collection on reload"):return false
    var copy:=await read_pointer_save()
    var reports:Array=copy.History.filter(func(h):return h.Type=="GateCollectionReported")
    var collections:Array=copy.CommunityEvents.filter(func(e):return e.Kind==1 and e.OrganizationId==copy.SelectedOrganizationId)
    if not check(reports.size()==1 and collections.size()==1 and collections[0].Outcome.Impact==18+extra and
        copy.TwinEditions==delivered.TwinEditions and reports[0].RelatedEntityIds.has(copy.TwinEditions[0].Receipt.Value),
        "Unexpected collection total or missing delivery"):return false
    if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
    var rows:=named_control("museum-list") as ItemList
    if not check(rows!=null and rows.item_count==2,"A gathering lost its souvenir"):return false
    for row in 2:
        rows.select(row)
        rows.item_selected.emit(row)
        for t in 4:await process_frame
        var stub:=named_control("museum-collection") as Label
        if stub==null:continue
        if not check("+"+str(extra) in stub.text,"Wrong total in the museum"):return false
        return await capture_folio("08-receipt.png",stub)
    return check(false,"No contribution in museum")

func train_together(baseline:Dictionary)->bool:
    if not await click("campaign-advance-day",true) or not await click("read-city-life",true):return false
    var notice:=named_control("city-drill-terms") as Label
    if not check(notice!=null and choose("instead of the reading","вместо чтения") in notice.text and
        "+2" in notice.text and choose("Use handout","Отдать листки") in find_button("city-attend",true).text,
        "Missing Thursday handout terms"):return false
    if not check(named_control("local-activity").get_meta("illustration","")=="world_ground_gate",
        "Unassigned pitch used an unrelated picture"):return false
    if not await capture_folio("13a-field.png",notice) or not await click("city-attend",true):return false
    if not check(choose("Practice","Тренировка") in named_control("oral-latest").text,"No dated handout receipt"):return false
    var trained:=await read_pointer_save()
    var c:Dictionary=trained.PersonalCareer
    if not check(trained.FormatVersion==148 and c.OralHistory==baseline.PersonalCareer.OralHistory and
        c.CityVisits.size()==2 and c.CityVisits[1].Participants.size()==2 and c.CityVisits[1].Activity==1 and
        c.Commitments[-1].Hours==2 and trained.History.filter(func(h):return h.Type=="LocalPrintProof").size()==1 and
        trained.Transactions.any(func(t):return t.Id==c.CityVisits[1].Payment and t.Amount<0 and t.Category=="Personal: City session"),
        "Teaching lost participants, cost or time"):return false
    if not await capture_folio("13b-receipt.png",named_control("oral-latest")):return false
    if not await click("campaign-career-mode",true) or not await click("nav-culture",true):return false
    if not await click("read-programme",true):return false
    if not check(choose("joint readings","совместных чтений") not in named_control("community-forecast").text,
        "One handout used twice"):return false
    var pick:=named_control("community-programme-kind") as OptionButton
    pick.select(2)
    pick.item_selected.emit(2)
    for t in 6:await process_frame
    var preview:String=named_control("community-forecast").text
    if not check(choose("Passing drill","Пасы") in preview and "+2" in preview and "3 / 4" in preview,
        "Wrong forecast "+preview):return false
    if not await capture_folio("14-programme.png",named_control("community-reserve")):return false
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    var events:Array=after.CommunityEvents.filter(func(e):return e.OrganizationId==baseline.SelectedOrganizationId)
    if not check(events.size()==1 and events[0].Cost==65 and events[0].Outcome.Impact==6 and events[0].Outcome.TournamentPlace==3 and
        after.History.filter(func(h):return h.Type=="LocalPrintProof").size()==2,"Cup result or handout use changed"):return false
    if not await click("campaign-load-command",true):return false
    var limit:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<limit:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Cup reload failed"):return false
    if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
    var line:=named_control("museum-passing") as Label
    if not check(line!=null and "3 / 4" in line.text and "+2" in line.text and
        named_control("museum-oral-2026-first")==null and named_control("museum-oral-2026-second")==null and
        not "Friday evening" in line.text,"Missing drill or private copy exposed"):return false
    return await capture_folio("15-museum.png",line)

func kit_exchange()->bool:
    for i in 5:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-city-life",true) or not await click("city-attend",true):return false
    var choice:=find_button("city-oral-BootSizes",true)
    if not check(choice!=null and find_button("city-oral-Notebook",true)!=null and
        find_button("city-oral-Shared",true)!=null,"Kit offer displaced a regular edition"):return false
    if not await capture_folio("09-offer.png",choice) or not await click_button(choice):return false
    var ordered:=await read_pointer_save()
    var sheet:Dictionary=ordered.PersonalCareer.OralHistory[0]
    if not check(ordered.FormatVersion==144 and sheet.Edition==8 and
        ordered.Transactions.any(func(t):return t.Id==sheet.Payment and t.Amount==-3 and t.Category=="Personal: Anonymous kit size sheets") and
        not ordered.History.any(func(h):return h.Type=="LocalPrintProof"),"Printing alone gave out boots"):return false
    if not await click("campaign-career-mode",true) or not await click("nav-culture",true):return false
    if not await click("read-programme",true):return false
    for kind in [1,2]:
        var pick:=named_control("community-programme-kind") as OptionButton
        pick.select(kind)
        pick.item_selected.emit(kind)
        for t in 6:await process_frame
        var forecast:String=named_control("community-forecast").text
        var label:=choose("Both sorters","обоих помощников") if kind==1 else choose("Boots for","Бутсы для")
        if not check(label in forecast and (kind==1 or ("+2" in forecast and "3 / 4" in forecast)),"Wrong kit projection "+forecast):return false
        if not await capture_folio("10-drive.png" if kind==1 else "11-cup.png",named_control("community-reserve")):return false
        if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
        var after:=await read_pointer_save()
        var events:Array=after.CommunityEvents.filter(func(e):return e.OrganizationId==ordered.SelectedOrganizationId and e.Kind==kind)
        if not check(after.History.filter(func(h):return h.Type=="LocalPrintProof").size()==kind and
            events.size()==1 and events[0].Cost==(60 if kind==1 else 65) and events[0].Outcome.Impact==(18 if kind==1 else 6)
            and (kind==1 or (events[0].Outcome.TournamentPlace==3 and events[0].Venue=="school five-a-side pitch")),"Wrong issue, debit or cup place"):return false
    if not await click("campaign-load-command",true):return false
    var limit:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<limit:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Kit loan reload failed"):return false
    if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
    var rows:=named_control("museum-list") as ItemList
    if not check(rows!=null and rows.item_count==2,"A gathering lost its souvenir"):return false
    var marks:=[]
    for row in 2:
        rows.select(row)
        rows.item_selected.emit(row)
        for tick in 5:await process_frame
        var kit:=named_control("museum-sizes")
        var cup:=named_control("museum-loan")
        if not check((kit==null)!=(cup==null) and named_control("museum-oral-2026-first")==null and
            named_control("museum-oral-2026-second")==null,"Missing credit or private testimony printed"):return false
        var name:="12-sizes" if kit!=null else "13-loan"
        if not check(not name in marks,"Duplicated boot receipt"):return false
        marks.append(name)
        if not await capture_folio(name+".png",kit if kit!=null else cup):return false
    return true

func start_captions(bus:Dictionary,bench:bool=false)->bool:
    for i in 5:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-city-life",true) or not await click("city-attend",true):return false
    var choice:=find_button("city-oral-BenchInvitation" if bench else "city-oral-DerbyCaptions",true)
    var terms:=named_control("city-print-terms") as Label
    if not check(choice!=null and ("4" if bench else "6") in choice.text and terms!=null and
        (choose("Iara and Gil","Иара и Гил") if bench else "Keras") in terms.text and
        find_button("city-oral-Shared",true)!=null and find_button("city-oral-Notebook",true)!=null,
        "Derby choice, fixture or alternative missing"):return false
    if not await capture_folio("12-table.png",choice) or not await click_button(choice):return false
    if not await capture_folio("13-copy.png",named_control("oral-derby")):return false
    var after:=await read_pointer_save()
    var leaf:Dictionary=after.PersonalCareer.OralHistory[0]
    var target:String=leaf.Derby.Value
    if bench:
        if not check(after.FormatVersion==150 and leaf.Edition==9 and
            after.Fixtures.any(func(f):return f.Id==target and f.Date=="2026-09-20") and
            after.Transactions.any(func(t):return t.Id==leaf.Payment and t.Amount==-4 and t.Category=="Personal: Two scarves invitation"),
            "Wrong invitation, fixture or payment"):return false
    elif not check(after.FormatVersion==141 and leaf.Edition==7 and after.MatchdayPlans.has(bus) and
        after.Fixtures.any(func(f):return f.Id==target and f.Date=="2026-11-21") and
        after.Transactions.any(func(t):return t.Id==leaf.Payment and t.Amount==-6 and t.Category=="Personal: Nicosia derby captions"),
        "Wrong derby date, edition, charge or lost trip"):return false
    if not await click("campaign-load-command",true):return false
    var limit:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<limit:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await click("read-city-life",true):return false
    var link:=find_button("oral-derby",true)
    if not check(link!=null and link.get_meta("fixture_id","")==target,"Wrong diary link"):return false
    if not await click_button(link) or not await click("match-programme",true):return false
    var box:=named_control("programme-bench" if bench else "programme-signatures")
    if not check(box!=null and named_control("derby-first")==null and named_control("derby-second")==null,
        "Payment exposed an unsigned caption"):return false
    return await capture_folio("14-planning.png",box)

func check_channel_print(lough:bool,private_only:bool,rotation:bool=false)->bool:
    for i in 5:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-city-life",true) or not await click("city-attend",true):return false
    var which:="RotationCard" if rotation else "Notebook" if private_only else "SeparateSlips" if lough else "ParcelList"
    var pick:=find_button("city-oral-"+which,true)
    if not await verify_local_source("belfastceltic.org" if lough else ""):return false
    var context:=named_control("city-context") as Label
    var terms:=named_control("city-print-terms") as Label
    if not check(pick!=null and context!=null and ("2016" if rotation else "1949" if lough else "1872") in context.text and
        find_button("city-oral-Notebook",true)!=null and (find_button("city-oral-Shared",true)==null)==private_only and
        find_button("city-oral-Parallel",true)==null and (terms==null)==private_only and
        (private_only or ("21" if rotation else "42" if lough else "14") in terms.text),"Missing table choices or mixed cities"):return false
    if not await capture_folio("12-table.png",pick) or not await click("city-oral-"+which,true):return false
    if not check(named_control("oral-latest")!=null and named_control("oral-desk-first")!=null and
        (named_control("oral-desk-second")==null)==private_only and not find_button("city-stay",true),"Wrong city copy"):return false
    var caption:String=named_control("oral-latest").text
    var first:String=named_control("oral-desk-first").text
    var second:String="" if private_only else named_control("oral-desk-second").text
    if not await capture_folio("13-copy.png",named_control("oral-desk-first")):return false
    if not await click("city-meeting",true) or not check(named_control("oral-entry")!=null and
        named_control("oral-entry").text in caption,"Meeting detached from interview"):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var charges:Array=after.Transactions.filter(func(t):return t.Category in ["Personal: Two copies of the team rotation","Personal: Shopping list print","Personal: Separate reading slips","Personal: Second interview copy"])
    if not check(after.CurrentDate=="2026-07-15" and c.OralHistory.size()==1 and
        c.OralHistory[0].Edition==(6 if rotation else 0 if private_only else 4 if lough else 3) and c.CityVisits.size()==1 and
        c.OralHistory[0].Visit==c.CityVisits[0].Receipt and charges.size()==int(not private_only) and
        (private_only or (after.FormatVersion==(140 if rotation else 133) and charges[0].Amount==(-7 if rotation else -6 if lough else -3) and charges[0].Id==c.OralHistory[0].Payment)) and
        after.History.filter(func(h):return h.Type=="OralHistoryProof").size()==1,"Bad attribution, price or version"):return false
    return await check_reading(after,caption,first,second,private_only,which)

func check_transcript(biscay:bool)->bool:
    for i in 5:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-city-life",true) or not await click("city-attend",true):return false
    var lang:="Euskara" if biscay else "Català"
    if not await verify_local_source("athletic-club.eus" if biscay else "penyes.fcbarcelona.com",biscay):return false
    var reference:="1976" if biscay else "1919"
    var decision:=find_button("city-oral-Parallel",true)
    if not check(named_control("city-context")!=null and reference in named_control("city-context").text and
        decision!=null and lang in decision.text and find_button("city-oral-Notebook",true)!=null and
        find_button("city-oral-Shared",true)!=null,"Missing workshop alternatives or context"):return false
    var face:TextureRect
    for img in named_control("city-speaker").get_parent().get_parent().find_children("*","TextureRect",true,false):
        if img.has_meta("portrait_id"):face=img
    if not check(face!=null and face.texture!=null and face.is_visible_in_tree(),"Missing Ibai host"):return false
    var slot:=507 if biscay else 501
    var key:=str(face.get_meta("portrait_id")).right(12).hex_to_int()
    if not check(key in [slot*100,slot*100+1] and face.get_meta("portrait_cell",0)==420+(slot-501)*4+key%100,
        "Wrong person at the Ibai table"):return false
    if not await capture_folio("12-table.png",decision) or not await click("city-oral-Parallel",true):return false
    if not check(named_control("oral-latest")!=null and named_control("oral-desk-second")!=null and
        not find_button("city-stay",true),"Transcript missing or another shift offered"):return false
    var first:String=named_control("oral-desk-first").text
    var second:String=named_control("oral-desk-second").text
    if not check(lang in first and lang in second and "\n" in first and "\n" in second and first!=second and
        "2" in find_button("oral-payment",true).text,"Original, translation or price lost"):return false
    var caption:String=named_control("oral-latest").text
    if not await capture_folio("13-copy.png",named_control("oral-desk-first")):return false
    if not await click("city-meeting",true) or not check(named_control("oral-entry")!=null and
        named_control("oral-entry").text in caption,"Meeting detached from transcription"):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var charges:Array=after.Transactions.filter(func(t):return t.Category=="Personal: Second interview copy")
    if not check(after.FormatVersion==132 and after.CurrentDate=="2026-07-15" and
        c.OralHistory.size()==1 and c.OralHistory[0].Edition==2 and c.CityVisits.size()==1 and
        c.OralHistory[0].Visit==c.CityVisits[0].Receipt and charges.size()==1 and
        charges[0].Amount==-2 and charges[0].Id==c.OralHistory[0].Payment and
        after.History.filter(func(h):return h.Type=="CityInvitationAccepted").size()==1 and
        after.History.filter(func(h):return h.Type=="OralHistoryProof").size()==1,"Bad transcript or payment"):return false
    return await check_reading(after,caption,first,second,false)

func check_interview(private_only:bool)->bool:
    for i in 5:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-personal-profile",true) or not await click("profile-tab-1",true):return false
    if not await click("self-word-4",true) or not await click("self-word-6",true):return false
    var names=[choose("Yugoslav","Югославская"),choose("Mostar","Мостар")]
    if not check(named_control("self-culture").text=="; ".join(names),"Local words lost"):return false
    if not await capture("09-words.png") or not await click("self-commit",true):return false
    if not await click("profile-tab-2",true):return false
    if not check(names[0] not in named_control("self-preview").text,"Private word in public profile"):return false
    if not await click("read-city-life",true) or not await click("city-attend",true):return false
    var edition:="Notebook" if private_only else "Shared"
    if not await verify_local_source("fkvelez.ba"):return false
    if not check(named_control("city-context")!=null and "1922" in named_control("city-context").text and
        find_button("city-oral-Shared",true)!=null and find_button("city-oral-Notebook",true)!=null,
        "Expected two interviews and a local note"):return false
    var speaker:=named_control("city-speaker")
    var imprint:TextureRect
    for img in speaker.get_parent().get_parent().find_children("*","TextureRect",true,false):
        if img.has_meta("portrait_id"):imprint=img
    if not check(imprint!=null and imprint.is_visible_in_tree() and imprint.texture!=null,"Missing host"):return false
    var identity:=str(imprint.get_meta("portrait_id","")).right(12).hex_to_int()
    var slot:=402 if private_only else 401
    if not check(identity in [slot*100,slot*100+1] and
        (not imprint.has_meta("portrait_cell") or imprint.get_meta("portrait_cell")==364+(slot-401)*4+identity%100),
        "Wrong person or illustration at the print table"):return false
    if not await capture("10-print.png") or not await click("city-oral-"+edition,true):return false
    if not check(not find_button("city-oral-Shared",true) and named_control("oral-latest")!=null,
        "Extra copy available or notebook missing"):return false
    var caption:String=named_control("oral-latest").text
    var first:String=named_control("oral-desk-first").text
    var second:String="" if private_only else named_control("oral-desk-second").text
    if not check(private_only==(named_control("oral-desk-second")==null) and first.length()>50 and
        (private_only or second!=first and second.length()>50),"Missing or unauthorized voice"):return false
    if not await capture("11-copy.png") or not await click("city-meeting",true):return false
    if not check(named_control("oral-entry")!=null and named_control("oral-entry").text in caption,
        "Missing meeting link"):return false
    if not await capture("12-diary.png"):return false
    var after:=await read_pointer_save()
    var c:Dictionary=after.PersonalCareer
    var charges:Array=after.Transactions.filter(func(t):return t.Category=="Personal: Second interview copy")
    var units:=0 if private_only else 1
    if not check(after.FormatVersion==124 and after.CurrentDate=="2026-07-15" and
        c.OralHistory.size()==1 and c.OralHistory[0].Edition==units and c.CityVisits.size()==1 and
        c.OralHistory[0].Visit==c.CityVisits[0].Receipt and charges.size()==units and
        (private_only or charges[0].Amount==-4 and charges[0].Id==c.OralHistory[0].Payment) and
        c.Descriptions[0].Description.Cultures==names and not c.Descriptions[0].Description.ShareCultures and
        after.History.filter(func(h):return h.Type=="CityInvitationAccepted").size()==1 and
        after.History.filter(func(h):return h.Type=="OralHistoryProof").size()==1,"Invalid proof or fee"):return false
    return await check_reading(after,caption,first,second,private_only)

func check_reading(after:Dictionary,caption:String,first:String,second:String,private_only:bool,edition:String="",expected_people:int=4)->bool:
    var c:Dictionary=after.PersonalCareer
    var units:=0 if private_only else 1
    if not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Interview load failed"):return false
    if not await click("read-city-life",true):return false
    if not check(named_control("oral-latest").text==caption and not find_button("city-stay",true),"Interview lost or duplicated"):return false
    if not private_only and not await click("oral-payment",true):return false
    if not await capture("13-reopened.png"):return false
    var reread:=await read_pointer_save()
    if not check(reread.PersonalCareer==c and reread.Transactions==after.Transactions and reread.History==after.History,
        "Journal or transactions lost in recovery"):return false
    if OS.get_cmdline_user_args().has("--drill"):return await train_together(after)
    if not await click("campaign-career-mode",true) or not await click("nav-culture",true):return false
    if not await click("read-programme",true):return false
    var rotation:=edition=="RotationCard"
    var drive:=edition=="ParcelList"
    var slips:=edition=="SeparateSlips"
    var proof:=edition in ["Beograd","Proof","Unskilled"]
    var participants:=3 if edition=="Beograd" else expected_people
    var varzea:bool=after.get("CircuitOrigin")!=null and after.CircuitOrigin.Key=="terrace-varzea"
    if varzea:
        var conflict:=named_control("community-date-note") as Label
        var suggestion:=find_button("community-other-date",true)
        if not check(conflict!=null and choose("fixture","играет клуб") in conflict.text and suggestion!=null and
            "20" in suggestion.text and find_button("community-reserve",true).disabled,"Missing 19 July conflict or 20 July suggestion"):return false
        if not await capture_folio("13b-alternative.png",suggestion) or not await click_button(suggestion):return false
        if not check(not suggestion.visible and not conflict.visible and not find_button("community-reserve",true).disabled,
            "Replacement date did not refresh the estimate"):return false
        var quoted:=await read_pointer_save()
        if not check(quoted.Transactions==after.Transactions and quoted.get("CommunityEvents",[])==after.get("CommunityEvents",[]),
            "A date preview booked an event or drew money"):return false
    var projection:String=named_control("community-forecast").text
    var marker:=choose("joint readings","совместных чтений")
    if drive or rotation:
        if not check(marker not in projection and choose("Extra parcels","Дополнительные наборы") not in projection,"List credited to readings"):return false
        var activity:=named_control("community-programme-kind") as OptionButton
        var kind:=2 if rotation else 1
        if not check(activity!=null and activity.item_count>kind,"Missing activity selector"):return false
        activity.select(kind)
        activity.item_selected.emit(kind)
        for t in 5:await process_frame
        projection=named_control("community-forecast").text
        marker=choose("Extra parcels","Дополнительные наборы")
        if rotation:
            marker=choose("Includes the rotation","Включён план замен")
            if not check("+3" in projection and "2 / 4" in projection,"Missing effect on team result"):return false
    if slips:marker=choose("Individual readings","Отдельные чтения")
    if not check((marker in projection)!=private_only,
        "Private notes entered forecast or shared copy lost"):return false
    if not await capture_folio("14-programme.png",named_control("community-reserve")):return false
    if not await click("community-reserve",true) or not await click("campaign-advance-week",true):return false
    var event_save:=await read_pointer_save()
    var events:Array=event_save.CommunityEvents.filter(func(e):return e.OrganizationId==after.SelectedOrganizationId)
    if not check(event_save.History.filter(func(h):return h.Type=="LocalPrintProof").size()==int(drive or rotation or slips or proof) and
        events.size()==1 and (not varzea or events[0].EventDate=="2026-07-20") and events[0].Cost==(65 if rotation else 60 if drive else 35) and
        (not rotation or (events[0].Kind==2 and events[0].Outcome.TournamentPlace==2)) and
        events[0].Outcome.Impact==(9 if rotation else 22 if drive else participants+(0 if edition=="Unskilled" else 2)+units*2) and
        events[0].Outcome.Participants.size()==participants and event_save.PersonalCareer.OralHistory==c.OralHistory,
        "Joint reading failed or extra impact on private print"):return false
    if not await click("nav-museum",true) or not await click("museum-tab-register",true):return false
    if not check((named_control("museum-list") as ItemList).item_count==1 and
        (named_control("museum-rotation")!=null)==rotation and
        (named_control("museum-parcel-list")!=null)==drive and
        (named_control("museum-oral-2026-first")==null)==(private_only or drive or rotation) and
        (named_control("museum-oral-2026-second")==null)==(private_only or drive or rotation),
        "Missing programme, wrong public consent or duplicate"):return false
    if not private_only and not drive and not rotation and not check(named_control("museum-oral-2026-first").text==first and
        named_control("museum-oral-2026-second").text==second,"Witnesses changed at the museum"):return false
    return await capture_folio("15-museum.png",named_control("museum-souvenir-accession"))

func check_minutes(loaded:Dictionary,lower:bool)->bool:
    var owner:String=loaded.SelectedOrganizationId
    if not check(loaded.StandMinutes.size()==12 and loaded.StandMinutes.all(func(e):return e.Motion==0),"Missing opening minutes"):return false
    if not await click("front-compact",true):return false
    for tick in 9:await process_frame
    if not await capture("06-minutes.png"):return false
    var folder:=named_control("stand-testimonies") as FoldableContainer
    var status:=named_control("stand-current") as Label
    if not check(folder!=null and status!=null and "2020" in status.text,"No dated opening status"):return false
    folder.folded=false
    for tick in 5:await process_frame
    var first:=named_control("stand-voice-0") as Label
    var second:=named_control("stand-voice-2") as Label
    if not check(first!=null and second!=null and "2020" in first.text and
        (choose("stitched","шитое") if lower else choose("train","поезде")) in second.text and
        choose("Fictional accounts","Вымышленные свидетельства") in named_control("stand-limits").text,
        "Founding testimony or uncertainty missing"):return false
    if not await capture_folio("06a-voices.png",first):return false
    folder.folded=true
    for tick in 4:await process_frame
    for i in 2:
        if not await click("stand-book",true):return false
        if not check(named_control("stand-booked")!=null,"Missing paid date"):return false
        if i==0 and not await capture("07-evening.png"):return false
        for week in 3:
            if not await click("campaign-advance-week",true):return false
            for tick in 8:await process_frame
            if week<2 and not check(named_control("stand-call")==null,"Too early to return"):return false
        if not check(named_control("stand-window")!=null,"Missing review window"):return false
        if i==0 and not await capture("08-vote.png"):return false
        if not await click("stand-call",true):return false
        if not await capture("09-decision.png" if i==0 else "10-second.png"):return false
        var record:=await read_pointer_save()
        var minutes:Array=record.StandMinutes.filter(func(m):return m.Group.Value==owner)
        var paid:Array=record.Transactions.filter(func(t):return t.Source==owner and t.Category=="Community event")
        if not check(paid.size()==i+1 and paid.all(func(t):return t.Amount==-35) and minutes.size()==i+2 and
            minutes[-1].Motion==2 and minutes[-1].Result==(1 if lower else 3 if i==0 else 0) and
            minutes[-1].For==(1 if lower else 2+i) and minutes[-1].Against==(2 if lower else 1),"Wrong debit, ruling or participants"):return false
    if not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for tick in 8:await process_frame
    var result:=named_control("stand-verdict") as Label
    if not check(result!=null and result.is_visible_in_tree() and result.text.contains(
        choose("Stand boycott","Бойкот трибуны") if lower else choose("Back in the stand","Группа на трибуне")),"Reload did not preserve the decision"):return false
    var current:=named_control("stand-current") as Label
    if not check(current!=null and ("2020" if lower else "2026") in current.text and
        (choose("last 365 days 4","за год 4") in current.text),"Lost participation, dissent or continuity date"):return false
    if not await capture("11-checked.png"):return false
    if not await click("first-compact",true):return false
    for tick in 7:await process_frame
    return await capture("12-opening.png")

func check_letters(start:Dictionary,local:bool)->bool:
    var owner:String=start.SelectedOrganizationId
    if not await click("front-compact",true):return false
    for tick in 9:await process_frame
    if not check(named_control("archive-desk")!=null and named_control("desk-post")==null,"No desk or free copy"):return false
    if not await capture_folio("06-letter.png",named_control("archive-desk")):return false
    for copy in 2:
        if not await click("stand-book",true):return false
        if not check(named_control("desk-post")==null,"Unfinished event was circulated"):return false
        for week in 3:
            if not await click("campaign-advance-week",true):return false
            for tick in 9:await process_frame
        if not await click("desk-post",true):return false
        var sent:=await read_pointer_save()
        if not check(sent.FormatVersion==121 and sent.ArchiveLetters.size()==copy+1 and
            sent.Characters.filter(func(c):return c.Locality=="Berlin").size()==(1 if copy==0 else 3) and
            sent.Transactions.filter(func(t):return t.Source==owner and t.Category=="Community event" and t.Amount==-35).size()==copy+1,
            "Unexpected readership, format or local charge"):return false
        if not await click("stand-keep",true):return false
        if not await capture_folio("07-first.png" if copy==0 else "08-election.png",named_control("archive-desk")):return false
    if not await click("desk-SelfGoverning" if local else "desk-Supervised",true):return false
    var vote:=await read_pointer_save()
    var branches:Array=vote.RegionalBranches.filter(func(b):return b.SiteId=="novopolotsk-berlin")
    if not check(branches.size()==1 and branches[0].Autonomy==int(local),"Missing branch or wrong authority"):return false
    var id:String=branches[0].BranchOrganizationId
    var members:Array=vote.Organizations.filter(func(o):return o.Id==id)
    if not check(members.size()==1 and members[0].Members.size()==3 and members[0].Cash==0 and
        members[0].Locality=="Berlin","Unexpected local enrollment or free money"):return false
    if not await click("desk-grant",true) or not await click("desk-switch",true):return false
    for tick in 8:await process_frame
    var illustrated:=not OS.get_cmdline_user_args().has("--without-local-kit")
    var crew:={}
    for face in current_scene.find_children("*","TextureRect",true,false):
        var person:=str(face.get_meta("portrait_id",""))
        if not face.is_visible_in_tree() or not person.begins_with("7a180000-0000-0121-"):continue
        var number:=360+int(person.right(1))
        if illustrated:
            if not check(face.get_meta("portrait_kind","")=="illustration" and face.get_meta("portrait_cell",0)==number and
                face.accessibility_name.contains("P-"+str(number)),"Reader credit missing for "+person+" at "+str(face.get_path())):return false
        elif not check(not face.has_meta("portrait_cell"),"Missing artwork received a false credit"):return false
        var texture_hash:=hash(face.texture.get_image().get_data())
        if not check(not crew.has(number) or crew[number]==texture_hash,"Inconsistent reader across the council"):return false
        crew[number]=texture_hash
    if not check(crew.size()==3 and crew.values()[0]!=crew.values()[1] and crew.values()[1]!=crew.values()[2] and
        crew.values()[0]!=crew.values()[2],"Missing or repeated readers"):return false
    if not await capture_folio("09-room.png",named_control("archive-desk")):return false
    if not await click("desk-book",true):return false
    var order:=await read_pointer_save()
    if not check(order.SelectedOrganizationId==id and named_control("desk-pending")!=null and
        order.Transactions.filter(func(t):return t.Source==id and t.Category=="Community event" and t.Amount==-35).size()==1,
        "Expected local budget and one payment"):return false
    for week in 2:
        if not await click("campaign-advance-week",true):return false
        for tick in 9:await process_frame
    if not await click("desk-post",true) or not await click("desk-switch",true):return false
    for tick in 8:await process_frame
    if not await capture_folio("10-return.png",named_control("archive-desk")):return false
    var result:=await read_pointer_save()
    if not check(result.ArchiveLetters.size()==3 and result.ArchiveLetters[2].Edition==2 and
        result.History.filter(func(r):return r.Type=="BerezinaArchiveLetter").size()==3 and
        result.StandMinutes.filter(func(m):return m.Group.Value==owner).all(func(m):return m.Result==2),
        "The archive forced a return or lost an edition"):return false
    if not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for tick in 8:await process_frame
    if not await click("archive-edition-Reply",true):return false
    for tick in 7:await process_frame
    var detail:=named_control("archive-selected-detail") as Label
    if not check(detail!=null and choose("Berlin programme","берлинскую программку") in detail.text,"Reply missing"):return false
    var loaded:=await read_pointer_save()
    if not check(loaded.ArchiveLetters==result.ArchiveLetters and loaded.Transactions==result.Transactions and
        loaded.RegionalBranches==result.RegionalBranches,"Correspondence or budget changed on reload"):return false
    return await capture("11-file.png")

func check_imprint(start:Dictionary,lower:bool)->bool:
    if not await click("front-compact",true):return false
    for tick in 9:await process_frame
    if not editorial_sources("2021","1995","PEN Belarus"):return false
    if not check(named_control("imprint-desk")==null,"An annual copy existed before any meeting"):return false
    if not await click("stand-book",true):return false
    if not check(named_control("imprint-desk")==null,"An unfinished meeting could grant an edition"):return false
    if not await click("campaign-advance-week",true):return false
    for tick in 9:await process_frame
    var vote:=named_control("imprint-desk")
    if not check(vote!=null,"Missing issue selection"):return false
    if not await capture_folio("06-panel.png",vote):return false
    var before:=await read_pointer_save()
    var rejected:="Artwork" if lower else "Country"
    var accepted:="Country" if lower else "Artwork"
    if not await click("imprint-vote-"+rejected,true):return false
    var split:=await read_pointer_save()
    if not check(split.FormatVersion==122 and split.Imprints.size()==1 and split.Imprints[0].Support==2 and
        split.Imprints[0].Required==3 and split.Transactions==before.Transactions and
        named_control("imprint-vote-"+rejected)==null,"Rejection spent money or allowed a repeat"):return false
    if not await capture_folio("07-refused.png",named_control("imprint-desk")):return false
    if not await click("imprint-vote-"+accepted,true):return false
    var paid:=await read_pointer_save()
    var entries:Array=paid.Transactions.filter(func(t):return t.Category=="Yearbook printing")
    if not check(paid.Imprints.size()==2 and paid.Imprints[1].Support==4 and entries.size()==1 and
        entries[0].Amount==-12 and entries[0].Source==start.SelectedOrganizationId and
        paid.Imprints[1].Payment==entries[0].Id and paid.StandMinutes==before.StandMinutes and
        named_control("imprint-vote-Type")==null,"Annual edition, mandate or payment mismatch"):return false
    if not await click("imprint-book",true):return false
    for tick in 8:await process_frame
    var expected:="symbol/by-state-2026" if lower else "symbol/by-heritage-01"
    if not check(named_control("symbol-yearbook-cover").get_meta("plate")==expected and
        (choose("Published in Belarus","Страна издания") if lower else "1991") in named_control("imprint-caption").text,
        "Cover lost contextual identification"):return false
    if not imprint_totals():return false
    if not await capture("08-edition.png") or not await click("imprint-receipt",true):return false
    for tick in 10:await process_frame
    var title:=named_control("cashbook-receipt-title") as Label
    if not check(title!=null and title.is_visible_in_tree() and choose("Group yearbook","Ежегодник группы") in title.text,
        "Ledger opened a different transaction"):return false
    if not await capture("09-receipt.png") or not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await click("nav-records",true) or not await click("read-honours",true):return false
    for tick in 8:await process_frame
    if not check(named_control("symbol-yearbook-cover").get_meta("plate")==expected,"Cover lost after reload"):return false
    if not imprint_totals():return false
    if not await click("imprint-authority",true):return false
    for tick in 6:await process_frame
    var receipt:=named_control("archive-selected-detail") as Label
    if not check(receipt!=null and choose("printed","напечатано") in receipt.text,"Missing decision record"):return false
    var restored:=await read_pointer_save()
    if not check(restored.Imprints==paid.Imprints and restored.Transactions==paid.Transactions,"Changed votes or payment"):return false
    return await capture("10-proof.png")

func imprint_totals()->bool:
    var count:=named_control("yearbook-publications")
    var place:=named_control("yearbook-country")
    var spend:=named_control("yearbook-expenses")
    return check(count!=null and count.get_child(1).text=="1" and place!=null and
        place.get_child(0).text==choose("Belarus","Беларусь") and spend!=null and
        spend.get_child(1).text=="−47","Printed issue missing from the annual totals or incorrect country")


func editorial_sources(place:String,year:String,publisher:String)->bool:
    var note:=named_control("editorial-history") as Label
    var names:=named_control("editorial-fiction") as Label
    return check(note!=null and names!=null and place in note.text and year in note.text and
        publisher in note.tooltip_text and note.get_line_count()<=3 and
        choose("Fictional group","Вымышленная группа") in names.text,
        "Missing or misattributed historical source")

func check_hamburg(start:Dictionary,edition:String)->bool:
    var g:String=start.SelectedOrganizationId
    var fee:=48 if edition=="Hall" else 18 if edition=="Appeal" else 4
    var following:=23 if edition=="Hall" else 35
    var volunteers:=2 if edition=="BackPage" else 5
    var veto:="Hall" if edition=="BackPage" else "BackPage"
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for tick in 8:await process_frame
    if not check(named_control("press-heading")!=null and named_control("imprint-desk")==null,
        "An issue existed before the first community project"):return false
    if not editorial_sources(choose("St. Pauli","Санкт-Паули"),"2025","Bundesliga"):return false
    if not await capture_folio("06-statements.png",named_control("stand-minutes")):return false
    if not await click("press-book",true) or not await click("campaign-advance-week",true):return false
    for tick in 9:await process_frame
    if not check(named_control("imprint-vote-Country")==null and named_control("imprint-vote-Type")!=null,
        "Wrong ballot for this club"):return false
    var line:=named_control("press-forecast") as Label
    if not check(line!=null and line.size.x>=240 and line.get_line_count()<=2 and line.size.y<80,
        "The attendance forecast wrapped to a column"):return false
    if not await capture_folio("07-ballot.png",named_control("stand-minutes")):return false
    var last:=named_control("imprint-vote-Appeal") as Button
    var scroll:=last.get_parent() if last!=null else null
    while scroll!=null and not scroll is ScrollContainer:
        scroll=scroll.get_parent()
    if not check(scroll!=null and (scroll as ScrollContainer).get_global_rect().encloses(last.get_global_rect()),
        "Last option not visible in ballot"):return false
    if edition=="BackPage":
        var roll:=named_control("assembly-participants") as FoldableContainer
        if not check(roll!=null and choose("policy set by the leader","политику определяет руководитель") in roll.title and
            named_control("council-position-members")==null,"Policy seats confused with editorial consent"):return false
    var before:=await read_pointer_save()
    if not await click("imprint-vote-"+veto,true):return false
    var split:=await read_pointer_save()
    if not check(split.FormatVersion==123 and split.Imprints.size()==1 and split.Imprints[0].Support<split.Imprints[0].Required
        and before.Transactions==split.Transactions and named_control("imprint-vote-"+veto)==null,
        "A declined option changed the accounts or could be repeated"):return false
    if not await click("imprint-vote-"+edition,true):return false
    if not await click("campaign-advance-day",true):return false
    for tick in 9:await process_frame
    var quote:=named_control("press-book") as Button
    var preview:=named_control("press-forecast") as Label
    if not check(quote!=null and preview!=null and preview.size.x>=240 and preview.get_line_count()<=2 and ("−"+str(following)) in quote.text and
        (choose("Expected ","Ждём ")+str(volunteers)) in preview.text and named_control("press-effect")!=null,
        "Missing terms or forecast"):return false
    if not await capture_folio("08-contract.png",named_control("stand-minutes")):return false
    if not await click("press-book",true) or not await click("campaign-advance-week",true):return false
    for tick in 8:await process_frame
    var done:=await read_pointer_save()
    var copies:Array=done.Transactions.filter(func(t):return t.Category=="Yearbook printing" and t.Source==g)
    var events:Array=done.CommunityEvents.filter(func(e):return e.OrganizationId==g)
    if not check(copies.size()==1 and copies[0].Amount==-fee and done.Imprints.size()==2 and
        done.Imprints[1].Payment==copies[0].Id and events.size()==2 and events[0].Cost==35 and
        events[1].Cost==following and events[1].Outcome.Participants.size()==volunteers and
        (edition!="Appeal" or events[1].Outcome.Impact==events[0].Outcome.Impact+2),
        "The approved issue did not change actual costs, attendance or interviews"):return false
    if not await click("campaign-load-command",true):return false
    var until:=Time.get_ticks_msec()+20000
    while Time.get_ticks_msec()<until:
        if named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."):break
        await process_frame
    if not check(named_control("campaign-status").text==choose("Campaign loaded.","Кампания загружена."),"Load failed"):return false
    if not await click("nav-records",true) or not await click("read-honours",true):return false
    for tick in 8:await process_frame
    var caption:=named_control("imprint-caption") as Label
    var phrase:=choose("hall","зал") if edition=="Hall" else choose("ticket","билет") if edition=="Appeal" else choose("ad","Реклама")
    if not check(caption!=null and phrase in caption.text and named_control("yearbook-publications").get_child(1).text=="1" and
        named_control("yearbook-expenses").get_child(1).text=="−"+str(35+fee+following),
        "Wrong loaded edition or incorrect annual spend"):return false
    if not await capture("09-edition.png") or not await click("imprint-receipt",true):return false
    for tick in 8:await process_frame
    var receipt:=named_control("cashbook-receipt-title") as Label
    if not check(receipt!=null and receipt.is_visible_in_tree() and choose("Group yearbook","Ежегодник группы") in receipt.text,
        "Receipt does not point back to this issue"):return false
    var after:=await read_pointer_save()
    if not check(after.Transactions==done.Transactions and after.Imprints==done.Imprints and
        after.CommunityEvents==done.CommunityEvents,"Decision or actual participants changed on load"):return false
    return await capture("10-receipt.png")

func ibai_workshop(biscay:bool)->bool:
    var official:=named_control("atlas-official") as TextureRect
    var flag:=named_control("atlas-region") as TextureRect
    var expected:="symbol/es-ikurrina" if biscay else "symbol/es-senyera"
    var motif:="symbol/es-ends" if biscay else "symbol/es-carnet"
    if not check(official!=null and flag!=null and official.get_meta("plate")=="symbol/es-state-2026" and
        flag.get_meta("plate")==expected and official.texture!=null and flag.texture!=null,"Missing state or regional print"):return false
    var img:=flag.texture.get_image()
    var w:=img.get_width()
    var h:=img.get_height()
    if biscay:
        if not check(h==30 and img.get_pixel(0,0).g>0.4 and img.get_pixel(w/2,h/2).b>0.95 and
            img.get_pixel(w/4,0).r>0.6,"Lost saltire or centre"):return false
    else:
        var bars:=0
        for y in h:
            if img.get_pixel(0,y).g<0.3 and (not y or img.get_pixel(0,y-1).g>=0.3):bars+=1
        if not check(bars==4 and h==36,"Senyera bar count"):return false
    var plot:=named_control("country-route-plot")
    var find:=named_control("atlas-find") as LineEdit
    find.grab_focus()
    find.edit()
    await process_frame
    await type_query(root,choose("Girona","Жирона") if biscay else choose("Eibar","Эйбар"))
    await key_in(root,KEY_ENTER)
    for tick in 6:await process_frame
    var swapped:=named_control("atlas-region")
    if not check((choose("Girona","Жирона") if biscay else choose("Eibar","Эйбар")) in named_control("country-route-caption").text,
        "Second city search did not submit"):return false
    if not check(plot==named_control("country-route-plot") and swapped!=null and
        swapped.get_meta("plate")==("symbol/es-senyera" if biscay else "symbol/es-ikurrina") and
        current_scene.find_children("atlas-issuers","Control",true,false).size()==1 and
        named_control("atlas-official").get_meta("plate")=="symbol/es-state-2026",
        "Region did not follow the newly selected city"):return false
    if not await capture("06b-crossing.png"):return false
    if not await click("nav-culture",true):return false
    var marks:=named_control("design-motif") as OptionButton
    if not check(marks.item_count==1 and marks.get_item_metadata(0)==motif and marks.is_visible_in_tree(),"Wrong local motif"):return false
    var label:=named_control("design-name-input") as LineEdit
    label.text="Grada"
    label.text_changed.emit(label.text)
    if not await click("design-motif-add",true) or not await capture("06a-sheet.png"):return false
    if not await click("design-save",true):return false
    var draft:=await read_pointer_save()
    return check(draft.StandDesigns.size()==1 and draft.StandDesigns[0].Revisions[0].Layers[0].StencilId==motif,
        "Expected local artwork only")

func ibai_choice(key:String,index:int)->bool:
    var pick:=named_control(key) as OptionButton
    if not check(pick!=null and pick.is_visible_in_tree() and index<pick.item_count and not pick.disabled,"Choice unavailable "+key):return false
    pick.select(index)
    pick.item_selected.emit(index)
    for i in 6:await process_frame
    return check((named_control(key) as OptionButton).selected==index,"Lost selection "+key)

func ibai_books(biscay:bool)->bool:
    if not await click("read-personal-profile",true):return false
    var sign:=named_control("citizenship-official") as TextureRect
    var identity:=named_control("career-citizenships") as LineEdit
    if not check(identity.text=="" and sign!=null and not sign.is_visible_in_tree(),"Automatic citizenship"):return false
    if not await click("self-language-1" if biscay else "self-language-0",true) or not await click("self-language-2",true):return false
    if not check(identity.text=="" and not sign.is_visible_in_tree(),"Language set citizenship"):return false
    if not await capture_folio("09-languages.png",named_control("career-languages")):return false
    if not await click("career-identity-save",true) or not await click("profile-tab-1",true):return false
    if not await click("self-word-0",true) or not await click("self-word-1",true):return false
    if not await click("self-commit",true) or not await click("profile-tab-2",true):return false
    if not await ibai_choice("self-topic",4) or not await ibai_choice("self-view",4 if biscay else 0):return false
    if not await click("self-confirm-view",true) or not await click("profile-tab-3",true):return false
    for i in 3:
        if not check(named_control("symbol-sample-"+str(i)).get_meta("plate")=="symbol/es-"+["state-2026","senyera","ikurrina"][i],"Display order changed"):return false
    if not await ibai_choice("symbol-Notebook-1" if biscay else "symbol-Notebook-2",4):return false
    if not await ibai_choice("symbol-Yearbook-0",3) or not await capture_folio("10-marks.png",named_control("symbol-heading-0")):return false
    var saved:=await read_pointer_save()
    var diary:Dictionary=saved.PersonalCareer
    if not check(diary.Identity.Citizenships.is_empty() and diary.Identity.Languages==[("Euskara" if biscay else "Català"),"Castellano"] and
        diary.Descriptions[0].Description.Cultures.size()==2 and diary.Descriptions[1].View.Topic==4 and diary.Descriptions[1].View.Audience==0 and
        diary.Descriptions[1].View.Value==(2 if biscay else -2) and diary.SymbolChoices.size()==2,
        "Confused private views, words or languages"):return false
    if not await click("campaign-load-command",true):return false
    for tick in 35:await process_frame
    if not await click("read-personal-profile",true):return false
    var expected:="symbol/es-senyera" if biscay else "symbol/es-ikurrina"
    if not check(named_control("symbol-notebook-cover").get_meta("plate")==expected,"Personal cover replaced by local flag"):return false
    if not await click("profile-tab-2",true) or not await capture("11-private.png"):return false
    var copy:=await read_pointer_save()
    return check(copy.PersonalCareer==diary and copy.StandDesigns==saved.StandDesigns,"Personal choices changed on reload")
