extends "phase9_week.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var shift:="--work" in flags
    var skip:="--expire" in flags
    if "--large-ui" in flags:root.content_scale_factor=1.25
    var lesson:Dictionary=before.PersonalCareer.Commitments.filter(func(a):return a.Kind==9).back()
    var who:String=lesson.Counterpart.Value
    var person:String=before.Characters.filter(func(c):return c.Id==who)[0].Name
    var topic:="ReturnShift" if shift else "TraineeReference"
    var key:="week-"+topic+"-"+who
    var terms:="role-return-terms" if shift else "career-contact-"+who
    var sign:="role-shared-return" if shift else "person-VouchForTrainee-"+who
    if not await open_book():return false
    var offer:=find_button(key,true)
    if not check(offer and offer.get_meta("lesson","")==lesson.RecordId.Value and
        person in offer.text and choose("Optional","По желанию") in offer.text and
        (not skip or choose("last day","последний день") in offer.text),"Wrong offer or missing lesson"):return false
    if not await capture_folio("01-week.png",offer):return false
    if skip:
        if not await click("campaign-advance-day",true) or not await open_book():return false
        var left:=await read_pointer_save()
        if not check(not find_button(key,true) and left.PersonalCareer.Commitments==before.PersonalCareer.Commitments and
            not left.get("MembershipCandidacies",[]).any(func(a):return a.CharacterId==who),
            "An expired recommendation was filed without approval"):return false
        if not await reload_career() or not await open_book():return false
        if not check(left==await read_pointer_save() and not find_button(key,true),"Referral returned after reload"):return false
        print("GODOT OPTIONAL LAPSE PASS ",left.CurrentDate)
        return true
    if "--keyboard" in flags:
        offer.grab_focus()
        await step(KEY_ENTER)
    elif not await click(key,true):return false
    for frame in 7:await process_frame
    var card:=platform_control(terms)
    var action:=find_button(sign,true)
    if not check(card and action and not action.disabled and card.has_focus(),"Did not focus the neutral review"):return false
    if not check(root.get_visible_rect().encloses(card.get_global_rect()) and root.get_visible_rect().encloses(action.get_global_rect()),
        "Review or action outside screen "+str(card.get_global_rect())+" "+str(action.get_global_rect())):return false
    if not shift:
        var dates:=platform_control("reference-terms-"+who) as Label
        if not check(dates and choose("25 Aug","25 августа") in dates.text and choose("30 Aug","30 августа") in dates.text,"Missing decision interval"):return false
    if not await capture("02-review.png") or not check(before==await read_pointer_save(),"Review committed time or money"):return false
    if not await click(sign,true):return false
    var accepted:=await read_pointer_save()
    var work:Dictionary=accepted.PersonalCareer.Commitments[-1]
    if not check(accepted.Transactions==before.Transactions and
        accepted.PersonalCareer.Commitments.size()==before.PersonalCareer.Commitments.size()+1,
        "Expected exactly one voluntary commitment"):return false
    if shift:
        if not check(work.Hours==3 and work.Partner.Pupil.Value==who and work.Partner.Lesson==lesson.RecordId and
            before.PersonalCareer.Health-work.Partner.Cost==accepted.PersonalCareer.Health,"Wrong joint shift"):return false
    else:
        var bids:Array=accepted.MembershipCandidacies.filter(func(b):return b.Id==work.Subject and b.CharacterId==who)
        if not check(work.Hours==1 and bids.size()==1 and bids[0].Status==0 and
            bids[0].Recommendation.CharacterId==before.PersonalCareer.CharacterId.Value,"Skipped the actual review"):return false
    if not await reload_career() or not await open_book():return false
    if not check(accepted==await read_pointer_save() and not find_button(key,true),"Duplicate action after reload"):return false
    if not shift:
        for i in 2:
            if not await click("campaign-advance-day",true):return false
        var answer:=await read_pointer_save()
        var resolved:Dictionary=answer.MembershipCandidacies.filter(func(b):return b.Id==work.Subject)[0]
        if not check(resolved.Status==1 and resolved.ResolvedOn==answer.CurrentDate,"No dated admission"):return false
        if not await click("read-membership",true) or not await capture_folio("03-member.png",platform_control(terms)):return false
    print("GODOT LEARNER WEEK PASS ",topic," ",before.CurrentDate," hours=",work.Hours)
    return true
