extends "phase8_platform_route.gd"

func photo_byline()->String:
    return choose("Photography","Фотосъёмка")

func capacity(before:Dictionary)->bool:
    if not await click("nav-records",true) or not await click("read-honours",true):return false
    if not check(platform_control("archive-people")==null,"Volunteer names escaped the group"):return false
    if not await click("honours-Members",true):return false
    var names:=platform_control("archive-people") as OptionButton
    if not check(names!=null,"Missing biographies"):return false
    var selected:=-1
    for i in names.item_count:
        if "Aida Karimova"==names.get_item_text(i):selected=i
    if not check(selected>=0,"Missing the photographer"):return false
    names.select(selected)
    names.item_selected.emit(selected)
    for i in 8:await process_frame
    var sources:=platform_control("archive-life-sources") as OptionButton
    if not check(sources!=null and sources.item_count==3,"A shift doubled attendance or lost a date"):return false
    for i in sources.item_count:
        if not check(photo_byline() in sources.get_item_text(i),"Generic or misattributed credit"):return false
    sources.select(2)
    sources.item_selected.emit(2)
    var first:Dictionary=before.History.filter(func(r):return r.Type=="EventTeamResult")[0]
    var expected:String=first.Id.replace("-","")
    if not check(platform_control("archive-life-open").get_meta("source")==expected,"Wrong project"):return false
    if not await capture_folio("01-byline.png",names) or not await click("archive-life-open",true):return false
    for i in 16:await process_frame
    var doc:=platform_control("archive-open-document")
    var label:=platform_control("archive-selected-detail") as Label
    if not check(doc!=null and doc.get_meta("history_id")==expected and label!=null and
        photo_byline() in label.text and "Aida" in label.text,"Wrong original task"):return false
    return await capture_folio("02-receipt.png",platform_control("archive-desk"))

func contribution(before:Dictionary)->bool:
    if not await click("read-annual",true):return false
    var source:=platform_control("practice-source") as Label
    if not check(source!=null and photo_byline() in source.text and "Aida" in source.text,"Missing shared work"):return false
    if not await capture_folio("01-lesson.png",source) or not await click("practice-accept",true):return false
    var after:=await read_pointer_save()
    var learned:Dictionary=after.Characters.filter(func(c):return c.Id==before.PersonalCareer.CharacterId.Value)[0]
    if not check(after.Transactions==before.Transactions and after.PersonalCareer.Commitments.back().Hours==2 and
        learned.Skills.has(0.0) and after.History.filter(func(h):return h.Type=="ServicePractice").size()==1,
        "Expected two personal hours, one lesson, no group spending"):return false
    if not await reload_career() or not await click("read-annual",true):return false
    var note:=platform_control("practice-completed") as Label
    if not check(note!=null and photo_byline() in note.text and platform_control("practice-accept")==null,
        "Lost or repeated the lesson"):return false
    print("SHARED LESSON ",note.text)
    return await capture_folio("02-learned.png",note)
