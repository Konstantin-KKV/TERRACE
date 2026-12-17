extends "career_path_route.gd"

func run()->void:
    var dir:="terrace-practice-"+Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir",true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name",dir)
    save_path=ProjectSettings.globalize_path("user://campaign-save.json")
    if not check(save_path.get_base_dir().get_file()==dir and not FileAccess.file_exists(save_path),"Private slot missing"):return
    russian=OS.get_cmdline_user_args().has("--language=ru")
    var archive:=OS.get_cmdline_user_args().has("--archive")
    if not check(change_scene_to_file("res://StartScene.tscn")==OK,"Missing menu"):return
    await scene_changed
    await process_frame
    if not await career_open("Mikhail Orlov"):return
    if archive and not await click("trip-HomeTicket",true):return
    if not await click("read-membership",true) or not await click("person-MeetSupporter-",true,true):return
    if archive:
        for i in 2:
            if not await click("campaign-advance-week",true):return
        if not await click("read-travel-book",true):return
        var pages:=node("passport-keepsakes") as FoldableContainer
        if not check(pages!=null,"Missing album"):return
        pages.folded=false
        await process_frame
        await process_frame
        var kind:=node("passport-scrapbook-kind") as OptionButton
        kind.select(2)
        kind.item_selected.emit(2)
        var caption:=node("passport-scrapbook-caption") as LineEdit
        caption.text=choose("Stub 161, left gate","Корешок 161, левый вход")
        caption.text_changed.emit(caption.text)
        if not await capture_folio("01-source.png",kind) or not await click("passport-scrapbook-file",true):return
        if not await click("read-membership",true):return
    else:
        for step in ["day","day","week"]:
            if not await click("campaign-advance-"+step,true) or not await click("read-membership",true):return
            if not await click("role-HelpGroup-",true,true):return
        if not await capture_folio("01-source.png",node("career-group")):return
    if not check(node("practice-teach")==null,"Lessons before stepping back"):return
    if not await click("role-Retire-",true,true):return
    if not check(node("practice-teach")==null,"Today's source was used early"):return
    if not await click("campaign-advance-day",true) or not await click("read-membership",true):return
    if archive:
        for i in 3:
            if not check(node("practice-teach")==null,"Can teach without logistics training"):return
            if not await click("read-day",true) or not await click("act-Study",true):return
            if not await click("campaign-advance-day",true) or not await click("read-membership",true):return
    var source:=node("practice-result")
    var field:="TicketArchive" if archive else "Volunteer"
    if not check(source!=null and source.get_meta("field")==field,"No teaching example"):return
    if not await capture_folio("02-lesson.png",source):return
    var person:String=source.get_meta("learner")
    var skill:=float(source.get_meta("skill"))
    var before:=await read_pointer_save()
    var old:Array=before.Characters.filter(func(c):return c.Id==person)[0].Skills
    if not check(skill not in old and skill==(1.0 if archive else 5.0),"Wrong participant or skill"):return
    if not await click("practice-teach",true):return
    if not check(node("practice-teach")==null,"Can immediately reuse the lesson"):return
    if not await capture_folio("03-taught.png",node("career-group")):return
    var after:=await read_pointer_save()
    var next:Array=after.Characters.filter(func(c):return c.Id==person)[0].Skills
    var lesson:Dictionary=after.PersonalCareer.Commitments[-1]
    if not check(after.FormatVersion==127 and after.Transactions==before.Transactions and next.size()==old.size()+1 and
        skill in next and lesson.Kind==9 and lesson.Hours==2 and lesson.Counterpart.Value==person and
        lesson.Subject!=null and after.PersonalCareer.Reputation==before.PersonalCareer.Reputation+4,"Missing pupil outcome"):return
    if not await reload_career() or not await click("read-career-path",true):return
    var register:=node("practice-register") as FoldableContainer
    if not check(register!=null,"Missing work in My path"):return
    register.folded=false
    await process_frame
    await process_frame
    if not await capture_folio("04-work.png",node("practice-"+field)):return
    if not await click("read-membership",true) or not await click("campaign-advance-week",true):return
    if not await click("read-membership",true) or not await click("role-ReturnToActivity-",true,true):return
    var back:=await read_pointer_save()
    if not check(not back.PersonalCareer.IsRetired and node("practice-teach")==null and
        skill in back.Characters.filter(func(c):return c.Id==person)[0].Skills,"Return discarded a lesson"):return
    if not await capture_folio("05-back.png",node("career-group")):return
    print("GODOT PRACTICE LESSON PASS ",choose("EN","RU")," ",root.size," work=",field," skill=",int(skill)," hours=2 returned=1")
    root.close_requested.emit()
