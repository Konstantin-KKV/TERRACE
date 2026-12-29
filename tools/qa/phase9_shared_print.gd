extends "phase8_disclosure_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var prior:=flags.has("--prior")
    var ready:bool=not prior and before.Choreographies.size()==2
    if not await open_local_plate():return false
    if find_button("motif-Submit",true) and not await click("motif-Submit",true):return false
    var vote:=find_button("motif-AsDrawn",true)
    if not check(vote and not vote.disabled,"No unsigned artwork vote"):return false
    var work:=find_button("motif-carried-together",true)
    if not check((work!=null)==ready,"Missing or spurious shared work"):return false
    if not await capture_folio("01-terms.png",vote):return false
    if flags.has("--source"):
        if not await click("motif-carried-together",true):return false
        for i in 12:await process_frame
        var opened:=node("archive-open-document")
        if not check(opened and opened.get_meta("history_id")==before.Choreographies.back().Outcome.HistoryId.replace("-",""),
            "Wrong performance record"):return false
        if not await capture_folio("02-source.png",opened):return false
        print("GODOT SHARED PRINT SOURCE PASS ",root.size)
        return true
    if not await click("motif-AsDrawn",true):return false
    var book:=await read_pointer_save()
    var record:Dictionary=book.MotifReviews.back()
    var actor:String=before.PersonalCareer.CharacterId.Value
    var support:=0
    for voice in record.Voices:
        if voice.Position==0:support+=int(voice.Weight)
        if voice.Voter.Value==actor and not check(voice.Position==1,"Player position silently changed"):return false
    var pay:=node("matchday-choreography-commit") as Button
    print("SHARED VOTE ",support,"/",record.Required," day=",record.Day," pay=",pay and not pay.disabled)
    if not check(record.Motion==1 and support==(3 if ready else 2) and record.Required==3 and pay and
        pay.disabled!=ready and book.Transactions==before.Transactions and book.CharacterBeliefs==before.CharacterBeliefs and
        book.PersonalCareer==before.PersonalCareer,"Wrong terms or altered opinion"):return false
    if not await capture_folio("02-vote.png",node("motif-hearing")):return false
    if ready:
        if not await click("matchday-choreography-commit",true):return false
        book=await read_pointer_save()
        var order:Dictionary=book.Choreographies.back()
        if not check(book.Transactions.size()==before.Transactions.size()+1 and book.Choreographies.size()==3 and
            order.Design.PreparationDays==1 and order.FixtureId==record.Fixture.Value and
            order.TransactionId==book.Transactions.back().Id,"Expected one exact next-day order"):return false
    else:
        if not await click("motif-Programme",true):return false
        pay=node("matchday-choreography-commit")
        book=await read_pointer_save()
        if not check(pay and pay.disabled and book.MotifReviews.back().Motion==2 and
            book.Transactions==before.Transactions,"Programme bypassed extra day"):return false
    if not await capture("03-order.png"):return false
    if ready:
        if not check(book.FormatVersion==318 and record.has("Reprint") and
            record.Reprint.Earlier.Value==before.Choreographies.front().Outcome.HistoryId and
            record.Reprint.Explained.Value==before.Choreographies.back().Outcome.HistoryId and
            record.Reprint.Returning.size()==1 and record.Reprint.Returning[0].Value!=actor and
            book.Transactions.back().Amount==-72,"Missing carrier or exact receipt"):return false
        if not await click("campaign-advance-day",true):return false
        for i in 12:await process_frame
        var shown:=await read_pointer_save()
        var outcome:Dictionary=shown.Choreographies.back().get("Outcome",{})
        if not check(shown.CurrentDate=="2026-09-04" and outcome.get("Result")==2 and
            record.Reprint.Returning[0].Value in outcome.OrganizerParticipantIds and
            shown.MotifReviews==book.MotifReviews and shown.CharacterBeliefs==book.CharacterBeliefs and
            shown.Transactions.filter(func(t):return t.Id==book.Transactions.back().Id).size()==1,
            "The supported print did not reach the stand intact"):return false
        if not await capture("04-performance.png"):return false
        var minute:=find_button("home-display-repeat",true)
        var entries:Array=shown.History.filter(func(h):return h.Type=="LocalPrintHearing")
        if not check(minute and not entries.is_empty() and minute.get_meta("history_id")==entries.back().Id.replace("-","") and
            "Tomás Cabrera" in minute.tooltip_text,"Missing or wrong repeat credit"):return false
        if not await click("home-display-repeat",true):return false
        for i in 12:await process_frame
        var report:=node("archive-open-document")
        if not check(report and report.get_meta("history_id")==entries.back().Id.replace("-",""),"Wrong vote source"):return false
        if not await capture_folio("05-minutes.png",report):return false
        var first:=find_button("archive-plate-earlier",true)
        var note:=find_button("archive-plate-programme",true)
        if not check(first and note,"Missing previous performances"):return false
        var earlier:=flags.has("--earlier")
        if not await click("archive-plate-earlier" if earlier else "archive-plate-programme",true):return false
        for i in 12:await process_frame
        var link:String=record.Reprint.Earlier.Value if earlier else record.Reprint.Explained.Value
        if not check(report.get_meta("history_id")==link.replace("-",""),"Wrong historical link from vote"):return false
        if not await capture_folio("06-show.png",report):return false
        book=shown
    if not await reload_career() or not check(book==await read_pointer_save(),"Decision changed on load"):return false
    print("GODOT SHARED PRINT PASS ",root.size," carried=",ready," orders=",book.Choreographies.size())
    return true
