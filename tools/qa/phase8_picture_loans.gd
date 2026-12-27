extends "phase8_timeline.gd"

func show_display(shot:Dictionary,visible:bool)->bool:
    if not await click("campaign-career-mode",true) or not await click("nav-records",true):return false
    if not await click("cashbook-archive-index",true):return false
    await time_range(choose("Print on loan","Снимок на временном хранении"))
    var state:=node("loan-archive-state") as Label
    if not check(state!=null and state.visible,"Missing loan record"):return false
    var image:=node("archive-loan-print")
    if visible:
        if not check(image!=null and image.is_visible_in_tree() and
            image.get_meta("moment","")==shot.Print.Moment.Source.Value.replace("-","") and
            image.get_meta("photo_lens","")==("Detail" if shot.Print.Lens==1 else "Panorama") and
            node("archive-loan-print-credit").text.contains(shot.Print.Byline),"Changed image or credit"):return false
    elif not check(image==null and state.text.contains(choose("Returned","Показ прекращён")),"Photograph still on display"):return false
    return await capture_folio("02-display.png" if visible else "03-recalled.png",node("archive-desk"))

func contribution(before:Dictionary)->bool:
    if not await click("read-reporting",true):return false
    var shot:Dictionary=before.PersonalCareer.Press.Film[0]
    var grant:=node("loan-grant") as Button
    if not check(grant!=null and grant.text.contains(shot.Print.Byline),"Missing approval or credit"):return false
    if not await capture_folio("01-terms.png",node("press-photo")):return false
    if not await click("loan-grant",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var stored:=read_slot()
    var bills:Array=stored.History.filter(func(r):return r.Type=="GroupPhotoOnLoan")
    if not check(bills.size()==1 and bills[0].RestrictedTo==[shot.Print.Moment.Group.Value] and
        bills[0].RelatedEntityIds.size()==3 and not shot.Stamp.Value in bills[0].RelatedEntityIds and
        stored.PersonalCareer.Press.Film==before.PersonalCareer.Press.Film,"Loan leaked passport or changed film"):return false
    if not await show_display(shot,true):return false
    if not await click("campaign-career-mode",true) or not await click("read-reporting",true):return false
    if not await click("loan-recall",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var back:=read_slot()
    if not check(back.PersonalCareer.Press.Film==before.PersonalCareer.Press.Film and
        back.History.filter(func(r):return r.Type=="GroupPhotoReturned").size()==1,"Original lost on return"):return false
    if not await show_display(shot,false):return false
    print("GODOT ARCHIVE PHOTO PASS ",shot.Print.Lens," returned")
    return true
