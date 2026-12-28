extends "phase8_sandbox_budget.gd"

func register_page()->bool:
    if not await click("nav-group",true):return false
    var folder:=named_control("group-register") as FoldableContainer
    if not check(folder!=null,"Missing register"):return false
    folder.folded=false
    for i in 5:await process_frame
    return await click("group-register-page-0",true)

func run()->void:
    var profile:="terrace-charter-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var menu:="res://StartScene.tscn"
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("sandbox-open",true):return
    var en:="Keep a record of every away day"
    var ru:="Записывать каждый выезд"
    field("origin").text="2027-07-07"
    field("aim-en").text=en
    field("aim-ru").text=ru
    if not await capture("01-draft.png"):return
    if not await click("sandbox-play",true):return
    if not check("2026-07-01" in named_control("sandbox-note").text and not FileAccess.file_exists(save_path),
        "Future start date accepted"):return
    field("origin").text="2021-07-07"
    if not await click("sandbox-back",true) or not await click("sandbox-open",true):return
    if not check(field("origin").text=="2021-07-07" and field("aim-ru").text==ru,"Lost the charter draft"):return
    if not await click("sandbox-check",true) or not await capture("02-editor.png"):return
    if not await click("sandbox-play",true):return
    for i in 16:await process_frame
    if not await register_page():return
    var purpose:=named_control("register-group-work") as Label
    if not check(purpose!=null and choose(en,ru) in purpose.text and
        "2021" in named_control("anniversary-source").text and "2026" in named_control("anniversary-next").text,
        "Missing opening purpose or date"):return
    if not await capture_folio("03-purpose.png",purpose) or not await click("anniversary-source",true):return
    var title:=named_control("archive-paper-title") as Label
    if not check(title!=null and title.text.to_lower()==choose("founding charter","учредительная запись"),
        "Incorrect original document"):return
    if not await capture_folio("04-source.png",title) or not await register_page():return
    if not await click("anniversary-Culture",true):return
    var paid:=await read_pointer_save()
    if not check(int(paid.FormatVersion)==271 and cash(paid)==615 and paid.CommunityEvents.size()==1 and
        paid.CommunityEvents[0].EventDate=="2026-07-07","Incorrect birthday or charge"):return
    if not await click("campaign-advance-week",true):return
    var final:=await read_pointer_save()
    change_scene_to_file(menu)
    await scene_changed
    await process_frame
    if not await click("start-continue",true):return
    for i in 20:await process_frame
    if not await register_page():return
    var entry:=named_control("anniversary-record") as Label
    if not check(final==await read_pointer_save() and entry!=null and
        final.CommunityEvents[0].Outcome.Participants.size()==2,"Missing attendance after reload"):return
    if not await capture_folio("05-held.png",entry):return
    print("GODOT LOCAL CHARTER PASS ",choose("EN","RU")," ",root.size)
    root.close_requested.emit()
