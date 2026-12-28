extends "phase8_platform_route.gd"

func show_shift(identity:String)->bool:
    if platform_control("career-path-events")==null and not await click("read-career-path",true):return false
    if not await click("career-path-Groups",true):return false
    var rows:=platform_control("career-path-events") as ItemList
    for i in rows.item_count:
        rows.select(i)
        rows.item_selected.emit(i)
        for k in 4:await process_frame
        var item:=platform_control("career-path-detail")
        if item!=null and item.get_meta("history_id","")==identity:
            return check(platform_control("shift-colleague")!=null,"Missing joint work")
    return check(false,"Lost the recorded shift")

func feeling(data:Dictionary,a:String,b:String)->Dictionary:
    return data.Relationships.filter(func(r):return r.From==a and r.To==b)[0]

func contribution(before:Dictionary)->bool:
    var work:Dictionary=before.PersonalCareer.Commitments.back()
    if work.has("OpeningPair"):
        if not await show_shift(work.RecordId.Value):return false
        if not await click("contact-timeline",true):return false
        var record:=platform_control("contact-book")
        if not check(record!=null and record.get_meta("cooperation")==1 and record.get_meta("familiarity")==2 and
            platform_control("shift-review")==null,"Opening shift must not grant mentorship"):return false
        if not await capture_folio("01-first.png",record) or not await click("shift-source",true):return false
        return check(platform_control("career-path-detail").get_meta("history_id","")==work.OpeningPair.Conversation.Value,
            "Missing opening conversation")
    var person:String=before.PersonalCareer.CharacterId.Value
    var pupil:String=work.Partner.Pupil.Value
    if not await show_shift(work.RecordId.Value):return false
    if not await click("contact-timeline",true):return false
    var folder:=platform_control("contact-book")
    if not check(folder!=null and folder.get_meta("cooperation")==2 and folder.get_meta("credit")==0 and
        folder.get_meta("familiarity")==3,"Lesson and shift were confused with a second endorsement"):return false
    if not await capture_folio("01-contact.png",folder) or not await click("shift-source",true):return false
    if not check(platform_control("career-path-detail").get_meta("history_id","")==work.Partner.Lesson.Value,"Lost teaching proof"):return false
    if not await capture_folio("02-lesson.png",platform_control("career-path-detail")):return false
    if not await show_shift(work.RecordId.Value):return false
    var action:=platform_control("shift-review")
    if not check(action!=null,"No joint follow-up") or not await capture_folio("03-shift.png",action):return false
    if not await click("shift-review",true):return false
    var after:=await read_pointer_save()
    var note:Dictionary=after.PersonalCareer.Commitments.back()
    if not check(note.Counterpart.Value==pupil and note.Hours==2 and note.Kind==9 and
        after.PersonalCareer.Reputation==before.PersonalCareer.Reputation and after.Transactions==before.Transactions and
        feeling(after,person,pupil)==feeling(before,person,pupil) and
        feeling(after,pupil,person).Trust==feeling(before,pupil,person).Trust+10,"Wrong trust direction, credit or cost"):return false
    if not await reload_career() or not await show_shift(work.RecordId.Value):return false
    if not check(platform_control("shift-review")==null,"Shift may be used twice"):return false
    if not await click("contact-timeline",true):return false
    folder=platform_control("contact-book")
    if not check(folder.get_meta("cooperation")==3 and folder.get_meta("credit")==0,"Lost private work"):return false
    print("GODOT RETURN SHIFT PASS ",choose("EN","RU")," trust=",feeling(after,pupil,person).Trust," rep=",after.PersonalCareer.Reputation)
    return await capture_folio("04-review.png",folder)
