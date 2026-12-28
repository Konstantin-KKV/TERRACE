extends "phase8_boycott_recovery.gd"

func capacity(before:Dictionary)->bool:
    if not await rules_view():return false
    var flags:=OS.get_cmdline_user_args()
    var hearing:Dictionary=before.ClubTransitions[0].AccessReviews.back()
    if "--open" in flags or "--paper" in flags:
        var open:bool="--open" in flags
        var link:String=hearing.Record.Value if open else hearing.Decision.Record.Value
        var key:=link.replace("-","")
        if open and not check(node("gate-audience")==null and hearing.Decision==null,"Future vote leaked"):return false
        if not await click("gate-paper",true):return false
        var opinion:=node("gate-editorial-"+key) as Label
        var note:=node("news-record-"+key) as Button
        var term:=choose("No result","Итог пока неизвестен") if open else choose("stayed away","не ходил")
        print("PAPER active ",key," note=",note!=null," opinion=",opinion!=null," matched=",opinion!=null and term in opinion.text)
        if opinion==null or note==null:await capture("no-note.png")
        if not check(note!=null and opinion!=null and term in opinion.text and
            choose("Editorial comment","Мнение редакции") in opinion.text and not term in note.text,
            "Editorial interpretation merged with formal ruling"):return false
        if not await capture_folio("01-paper.png",opinion):return false
        if not await click("news-record-"+key,true):return false
        if not check(node("archive-open-document").get_meta("history_id","")==key and before==await read_pointer_save(),
            "Opening source changed date or state"):return false
        print("GODOT READING PAPER PASS ",choose("EN","RU")," open=",open)
        return true
    var heard:=node("gate-audience") as Label
    if not check(heard!=null and heard.get_meta("direct")==2 and heard.get_meta("newcomers")==1,
        "Expected two witnesses and a new arrival"):return false
    if not await capture_folio("01-before.png",node("gate-room")):return false
    if not await click("gate-read",true):return false
    var filed:=await read_pointer_save()
    if not check(filed.FormatVersion==229 and filed.Transactions.back().Amount==-35 and node("gate-read")==null and
        filed.ClubTransitions==before.ClubTransitions,"Duplicate charge or ruling changed"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await rules_view():return false
    var roundtrip:=await read_pointer_save()
    print("GATE ",roundtrip.CurrentDate," direct=",node("gate-audience").get_meta("direct")," gate=",node("stand-reopening")!=null,
        " meeting=",filed.CommunityEvents.back().EventDate," met=",roundtrip.CommunityEvents.back().Outcome!=null)
    if not check(node("gate-audience").get_meta("direct")==3 and node("stand-reopening")==null,
        "Briefing opened the gate before the effective date"):return false
    if not await capture_folio("02-shared.png",node("gate-room")):return false
    if not await click("campaign-advance-week",true) or not await rules_view() or not desk(2):return false
    if not await click("stand-book",true) or not await click("campaign-advance-week",true):return false
    var after:=await read_pointer_save()
    if not await reload_career() or not await rules_view() or not desk(0):return false
    if not check(node("stand-book")==null and after==await read_pointer_save(),"Payment repeated"):return false
    if not await capture_folio("03-return.png",node("stand-reopening")):return false
    if not await click("gate-reading-proof",true):return false
    var receipt:Dictionary=after.History.filter(func(r):return r.Type=="ReadStadiumDecision")[0]
    if not check(node("archive-open-document").get_meta("history_id","")==receipt.Id.replace("-",""),"Wrong reading record"):return false
    print("GODOT READING PASS ",choose("EN","RU")," direct 2->3 waiting 2->0")
    return true
