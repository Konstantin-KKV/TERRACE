extends "phase73_balance_route.gd"

func offers()->bool:
    return await click("nav-world",true) and await click("world-open-exchange",true)

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var missed:bool="--missed" in flags
    var lapse:bool="--expire" in flags
    var stays:bool="--two" in flags
    if not await offers():return false
    if missed:
        if not check(node("guest-house")==null and node("guest-reopened")==null
            and before.InternationalPrograms[0].Outcome.Participants.is_empty(),"Missed visit qualified"):return false
        if not await click("exchange-coasts",true):return false
        if not check(node("coast-count").get_meta("visits")==0,"Counted absence as an exchange"):return false
        if not await capture_folio("01-missed.png",node("coast-count")):return false
        if not check(before==await read_pointer_save(),"Looking at review changed the booking"):return false
        print("GODOT POSTPONED GUEST PASS ",choose("EN","RU")," missed")
        return true
    if not lapse:
        if not check(node("guest-house")==null and node("guest-reopened")==null,"Notice gave early admission"):return false
        if not await click("exchange-coasts",true):return false
        if not check(node("coast-pending")!=null and node("coast-count").get_meta("visits")==1,"Wrong reporting period"):return false
        if not await capture_folio("01-review.png",node("coast-date")):return false
        if not await click("campaign-advance-day",true) or not await offers():return false
    var invite:=node("guest-reopened")
    if not check(invite!=null and node("guest-house")!=null,"No delayed invitation"):return false
    if not await capture_folio("02-invitation.png",node("guest-grant")):return false
    if lapse:
        if not await click("campaign-advance-day",true) or not await offers():return false
        var expired:=await read_pointer_save()
        if not check(node("guest-reopened")==null and node("guest-house")==null and expired.get("PrintStay")==null,
            "Expired offer charged or stayed available"):return false
        print("GODOT POSTPONED GUEST PASS ",choose("EN","RU")," expired")
        return true
    if not await click("guest-house",true):return false
    var paid:=await read_pointer_save()
    var visit:Dictionary=paid.InternationalPrograms[0]
    if not check(paid.FormatVersion==227 and paid.PrintStay.Crossing.Value==visit.Outcome.HistoryId and
        paid.PrintStay.Accord.Value==paid.CoastAgreements.back().Record.Value and visit.Cost==78 and
        paid.Transactions.filter(func(t):return t.Category=="Northport print lodging" and t.Amount==-90).size()==1,
        "Expected one housing debit with its two sources"):return false
    if not await click("guest-session",true):return false
    for i in 6:
        if not await click("campaign-advance-week",true):return false
        if i==0 and stays:
            if not await offers() or not await click("guest-session",true):return false
    var verdict:=await read_pointer_save()
    if not check(verdict.PrintStay.Settled==stays and verdict.PrintStay.Decision!=null,"Wrong work decision"):return false
    if not await reload_career() or not await offers():return false
    if not check(node("guest-house")==null and node("guest-reopened")!=null and verdict==await read_pointer_save(),
        "Lost deferred stay on load"):return false
    if not await capture_folio("03-work.png",node("guest-grant")):return false
    if not await click("guest-trip" if stays else "guest-accord",true):return false
    var key:String=paid.PrintStay.Crossing.Value if stays else paid.PrintStay.Accord.Value
    if not check(node("archive-open-document").get_meta("history_id","")==key.replace("-",""),"Wrong historical source"):return false
    if not await capture_folio("04-source.png",node("archive-open-document")):return false
    print("GODOT POSTPONED GUEST PASS ",choose("EN","RU")," stayed=",stays)
    return true
