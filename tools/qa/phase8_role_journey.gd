extends "phase8_application_route.gd"

const SPONSOR_ID := "30000000-0000-0000-0000-000000000002"

func next_days(count:int) -> bool:
    while count>0:
        var by_week:=count>=7
        if not await click("campaign-advance-week" if by_week else "campaign-advance-day",true):return false
        count-=7 if by_week else 1
    return true

func choose_aim(index:int) -> bool:
    if not await click("read-career-path",true) or not await option("career-direction-picker",index):return false
    return await click("career-direction-save",true)

func artist_button(key:String) -> bool:
    var button:=node("art-"+key) as Button
    if not check(button!=null and button.is_visible_in_tree() and not button.disabled,"Unavailable art "+key):return false
    button.pressed.emit()
    for frame in 5:await process_frame
    return true

func run() -> void:
    var dir:="terrace-independent-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    change_scene_to_file("res://StartScene.tscn")
    if not await wait_for("start-new") or not await click("start-new",true) or not await click("campaign-career-mode",true):return
    if not await option("career-route",1) or not await applicant("Nikita Lebedev"):return
    if not await click("application-start",true) or not await click("trip-HomeTicket",true):return
    var first:=await read_pointer_save()
    if not await next_days(1) or not await choose_aim(2):return
    if not await click("journal-back",true) or not await click("art-open",true):return
    for action in ["shared","accept","review","commit","close"]:
        if not await artist_button(action):return
    var paid:=await read_pointer_save()
    if not check(paid.PersonalCareer.DesignCommissions[0].Closure.Result==0 and
        paid.StandDesigns.size()==1,"No accepted drawing before joining"):return
    if not await capture_folio("01-independent.png",node("art-open")):return
    if not await next_days(1) or not await click("read-membership",true):return
    if not await click("person-MeetSupporter-"+SPONSOR_ID,true) or not await click("role-Apply-",true,true):return
    if not await click("person-SeekSponsor-"+SPONSOR_ID,true) or not await next_days(3):return
    if not await click("read-membership",true) or not await click("role-HelpGroup-",true,true):return
    if not await next_days(6) or not await click("read-travel-book",true):return
    var pages:=node("passport-keepsakes") as FoldableContainer
    if not check(pages!=null,"Missing album"):return
    pages.folded=false
    for frame in 4:await process_frame
    if not await option("passport-scrapbook-kind",2):return
    if not await fill_field("passport-scrapbook-caption",choose("First home ticket","Первый домашний билет")):return
    if not await click("passport-scrapbook-file",true) or not await click("read-membership",true):return
    if not await click("role-Promote-",true,true) or not await click("role-Retire-",true,true):return
    var leave:=await read_pointer_save()
    if not check(leave.PersonalCareer.IsRetired and leave.PersonalCareer.Keepsakes.size()==1,"Break lost the ticket"):return
    if not await reload_career() or not await next_days(1) or not await choose_aim(4):return
    if not await click("read-membership",true):return
    var sample:=node("practice-result")
    if not check(sample!=null and sample.get_meta("field")=="TicketArchive","Wrong kind of lesson"):return
    if not await capture_folio("02-lesson.png",sample) or not await click("practice-teach",true):return
    if not await next_days(30) or not await click("read-membership",true):return
    if not await click("role-ReturnToActivity-",true,true):return
    if not await capture_folio("03-return.png",node("role-shared-return")) or not await click("role-shared-return",true):return
    var back:=await read_pointer_save()
    var c:Dictionary=back.PersonalCareer
    if not check(c.StartAs==first.PersonalCareer.StartAs and c.StartedId==first.PersonalCareer.StartedId and
        c.CharacterId==first.PersonalCareer.CharacterId and c.Commitments.back().Partner.Pupil.Value==SPONSOR_ID and
        c.Keepsakes==leave.PersonalCareer.Keepsakes and c.DesignCommissions==paid.PersonalCareer.DesignCommissions and
        c.Aims.map(func(a):return int(a.Aim))==[1,2,4] and not c.IsRetired,"History did not survive the break"):return
    if not await reload_career() or not check(back==await read_pointer_save(),"Changed after second load"):return
    if not await click("read-career-path",true):return
    var records:=node("practice-register") as FoldableContainer
    records.folded=false
    for frame in 5:await process_frame
    if not await capture_folio("04-work.png",node("practice-Illustrator")):return
    print("GODOT ROLE JOURNEY PASS ",root.size," ",choose("EN","RU")," independent, art, recommendation, shift, ticket, mentor, return")
    root.close_requested.emit()
