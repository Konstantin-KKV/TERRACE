extends "phase9_week.gd"

func contribution(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var road:=flags.has("--road")
    if flags.has("--large-ui"):root.content_scale_factor=1.25
    if not await open_book():return false
    var reserve:=platform_control("act-SingleSunday") as Button
    var month:=platform_control("act-FamilySundays") as Button
    var next:="2026-08-09" if road else "2026-10-04"
    var days:=2 if road else 3
    if not check(reserve and not reserve.disabled and month and month.disabled==road and
        (not road or "2026-08-16" in month.tooltip_text),"No shorter alternative on this week"):return false
    if not await capture_folio("01-terms.png",month):return false
    if not await click("act-SingleSunday",true):return false
    var paid:=await read_pointer_save()
    var c:Dictionary=paid.PersonalCareer
    var bill:Dictionary=paid.Transactions.back()
    if not check(paid.FormatVersion==311 and c.Activities.size()==before.PersonalCareer.Activities.size()+1 and
        c.Activities.back().Kind==6 and c.Activities.back().TransactionId==bill.Id and
        bill.Category=="Personal: One family Sunday" and bill.Source==c.CharacterId.Value and bill.Amount==-5 and
        c.Activities.back().Hours==1 and paid.Transactions.size()==before.Transactions.size()+1 and
        c.FamilySupport==before.PersonalCareer.FamilySupport,"Payment, scope or immediate benefit incorrect"):return false
    if not await reload_career() or not await open_book():return false
    if not check(not platform_control("act-SingleSunday") and (platform_control("act-FamilySundays") as Button).disabled,
        "Second booking allowed"):return false
    if not await click("week-date-"+str(days),true):return false
    var label:=platform_control("week-time") as Label
    if not check(label!=null and choose("Family visit","Семейная встреча") in label.text,"Appointment missing from week"):return false
    if not await capture_folio("02-week.png",label):return false
    if not check(paid==await read_pointer_save(),"Reading the week rewrote the plan"):return false
    for i in days:
        if not await click("campaign-advance-day",true):return false
    var visited:=await read_pointer_save()
    var after:Dictionary=visited.PersonalCareer
    var visit:Dictionary=after.Activities.back()
    if not check(visited.CurrentDate==next and visit.On==next and visit.Kind==1 and visit.TransactionId==null and
        visit.Hours==3 and after.FamilySupport==minf(100,c.FamilySupport+15) and
        visited.Transactions.filter(func(t):return t.Category==bill.Category).size()==1,"Sunday settlement failed"):return false
    if not await click("read-day",true):return false
    var follow:=platform_control("act-SingleSunday") as Button
    if not check(follow and follow.disabled==road and (not road or "2026-08-16" in follow.tooltip_text),
        "The later week does not reflect the journey"):return false
    if not await capture_folio("03-next.png",follow):return false
    if road:
        if not check(after.AwayDays==c.AwayDays,"Family activity touched the journey"):return false
    if not await reload_career() or not check(visited==await read_pointer_save(),"Settlement changed on reload"):return false
    print("GODOT ONE SUNDAY PASS ",choose("EN","RU")," ",next," support ",c.FamilySupport," -> ",after.FamilySupport,
        " debit=",bill.Amount," later trip=",road)
    return true
