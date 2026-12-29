extends "phase8_picture_loans.gd"

func save_display()->Dictionary:
    if not await click("campaign-save-command",true):return {}
    return read_slot()

func file_record(shot:Dictionary,id:String,action:bool)->bool:
    var doc:=node("archive-open-document") as Control
    var detail:=node("archive-selected-detail") as Label
    if not check(doc and doc.get_meta("history_id","")==id.replace("-","") and detail and
        shot.Print.Byline in detail.text and shot.Print.Ground in detail.text and
        choose("One copy for display only","Одна копия только для показа") in detail.text and
        choose("Original with the photographer","Оригинал у автора") in detail.text and
        (find_button("loan-counterpart",true)!=null)==action,"Missing terms, credit or linked receipt"):return false
    return true

func open_index()->bool:
    if not await click("nav-records",true) or not await click("cashbook-archive-index",true):return false
    return true

func capacity(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):root.content_scale_factor=1.25
    var shot:Dictionary=before.PersonalCareer.Press.Film[0]
    var opening:Dictionary=before.History.filter(func(r):return r.Type=="GroupPhotoOnLoan")[0]
    if not await open_index():return false
    await time_range(choose("Print on loan","Снимок на временном хранении"))
    var image:=node("archive-loan-print")
    if not check(image and image.is_visible_in_tree() and image.get_meta("moment","")==shot.Print.Moment.Source.Value.replace("-",""),
        "Display ended before its last day"):return false
    if not file_record(shot,opening.Id,false) or not await capture_folio("01-inclusive.png",node("archive-open-document")):return false
    if not check(before==await save_display(),"Reading the loan changed the world"):return false
    if not await click("campaign-advance-day",true):return false
    var tomorrow:=await save_display()
    if not check(tomorrow.CurrentDate!=before.CurrentDate and tomorrow.PersonalCareer.Press.Film==before.PersonalCareer.Press.Film and
        tomorrow.History.has(opening) and tomorrow.History.all(func(r):return r.Type!="GroupPhotoReturned"),
        "Expiry lost the photo, changed the receipt or invented a recall"):return false
    for loaded in [false,true]:
        if loaded and (not await reload_career() or not await open_index()):return false
        await time_range(choose("Print on loan","Снимок на временном хранении"))
        var state:=node("loan-archive-state") as Label
        if not file_record(shot,opening.Id,false) or not check(state and choose("Display ended","Срок показа истёк") in state.text and
            node("archive-loan-print")==null,"An expired photo is still shown"):return false
        if not check(tomorrow==await save_display(),"Revisiting or loading wrote another receipt"):return false
    if not await capture_folio("02-expired.png",node("archive-open-document")):return false
    if not await click("campaign-career-mode",true) or not await click("read-reporting",true):return false
    if not check(not find_button("loan-recall",true) and not find_button("loan-grant",true) and node("loan-status"),
        "Personal loan refreshed after expiration"):return false
    print("GODOT DISPLAY TERM PASS ",before.CurrentDate," / ",tomorrow.CurrentDate)
    return true

func contribution(before:Dictionary)->bool:
    if OS.get_cmdline_user_args().has("--large-ui"):root.content_scale_factor=1.25
    var shot:Dictionary=before.PersonalCareer.Press.Film[0]
    if not await click("read-reporting",true) or not await click("loan-grant",true):return false
    var on_file:=await save_display()
    if not check(on_file.Transactions==before.Transactions and on_file.PersonalCareer.Press.Film==before.PersonalCareer.Press.Film,
        "Loan took the original or charged for a print"):return false
    if not await reload_career() or not await show_display(shot,true) or not await click("campaign-career-mode",true):return false
    for i in 3:
        if not await click("campaign-advance-day",true):return false
    if not await click("read-reporting",true):return false
    var prior:=await save_display()
    if not await click("loan-recall",true):return false
    var back:=await save_display()
    var bills:Array=back.History.filter(func(r):return r.Type in ["GroupPhotoOnLoan","GroupPhotoReturned"])
    if not check(bills.size()==2 and bills[0].Date!=bills[1].Date and bills[1].RelatedEntityIds[1]==bills[0].Id and
        back.Transactions==prior.Transactions and back.PersonalCareer.Press.Film==before.PersonalCareer.Press.Film and
        back.History.size()==prior.History.size()+1,"Wrong dated return"):return false
    if not await reload_career() or not await click("read-reporting",true):return false
    if not await capture_folio("03-owner.png",node("loan-status")):return false
    if not await click("campaign-career-mode",true) or not await open_index():return false
    await time_range(choose("Print returned","Возврат снимка"))
    var baseline:=await save_display()
    for i in [1,0,1]:
        var state:=node("loan-archive-state") as Label
        if not file_record(shot,bills[i].Id,true) or not check(not node("archive-loan-print") and state and
            choose("Returned by request","Показ прекращён") in state.text,"Reopened an image after recall"):return false
        if not await capture_folio("04-linked-"+str(i)+".png",node("archive-open-document")):return false
        if not await click("loan-counterpart",true):return false
        for frame in 9:await process_frame
    if not check(baseline==await save_display(),"Browsing wrote to the campaign"):return false
    print("GODOT RETURN CREDIT PASS ",bills[0].Date," / ",bills[1].Date)
    return true
