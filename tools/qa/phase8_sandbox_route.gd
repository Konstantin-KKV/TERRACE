extends "phase8_circuit_route.gd"

func field(key: String) -> LineEdit:
    return named_control("sandbox-"+key) as LineEdit

func set_choice(key: String, index: int) -> void:
    var picker := named_control("sandbox-"+key) as OptionButton
    picker.select(index)
    picker.item_selected.emit(index)
    await process_frame

func run() -> void:
    var profile := "terrace-local-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    var menu := "res://StartScene.tscn"
    if not check(change_scene_to_file(menu)==OK,"Start menu"):return
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true):return
    var notice := named_control("sandbox-note") as Label
    if not check(notice!=null and "Lock Four" in notice.text,"Missing initial validation"):return
    var difficulty:=named_control("sandbox-difficulty") as OptionButton
    if not check(difficulty!=null and difficulty.selected==2,"Opening rates not derived from this country"):return
    var reserve:=field("cash").text
    field("cash").text="180"
    await set_choice("difficulty",1)
    if not await click("sandbox-check",true):return
    if not check(field("rates").text=="75" and choose("Left 52.5","Останется 52,5") in notice.text,"Low cost projection "+notice.text):return
    await set_choice("difficulty",4)
    if not await click("sandbox-check",true):return
    if not check(field("rates").text=="150" and choose("Short by 75","Не хватает 75") in notice.text and
        not FileAccess.file_exists(save_path),"Severe cost projection "+notice.text):return
    if not await capture("01-local.png"):return
    field("cash").text=reserve
    await set_choice("difficulty",2)
    field("name").text=choose("Westwater","Западные озёра")
    await set_choice("country",1)
    if not check(difficulty.selected==3 and field("rates").text=="125","Second country inherited the wrong costs"):return
    await set_choice("end",2)
    field("club").text=choose("Upper Road","Верхняя дорога")
    field("group").text=choose("Last platform","Крайняя платформа")
    field("founder").text=choose("Andrea Serra","Андреа Серра")
    field("cash").text="680"
    field("paper-en").text="South Stand Notes"
    field("paper-ru").text="Записки южного сектора"
    field("editor").text="3"
    field("rates").text="199"
    await set_choice("rule",1)
    await set_choice("intake",1)
    await set_choice("interval",2)
    await set_choice("automatic",1)
    if not await click("sandbox-play",true):return
    if not check("75" in notice.text and not FileAccess.file_exists(save_path),"Accepted invalid rates"):return
    if not await capture("02-invalid.png"):return
    if not await click("sandbox-back",true) or not await click("sandbox-open",true):return
    notice=named_control("sandbox-note") as Label
    difficulty=named_control("sandbox-difficulty") as OptionButton
    if not check(field("rates").text=="199" and field("cash").text=="680","Back lost an unfinished draft"):return
    if not check((named_control("sandbox-intake") as OptionButton).selected==1 and
        (named_control("sandbox-interval") as OptionButton).selected==2 and
        (named_control("sandbox-automatic") as OptionButton).selected==1,"Lost play choices"):return
    field("rates").text="115"
    if not check(field("editor").text=="3" and field("paper-ru").text=="Записки южного сектора","Back lost the newsroom"):return
    field("editor").text="5"
    if not await click("sandbox-check",true):return
    if not check("4" in notice.text and not FileAccess.file_exists(save_path),"Invalid founding editor accepted"):return
    field("editor").text="3"
    if not await click("sandbox-export",true):return
    var files := named_control("sandbox-file") as OptionButton
    if not check(files.item_count==1 and ".json" in notice.text,"Missing separate pack"):return
    var path := ProjectSettings.globalize_path("user://worlds/"+files.get_item_text(0))
    var original := FileAccess.get_sha256(path)
    field("cash").text="1"
    field("cash").text_changed.emit("1")
    if not await click("sandbox-import",true):return
    if not check(field("cash").text=="1" and choose("Unsaved","Есть изменения") in notice.text,"Import replaced a draft"):return
    if not await click("sandbox-import",true):return
    if not check(field("cash").text=="680" and field("group").text in notice.text and difficulty.selected==0,
        "File round trip lost the custom rate"):return
    if not await capture("03-checked.png") or not await click("sandbox-play",true):return
    for tick in 12:await process_frame
    if not await capture("04-hq.png") or not await click(choose("+1 day","+1 день")):return
    var state := await read_pointer_save()
    var project: Dictionary = state.Sandbox
    var groups: Array = state.Organizations.filter(func(g): return g.Id==state.SelectedOrganizationId)
    if not check(state.FormatVersion==68 and project.StartCountry==9002 and project.StartEnd==3 and
        project.Rules.Version==1 and project.Rules.GatheringInterval==3 and
        not project.Rules.AutomaticMatchdays and not project.Rules.AnnualIntake and project.Countries[1].CostPercent==115 and
        project.Countries[1].Publication.Russian=="Записки южного сектора" and project.Countries[1].Publication.EditorEnd==3 and
        project.Countries[1].Publication.English=="South Stand Notes" and project.Countries[0].Name==choose("Westwater","Западные озёра") and groups.size()==1 and
        groups[0].Name==choose("Last platform","Крайняя платформа") and groups[0].Cash==680 and
        state.Seasons.size()==3 and state.Fixtures.size()==36,"Start lost league, club or opening funds"):return
    var saved := FileAccess.get_sha256(save_path)
    change_scene_to_file(menu)
    await scene_changed
    for tick in 4:await process_frame
    var slots := named_control("start-save-slot") as OptionButton
    if not check(choose("Sandbox","Песочница") in slots.get_item_text(0),"Unmarked slot"):return
    if not await capture("05-slot.png") or not await click("sandbox-open",true) or not await click("sandbox-play",true):return
    if not check(choose("Occupied","Слот занят") in (named_control("sandbox-note") as Label).text and
        saved==FileAccess.get_sha256(save_path),"Occupied slot changed"):return
    if not await click("sandbox-back",true) or not await click("start-continue",true):return
    for tick in 16:await process_frame
    if not await click(choose("+1 day","+1 день")):return
    var loaded := await read_pointer_save()
    if not check(loaded.Sandbox==project and loaded.CurrentDate=="2026-07-03" and
        loaded.SelectedOrganizationId==state.SelectedOrganizationId and FileAccess.get_sha256(path)==original,"Sandbox drift"):return
    if not await click("nav-world",true) or not await capture("06-world.png"):return
    var directory := named_control("world-atlas-city-directory") as OptionButton
    var title := named_control("atlas-city-file") as Label
    if not check(directory.item_count==9 and "Valdearena" in title.text,"Custom home missing from directory"):return
    var opponent := named_control("atlas-find") as LineEdit
    opponent.text="Cobre Azul"
    opponent.text_changed.emit(opponent.text)
    await process_frame
    var result := named_control("atlas-matches").get_child(0) as Button
    if not check(result!=null and result.get_meta("city")=="Río Cobre","Opponent lookup failed"):return
    if not await click(str(result.name),true):return
    if not check("Río Cobre" in title.text,"Wrong opponent city"):return
    if not await capture("07-opponent.png"):return
    print("GODOT LOCAL WORLD PASS ",choose("EN","RU")," ",root.size," countries=2 user_clubs=8 fixtures=36 protected=1")
    root.close_requested.emit()
