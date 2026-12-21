extends "phase8_wire_route.gd"

var sponsor := OS.get_cmdline_user_args().has("--licence")

func inspect_issue(n:int,count:int,implemented:bool,change:Dictionary,label:String) -> bool:
    if not await wire_pick("wire-issue",n,count):return false
    var evidence := node("inquiry-evidence")
    if evidence==null or not evidence.visible:
        if not await click("wire-inquiry",true):return false
    for frame in 7:await process_frame
    var current := node("wire-today") as Label
    if not check(current != null and current.is_visible_in_tree() and current.text.begins_with(choose("TODAY","ЛЕНТА")),
        "Missing dateline between the back issue and today's news"):return false
    var ruling: Dictionary=change.AccessReviews[0].Decision
    for key in ["transfer","hearing","ruling","announcement"]:
        var entry := node("inquiry-"+key)
        if not check(entry!=null and entry.is_visible_in_tree() and entry.size.y<100,
            "Missing or clipped evidence "+key):return false
    if not check(node("inquiry-ruling").get_meta("citation")==wire_id(ruling.Record)
        and node("inquiry-transfer").get_meta("citation")==wire_id(change.TransferId)
        and node("inquiry-announcement").get_meta("citation")==wire_id(change.AnnouncementId)
        and node("inquiry-hearing").get_meta("citation")==wire_id(change.AccessReviews[0].Record),
        "Unrelated citation or international clearance implied by a stadium decision"):return false
    if sponsor and implemented:
        if not check(node("inquiry-unconfirmed")==null and node("inquiry-licence")!=null and
            node("inquiry-licence").get_meta("citation")==wire_id(change.Federation.ClearanceId),
            "Wrong federation citation"):return false
    elif not check(node("inquiry-unconfirmed")!=null and node("inquiry-licence")==null,
        "An earlier issue claims a future licence"):return false
    if implemented:
        if not check(node("inquiry-pending")==null and node("inquiry-enforced")!=null and
            node("inquiry-enforced").get_meta("citation")==wire_id(ruling.Implemented),
            "No new implementation evidence"):return false
    elif not check(node("inquiry-pending")!=null and node("inquiry-enforced")==null,
        "A later decision leaked into an earlier edition"):return false
    return await capture_folio(label+".png",node("wire-inquiry"))

func run() -> void:
    var profile := "terrace-inquiry-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",profile)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==profile and not FileAccess.file_exists(save_path),"Private profile missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing start"):return
    await scene_changed
    await process_frame
    if not await click("start-new",true) or not await open_paper() or not await click("wire-start",true):return
    for action in ["campaign-advance-day","nav-world","world-open-rules","ownership-follow"]:
        if not await click(action,true):return
    if not await advance_press(5):return
    var august:=await read_pointer_save()
    var first:Dictionary=august.ClubTransitions[0]
    if not check(first.TransferOn=="2026-07-05" and first.AccessReviews[0].Decision.AdoptedOn=="2026-07-23",
        "Wrong transfer or consultation dates"):return
    if not await open_paper() or not await inspect_issue(0,1,false,first,"01-pending"):return
    var earlier: String=(node("inquiry-pending") as Label).text
    if sponsor:
        for action in ["nav-world","world-open-rules","licence-file"]:
            if not await click(action,true):return
    if not await advance_press(4):return
    var september:=await read_pointer_save()
    var story:Dictionary=september.ClubTransitions[0]
    if not check(story.AccessReviews[0].Decision.Implemented!=null,"Missing actual implementation"):return
    if not await reload_career() or not await open_paper():return
    if not await inspect_issue(0,2,true,story,"02-enforced"):return
    if not await inspect_issue(1,2,false,story,"03-back-issue"):return
    if not check((node("inquiry-pending") as Label).text==earlier,"Earlier article changed"):return
    if sponsor:
        if not await inspect_issue(0,2,true,story,"04-clearance") or not await click("inquiry-licence",true):return
    elif not await click("inquiry-ruling",true):return
    var record:=node("archive-open-document")
    if not check(record!=null and record.get_meta("history_id","")==wire_id(story.Federation.ClearanceId if sponsor else story.AccessReviews[0].Decision.Record),
        "The original ruling was replaced with a later policy"):return
    if not await capture_folio("04-record.png",record):return
    if not check(await read_pointer_save()==september,"Inspection changed the save"):return
    print("GODOT PRESS INQUIRY PASS ",choose("EN","RU")," ",root.size," ruling=",story.AccessReviews[0].Decision.AdoptedOn,
        " effective=",story.AccessReviews[0].Decision.EffectiveOn," licence=", "verified" if sponsor else "unconfirmed")
    root.close_requested.emit()
