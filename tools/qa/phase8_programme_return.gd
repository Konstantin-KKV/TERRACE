extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var flags:=OS.get_cmdline_user_args()
    var kind:=2 if flags.has("--cup") else (1 if flags.has("--drive") else 0)
    if not await click("nav-culture",true) or not await click("read-programme",true):return false
    var selector:=node("community-programme-kind") as OptionButton
    if not check(selector!=null and selector.item_count>=3,"Missing community programme selector"):return false
    selector.select(kind)
    selector.item_selected.emit(kind)
    for frame in 6:await process_frame
    var quote:=node("community-forecast") as Label
    if not check(quote!=null and choose("Lead here","Здесь ведёт") in quote.text,"Missing earned host"):return false
    if not await capture_folio("01-forecast.png",quote) or not await click("community-reserve",true):return false
    if not await click("campaign-save-command",true) or not await reload_career():return false
    var paid:=read_slot()
    var choice:Array=paid.History.filter(func(r):return r.Type=="ProgrammeReturnChoice")
    if not check(choice.size()==1 and paid.CommunityEvents.size()==before.CommunityEvents.size()+1,
        "Expected exactly one booked choice"):return false
    var selected:Dictionary=paid.CommunityEvents.filter(func(e):return e.Id==choice[0].RelatedEntityIds[1])[0]
    var learning:Dictionary=paid.History.filter(func(r):return r.Id==choice[0].RelatedEntityIds[2])[0]
    if not check(selected.Kind==kind and selected.get("Outcome")==null and choice[0].RelatedEntityIds[3]==
        learning.RelatedEntityIds[5 if kind==0 else 4],"Incorrect presenter or premature verdict"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await click("nav-culture",true) or not await click("read-programme",true):return false
    var after:=read_slot()
    if not check(after.History.filter(func(r):return r.Type=="ProgrammeReturnMet" and r.RelatedEntityIds[3]==choice[0].RelatedEntityIds[3]).size()==1 and
        after.Transactions.filter(func(t):return t.Id==selected.TransactionId and t.Amount==-selected.Cost).size()==1,
        "Unexpected attendance, change of host or duplicate payment"):return false
    var receipt:=node("community-artifact-note") as Label
    if not check(receipt!=null and choose("trust +2","доверие +2") in receipt.text,"Missing joint credit in the collection"):return false
    if not await capture_folio("02-programme.png",receipt):return false
    print("GODOT RETURNING HOST PASS kind=",kind," cost=",selected.Cost)
    return true
