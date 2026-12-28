extends "phase8_joint_scope_route.gd"

func capacity(before:Dictionary)->bool:
    var owner:Dictionary=before.Organizations.filter(func(o):return o.Id==before.SelectedOrganizationId)[0]
    var guest:Dictionary=before.Organizations.filter(func(o):return o.Id!=owner.Id and o.ClubId==owner.ClubId)[0]
    var args:=OS.get_cmdline_user_args()
    var earned:=args.has("--art") or args.has("--joint")
    var days:Array=before.Fixtures.filter(func(f):return f.HomeClubId==owner.ClubId and f.Date>before.CurrentDate)
    days.sort_custom(func(a,b):return a.Date<b.Date)
    var game:String=days[0].Id
    if not await click("nav-matchday",true):return false
    if not await click(choose("Bookings, partners and designs for any fixture","Бронь, партнёры и эскизы по матчам"),false,true):return false
    if not await pick_terms("matchday-fixture-picker",game) or not await pick_terms("matchday-display-partner-picker",guest.Id):return false
    if not await pick_terms("matchday-layout-picker","coordinated-flags"):return false
    var notice:=node("joint-display-terms") as Label
    var text:=choose("Two days for flags ·","Флаги за два дня ·")
    if not check(notice!=null and (text in notice.text)==earned and notice.size.y<290 and
        choose("largest crew","самая большая команда") in notice.text,"Incorrect reference "+notice.text):return false
    if not await capture_folio("01-terms.png",notice) or not await click("matchday-choreography-commit",true):return false
    var answer:=await read_pointer_save()
    var paper:Dictionary=answer.ChoreographyProposals[-1]
    if not check(paper.FixtureId==game and (paper.get("Reference")!=null)==earned and
        answer.Transactions.size()==before.Transactions.size()+(2 if earned else 0) and
        answer.Choreographies.size()==before.Choreographies.size()+int(earned),"Unexpected order or payment"):return false
    if earned and not check(answer.FormatVersion==265 and paper.Reference.Value==before.Choreographies[0].Outcome.HistoryId,
        "Original performance lost"):return false
    if not await capture_folio("02-reply.png",notice) or not await reload_career():return false
    for d in 2:
        if not await click("campaign-advance-day",true):return false
    var settled:=await read_pointer_save()
    var shows:Array=settled.Choreographies.filter(func(c):return c.FixtureId==game)
    if not check(settled.ChoreographyProposals==answer.ChoreographyProposals and shows.size()==int(earned) and
        (not earned or shows[0].Outcome!=null and not shows[0].Outcome.PartnerParticipantIds.is_empty()),
        "Missing partner or rewritten decision"):return false
    if not await reload_career():return false
    return true
