extends "phase73_balance_route.gd"

func contribution(before:Dictionary)->bool:
    var unknown:=OS.get_cmdline_user_args().has("--unknown")
    if not await click("read-day",true) or not await click("folio-history",true):return false
    if not await click("contact-timeline",true):return false
    var folder:=node("contact-book")
    var label:=node("contact-reason") as Label
    if not check(folder!=null and label!=null and folder.get_meta("assessed")!=unknown and
        (node("contact-unknown")!=null)==unknown and folder.get_meta("cooperation")==3 and
        folder.get_meta("disagreements")==0 and folder.get_meta("credit")==2+int(unknown),
        "Confused the relationship with the observed work"):return false
    if not check(choose("vouched","поручились") not in label.text and
        choose("edit","вклад") in label.text,"Wrong reason for editorial credit"):return false
    if not await capture_folio("01-contact.png",folder):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var copy:=read_slot()
    if not check(copy.PersonalCareer.Folios==before.PersonalCareer.Folios and copy.History==before.History and
        copy.Relationships==before.Relationships,"Reading a timeline changed the people or their history"):return false
    print("GODOT CONTACT EVIDENCE PASS unknown=",unknown)
    return true
