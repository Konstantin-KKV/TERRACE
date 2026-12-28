extends "phase8_quay_halls.gd"

func contribution(before:Dictionary)->bool:
    var tram:=OS.get_cmdline_user_args().has("--tram")
    var who:="Jelena Dukić" if tram else "Ivan Radić"
    var guest_club:="Šest Lukova" if tram else "Crveni Tramvaj"
    if not await halls():return false
    for target in ["society-date-20260708","society-date-20260715"]:
        if not await click(target,true) or not await click("society-buy",true):return false
    var booked:=await read_pointer_save()
    if not check(booked.PersonalCareer.SectionPasses.size()==2,"Missing one of the bookings"):return false
    if not await click("campaign-advance-week",true) or not await halls() or not await ticket("08.07"):return false
    var people:=node("section-contact") as OptionButton
    if not check(people!=null,"Missing the other circle"):return false
    var found:=false
    for i in people.item_count:
        var label:=people.get_item_text(i)
        if label.begins_with(who) and label.contains(guest_club):
            people.select(i)
            people.item_selected.emit(i)
            for frame in 5:await process_frame
            found=true
            break
    if not check(found and not node("section-answer").get_meta("shift"),"No society guest or instant credit"):return false
    if not await capture_folio("01-programmes.png",node("society-name")) or not await click("section-answer",true):return false
    var introduced:=await read_pointer_save()
    var one:Dictionary=introduced.PersonalCareer.SectionFriends.back()
    var action:Dictionary=introduced.PersonalCareer.Commitments.back()
    var private_entries:Array=introduced.History.filter(
        func(e):return e.Id==one.Action.Value or e.Id==one.Receipt.Value)
    if not check(one.Action==action.RecordId and action.Hours==2 and private_entries.size()==2 and
        private_entries.all(func(e):return e.RestrictedTo==[]),
        "The first meeting was public or uncharged"):return false
    if not await reload_career() or not await click("campaign-advance-week",true):return false
    if not await halls() or not await ticket("15.07"):return false
    if not check(node("section-answer")!=null and node("section-answer").get_meta("shift"),"Lost the workshop invitation"):return false
    if not await capture_folio("02-shift.png",node("society-name")) or not await click("section-answer",true):return false
    var done:=await read_pointer_save()
    var visits:Array=done.PersonalCareer.SectionFriends
    if not check(visits.size()==2 and visits[0]==one and visits[1].Contact==one.Contact and
        visits[1].Circle==one.Circle and visits[1].Introduction==one.Receipt and
        visits[1].Action==done.PersonalCareer.Activities.back().RecordId and done.PersonalCareer.Activities.back().Hours==3 and
        done.Characters.map(func(c):return c.ClubAffinityId)==before.Characters.map(func(c):return c.ClubAffinityId),
        "Unrelated shift, free volunteer time or a forced club change"):return false
    if not await reload_career() or not await halls() or not await ticket("15.07"):return false
    if not check(node("section-contact-filed")!=null and node("section-answer")==null and done==await read_pointer_save(),
        "Exchange changed after a second reload"):return false
    print("SOCIETY VISIT ",who," 2h+3h")
    return await capture_folio("03-diary.png",node("society-name"))
