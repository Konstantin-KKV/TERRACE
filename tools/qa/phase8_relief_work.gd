extends "phase8_vacancy_ballot.gd"

func read_shift(file:String,expected:String)->bool:
    if not await click("nav-group",true):return false
    var book:=node("group-register") as FoldableContainer
    if not check(book!=null,"Missing group register"):return false
    book.folded=false
    for frame in 4:await process_frame
    if not await click("group-register-page-0",true):return false
    var label:=node("group-shift-30000000000000000000000000000001") as Label
    if not check(label!=null and label.text.contains("Mikhail Orlov") and label.text.contains(expected) and
        not label.text.contains("6.00"),"Wrong date, worker or private salary visible"):return false
    return await capture_folio(file,label)

func capacity(before:Dictionary)->bool:
    var moved:=OS.get_cmdline_user_args().has("--moved")
    if not await read_shift("01-booked.png",choose("Booked for work","Назначена смена")):return false
    if not await click("campaign-advance-day",true) or not await click("campaign-save-command",true):return false
    if not await reload_career():return false
    var expected:=choose("Shift cancelled","Смена отменена") if moved else choose("Shift completed","Смена отработана")
    if not await read_shift("02-shift.png",expected):return false
    var after:=read_slot()
    var who:="30000000-0000-0000-0000-000000000001"
    var result:Array=after.History.filter(func(r):return r.Type in ["LocalReliefWorked","LocalReliefReleased"] and r.RelatedEntityIds[0]==who)
    if not check(result.size()==1 and result[0].RestrictedTo==[] and
        (result[0].Type=="LocalReliefReleased")==moved and before.PersonalCareer.Commitments==after.PersonalCareer.Commitments,
        "Release, payment or pre-existing commitments changed"):return false
    print("GODOT RELIEF WORK PASS moved=",moved," ",after.CurrentDate)
    return true
