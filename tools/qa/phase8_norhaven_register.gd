extends "phase8_platform_route.gd"

func run()->void:
    if not OS.get_cmdline_user_args().has("--start"):
        await super.run()
        return
    var folder:="terrace-north-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",folder)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==folder and not FileAccess.file_exists(save_path),"Unsafe new game"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    if not await acceptance_profile():return
    (node("start-setup") as FoldableContainer).folded=false
    var selector:=node("start-format") as OptionButton
    var index:=-1
    for i in selector.item_count:
        if selector.get_item_text(i)==choose("Norhaven · the national side","Норхейвен · заявка сборной"):index=i
    if not check(index>=0,"No northern filing"):return
    selector.select(index)
    selector.item_selected.emit(index)
    (node("start-seed") as LineEdit).text="99"
    for frame in 4:await process_frame
    if not await capture_folio("01-format.png",selector) or not await click("start-new",true):return
    if not await click("nav-world",true):return
    var initial:=await read_pointer_save()
    if not check(initial.FormatVersion==302 and initial.NorthernFile!=null and
        initial.History.filter(func(h):return h.Type=="NorhavenRegister").size()==1,"Wrong opening"):return
    if not await atlas(initial):return
    print("GODOT REGISTER START PASS ",root.size)
    root.close_requested.emit()

func atlas(before:Dictionary)->bool:
    var opening:bool=before.CurrentDate=="2026-07-01"
    var gap:bool=before.CurrentDate=="2026-08-01"
    var old:=choose("Harbour District","Портовый округ")
    var current:=choose("Northport Borough","Муниципалитет Нортпорта")
    var search:=node("atlas-find") as LineEdit
    if not check(search!=null,"Missing atlas search"):return false
    search.grab_focus()
    search.select_all()
    for letter in (current if OS.get_cmdline_user_args().has("--borough") else old):
        var event:=InputEventKey.new()
        event.pressed=true
        event.keycode=letter.to_upper().unicode_at(0)
        event.unicode=letter.unicode_at(0)
        root.push_input(event,true)
        await process_frame
    await step(KEY_ENTER)
    for i in 12:await process_frame
    var facts:=platform_control("atlas-registration") as Label
    var status:=platform_control("northport-clearance") as Label
    if not check(facts!=null and status!=null and facts.text.count(old)==(2 if opening else int(gap))
        and facts.text.count(current)==(0 if opening else (1 if gap else 2))
        and (platform_control("northport-paper-4")!=null)==(not opening and not gap)
        and (platform_control("northport-exchange")!=null)==(not opening and not gap),
        "Current registration, eligibility or dated alias incorrect"):return false
    if not await capture_folio("02-facts.png",facts):return false
    if not acceptance_bounds(facts):return false
    var exchange:=OS.get_cmdline_user_args().has("--exchange")
    var key:="northport-exchange" if exchange else ("northport-paper-0" if opening else "northport-paper-1")
    if not await click(key,true):return false
    var paper:=platform_control("archive-open-document")
    var detail:=platform_control("archive-selected-detail") as Label
    var records:Array=before.History.filter(func(e):return e.Type=="NorhavenRegister")
    var record:String=records[0 if opening else 1].Id
    if exchange:record=before.InternationalPrograms[0].Outcome.HistoryId
    if not check(paper!=null and detail!=null and paper.get_meta("history_id")==record.replace("-","") and
        (exchange or (old in detail.text and (current in detail.text)==(not opening) and
        choose("friendlies only","только товарищеские") in detail.text)),"Wrong historical edition or document"):return false
    if not await capture_folio("03-record.png",paper):return false
    if not acceptance_bounds(detail):return false
    if not await click("campaign-save-command",true):return false
    return check(before==read_slot(),"Atlas read mutated the campaign")

func capacity(before:Dictionary)->bool:
    if not await acceptance_profile():return false
    if before.CurrentDate in ["2031-12-30","2026-08-01"]:
        if not await click("nav-world",true):return false
        return await atlas(before)
    if not await click("nav-matchday",true):return false
    var game:String=before.InternationalPrograms.back().FixtureId
    if platform_control("nations-authority")==null:
        for b in node("fixture-binding").find_children("*","Button",true,false):
            if b.get_meta("fixture_id","")==game.replace("-",""):
                if not await click_button(b):return false
                break
    var label:=platform_control("nations-authority") as Label
    var opened:bool=before.CurrentDate=="2026-10-02"
    if not check(label!=null and label.size.x>250 and label.get_theme_color("font_color").get_luminance()<0.45 and
        choose("Member since","Членство с") in label.text and
        (choose("Eligible for the cup","Допуск к кубку") in label.text)==opened and
        (platform_control("nations-enter")!=null)==opened,"Wrong public notice or entry control"):return false
    if not await capture_folio("01-notice.png",label):return false
    if not acceptance_bounds(label):return false
    if OS.get_cmdline_user_args().has("--access-profile"):
        var caption:=platform_control("stand-view-phase") as Label
        var actions:=platform_control("stand-camera-actions")
        if not check(caption!=null and actions!=null and caption.get_line_count()<=2 and
            not caption.get_global_rect().intersects(actions.get_global_rect()) and
            ("Common Field" in caption.text or choose("Illustrative view","Условный вид") in caption.text) and
            choose("South America","Южная Америка") not in caption.text,"Broken stand caption or wrong ground"):return false
        if not acceptance_bounds(caption) or not acceptance_bounds(actions):return false
        for key in ["clock-next-match","clock-deadline"]:
            var line:=node(key).get_child(-1) as Label
            if not check(line!=null and line.get_theme_font("font").get_string_size(line.text,HORIZONTAL_ALIGNMENT_LEFT,
                -1,line.get_theme_font_size("font_size")).x<=line.size.x+1,"Truncated date "+key):return false
    if not opened:return check(before==await read_pointer_save(),"Pending filing changed money")
    if not await click("nations-enter",true):return false
    var paid:=await read_pointer_save()
    if not check(paid.FormatVersion==302 and paid.Nations!=null and paid.Transactions.size()==before.Transactions.size()+1 and
        paid.Transactions.back().Amount==-35 and paid.Fixtures.size()==before.Fixtures.size()+2 and
        paid.PersonalCareer.National==before.PersonalCareer.National and paid.PersonalCareer.National.Fixture.Value==game and
        platform_control("nations-enter")==null and platform_control("nations-table")!=null,
        "Expected one fee and unchanged private allegiance"):return false
    if not await capture_folio("02-entry.png",platform_control("nations-table")):return false
    if not acceptance_bounds(platform_control("nations-table")):return false
    if not await reload_career():return false
    return check(paid==await read_pointer_save(),"National choice changed after reload")
