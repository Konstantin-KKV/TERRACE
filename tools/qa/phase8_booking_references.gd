extends "phase8_programme_order.gd"

func capacity(before:Dictionary)->bool:
    if not await page():return false
    var days:=platform_control("community-programme-days") as SpinBox
    if not check(days!=null,"Missing calendar"):return false
    days.value=6
    for frame in 7:await process_frame
    var people:=platform_control("programme-volunteer") as OptionButton
    if not check(people!=null,"Missing eligible coordinators"):return false
    for i in people.item_count:
        if "Fyodor" in people.get_item_text(i):
            people.select(i)
            people.item_selected.emit(i)
            break
    for frame in 7:await process_frame
    var folder:=platform_control("proposed-book") as FoldableContainer
    if not check(folder!=null and "Fyodor" in people.text,"Two credited shifts did not enable a booking"):return false
    folder.folded=false
    for frame in 7:await process_frame
    var line:=platform_control("proposed-balance")
    var expected:={"Art":0,"Coordination":2,"Aid":1,"Sport":1,"Reliability":2,"Absent":0}
    if not check(line!=null,"Missing work breakdown"):return false
    for field in expected:
        if not check(int(line.get_meta(field,-1))==expected[field],"Incorrect "+field+" record"):return false
    var links:Array=[]
    for i in 3:
        var ref:=platform_control("proposed-proof-"+str(i))
        if not check(ref!=null and ref.size.x>65,"Invisible reference button"):return false
        links.append(ref.get_meta("source"))
    if not await capture_folio("01-reference.png",line):return false
    if OS.get_cmdline_user_args().has("--proof"):
        var n:=2 if OS.get_cmdline_user_args().has("--visit") else 0
        if not await click("proposed-proof-"+str(n),true):return false
        for frame in 8:await process_frame
        var paper:=platform_control("archive-open-document")
        if not check(paper!=null and paper.get_meta("history_id","")==links[n],"Wrong project"):return false
        if not await capture_folio("02-proof.png",paper):return false
        return check(before==await read_pointer_save(),"Looking at proof changed the campaign")
    if not await click("programme-delegate",true):return false
    var signed:=await read_pointer_save()
    var order:Dictionary=signed.ProgrammeOrders[0]
    var refs:Dictionary=order.References
    if not check(signed.FormatVersion==282 and order.Answer==null and signed.Transactions==before.Transactions and
        links==[refs.First.Value.replace("-",""),refs.Last.Value.replace("-",""),refs.Practice.Value.replace("-","")],
        "Wrong approval or extra money spent"):return false
    if not await reload_career() or not check(signed==await read_pointer_save(),"Order changed"):return false
    if not await click("campaign-advance-day",true) or not await page():return false
    var paid:=await read_pointer_save()
    var answer:Dictionary=paid.ProgrammeOrders[0].Answer
    if not check(answer.Reply==0 and paid.CommunityEvents.back().Id==answer.Booking.Value and
        paid.CommunityEvents.back().Cost==35 and paid.ProgrammeOrders[0].References==refs,
        "Expected a single new local reading"):return false
    var receipt:=platform_control("filed-book") as FoldableContainer
    if not check(receipt!=null,"References lost after the handoff"):return false
    receipt.folded=false
    for frame in 6:await process_frame
    if not await capture_folio("02-confirm.png",platform_control("filed-balance")):return false
    for day in 5:
        if not await click("campaign-advance-day",true):return false
    var done:=await read_pointer_save()
    var review:Dictionary=done.CommunityEvents.filter(func(e):return e.Id==answer.Booking.Value)[0]
    if not check(review.Outcome!=null and order.Worker.Value in review.Outcome.Participants and
        done.Transactions.filter(func(t):return t.Id==review.TransactionId and t.Amount==-35).size()==1,
        "Wrong payment or organiser absent"):return false
    if not await reload_career():return false
    return check(done==await read_pointer_save(),"Lost the finished order")
