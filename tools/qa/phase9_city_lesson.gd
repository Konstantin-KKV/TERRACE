extends "phase9_return.gd"

func save_lesson()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func pick_name(control:String,name_part:String)->bool:
    var picker:=platform_control(control) as OptionButton
    if not check(picker!=null,"Missing choice "+control):return false
    var index:=-1
    for i in picker.item_count:
        if name_part in picker.get_item_text(i):
            index=i
            break
    if not check(index!=-1,"Missing "+name_part+" in "+control):return false
    if picker.selected!=index:
        picker.grab_focus()
        await step(KEY_SPACE)
        for i in picker.item_count:
            if picker.get_popup().get_focused_item()==0:break
            await step(KEY_UP)
        for i in index:await step(KEY_DOWN)
        await step(KEY_ENTER)
        for frame in 10:await process_frame
    return true

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var training:=flags.has("--training")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    var count:=4 if training else 1
    if before.CurrentDate=="2031-07-01":
        for i in count:
            if not await click("campaign-advance-day",true):return false
    if not await city() or not await pick_name("city-group","North Stand"):return false
    var original:=await save_lesson()
    var chooser:=platform_control("city-regular") as OptionButton
    if not await capture("01-rota.png"):return false
    if not check(chooser and chooser.item_count>=2,"No eligible former pupil"):return false
    if not await pick_name("city-regular",choose("you taught them","с вашего занятия")):return false
    var source:=find_button("city-lesson",true)
    if not check(source!=null,"No teaching evidence in selected offer"):return false
    var lesson:String=source.get_meta("source")
    var work:String=source.get_meta("work")
    var record:Dictionary=original.PersonalCareer.Commitments.filter(func(c):return c.RecordId.Value==lesson)[0]
    var duty:Dictionary=original.PersonalCareer.Duties.filter(func(d):return d.Record.Value==work)[0]
    if not check(record.Subject==work and record.On>duty.Day and record.Kind==15 and
        duty.Kind==(0 if training else 1) and original==await save_lesson(),"Wrong lesson or preview mutated state"):return false
    if not await capture_folio("02-known.png",source) or not await click("city-attend",true):return false
    if not check(platform_control("city-speaker") and find_button("city-lesson",true),
        "The original colleague or session was lost"):return false
    if training and not check(platform_control("city-course-finished") and not find_button("city-stay",true)
        and not find_button("city-leave",true),"A completed course offered another class"):return false
    if not await capture("03-reunion.png"):return false
    var stay:=flags.has("--stay")
    if stay:
        if not await click("city-stay",true):return false
    elif find_button("city-leave",true) and not await click("city-leave",true):return false
    var after:=await save_lesson()
    var visit:Dictionary=after.PersonalCareer.CityVisits.back()
    if not check(visit.Host==record.Counterpart and visit.Group!=record.OrganizationId and
        after.PersonalCareer.Commitments.back().RecordId==visit.Meeting and
        after.PersonalCareer.Commitments.back().Hours==2 and
        fees(after).size()==fees(original).size()+1 and fees(after).back().Id==visit.Payment and
        fees(after).back().Amount==(-5 if training else -3) and after.Transactions.size()==original.Transactions.size()+1,
        "Time, payment, lesson or host mismatch"):return false
    if training and not check(after.PersonalCareer.EducationSessions==original.PersonalCareer.EducationSessions
        and after.PersonalCareer.Activities==original.PersonalCareer.Activities,"Second course credit"):return false
    if not await reload_career() or not await city() or not await click("city-meeting",true):return false
    var hours:=platform_control("city-hours")
    if not check(platform_control("career-path-amount") and (hours!=null)==stay
        and (not stay or int(hours.get_meta("total",0))==5),"Missing fee or double-counted work hours"):return false
    var detail:=platform_control("career-path-detail")
    if not check(detail and detail.get_meta("history_id")==visit.Meeting.Value,"Meeting not in diary"):return false
    if not await click("contact-timeline",true):return false
    var book:=platform_control("contact-book")
    var why:=platform_control("contact-reason") as Label
    if not check(book and why and book.get_meta("cooperation")>=1 and book.get_meta("familiarity")>=2 and
        (choose("shared activity","Совместное занятие") in why.text)==stay,"Incorrect contact work or date count"):return false
    var records:=platform_control("career-path-events") as ItemList
    if not check(records.has_focus() and not platform_control("career-practice") and
        book.get_global_rect().end.y<=records.global_position.y,"Contact list and facts are separated"):return false
    if not await capture("03a-contact.png"):return false
    if not await click("city-lesson",true):return false
    if not check(platform_control("career-path-detail").get_meta("history_id")==lesson,"Lesson not selected"):return false
    if not await capture("04-lesson.png") or not await click("contact-timeline",true):return false
    why=platform_control("contact-reason") as Label
    if not check(why and choose("You taught","Вы провели занятие") in why.text,"Lesson credited to another contact"):return false
    if not await capture("04a-contact.png"):return false
    if not await click("contribution-source",true):return false
    if not check(platform_control("career-path-detail").get_meta("history_id")==work
        and not platform_control("contact-book") and platform_control("career-practice")
        and after==await save_lesson(),
        "Original work lost or history changed on inspection"):return false
    if not await capture("05-work.png"):return false
    print("GODOT CITY LESSON PASS ",record.On," via ",duty.Day," to ",visit.On," fee ",fees(after).back().Amount)
    return true
