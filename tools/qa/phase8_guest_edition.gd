extends "phase8_platform_route.gd"

func trip_view(number:int)->bool:
    if not await click("read-city-life",true):return false
    if platform_control("guest-back")==null and not await click("city-guest-edition",true):return false
    if not await click("guest-date-"+str(number),true):return false
    for frame in 6:await process_frame
    return true

func contribution(before:Dictionary)->bool:
    var args:=OS.get_cmdline_user_args()
    var work:="--work" in args
    var past:="--past" in args
    var number:=2 if "--super" in args else (3 if past or "--league" in args else (5 if "--october" in args else 4))
    if not await trip_view(number):return false
    var rule:=platform_control("guest-rule") as Label
    var required:=number!=4
    var caption:=choose("Fan ID required","Карта болельщика нужна") if required else choose("Fan ID not required","Карта болельщика не нужна")
    if not check(rule!=null and rule.text==caption,"Wrong competition or scope"):return false
    if not await capture_folio("01-gate.png",rule):return false
    if past:
        if not check(platform_control("guest-status")!=null and platform_control("guest-book")==null,"Pre-existing receipt missing"):return false
        if not await click("guest-date-1",true):return false
        if not check((platform_control("guest-rule") as Label).text==choose("Fan ID required","Карта болельщика нужна") and
            platform_control("guest-book")==null,"Cup final past rule"):return false
        if not await capture_folio("02-final.png",node("guest-rule")):return false
        return check(await read_pointer_save()==before,"Historical visit was rewritten")
    var paid:=before
    if not work:
        if not check((platform_control("guest-register")!=null)==required and (platform_control("guest-book")==null)==required,
            "Incorrect card gate"):return false
        if required:
            if not await click("guest-register",true):return false
            var card:=await read_pointer_save()
            if not check(card.FormatVersion==301 and card.PersonalCareer.GuestCard.On==before.CurrentDate and
                card.Transactions==before.Transactions,"No-cost registration changed personal money"):return false
        if not await capture_folio("02-order.png",node("guest-book")) or not await click("guest-book",true):return false
        paid=await read_pointer_save()
        var charge:Dictionary=paid.Transactions.back()
        var ticket:Dictionary=paid.PersonalCareer.GuestTickets.back()
        var cost:int={2:30,3:24,4:42,5:46}[number]
        if not check(paid.FormatVersion==301 and paid.Transactions.size()==before.Transactions.size()+1 and
            charge.Amount==-cost and charge.Source==before.PersonalCareer.CharacterId.Value and
            charge.Id==ticket.Payment and (ticket.Card!=null)==required and ticket.Number==number and
            paid.Organizations==before.Organizations,"Wrong travel debit or credential"):return false
    if not await capture_folio("03-paid.png",node("guest-status")):return false
    if not await reload_career() or not check(paid==await read_pointer_save(),"Guest reservation changed"):return false
    if not await click("campaign-advance-week",true):return false
    for frame in 12:await process_frame
    var end:=await read_pointer_save()
    var result:Dictionary=end.PersonalCareer.GuestTickets[0].Result
    if not check(result.Entry==(1 if work else 0) and end.Transactions.count(paid.Transactions.filter(
        func(t):return t.Id==paid.PersonalCareer.GuestTickets[0].Payment)[0])==1,"Unexpected admission or double charge"):return false
    if not await trip_view(number):return false
    var label:=platform_control("guest-status") as Label
    var state:=choose("Commitment conflict","Пересечение планов") if work else choose("Attended","На трибуне")
    if not check(label!=null and state in label.text and platform_control("guest-book")==null,"No trip result"):return false
    if not await capture_folio("04-result.png",label):return false
    return check(await read_pointer_save()==end,"Read-only receipt changed state")
