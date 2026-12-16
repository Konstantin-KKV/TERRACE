extends "phase8_sport_route.gd"

# Inherit the real two training sessions, withdrawal, tournament, payment and first reload.
func play_cup() -> bool:
    if not await super.play_cup():return false
    var initial := await read_pointer_save()
    var result: Dictionary = initial.PersonalCareer.Sport[4]
    if not await click("read-sport",true) or not await click("sport-book",true):return false
    var original := node("sport-book-result")
    if not check(original!=null and original.get_meta("source")==result.Record.Value,"Expected an actual placement player"):return false
    var memory := node("sport-memory") as LineEdit
    var words := choose("The last game together","Решающий матч")
    memory.grab_focus()
    for i in words.length():
        var key := InputEventKey.new()
        key.unicode = words.unicode_at(i)
        key.pressed = true
        root.push_input(key)
        key = key.duplicate()
        key.pressed = false
        root.push_input(key)
    await process_frame
    if not check(memory.text==words,"Personal memory lost"):return false
    if not await click("sport-memory-save",true):return false
    if not await capture("12-sports-book.png"):return false
    var held := await read_pointer_save()
    var notes: Array = held.PersonalCareer.get("SportingMemories",[])
    if not check(held.FormatVersion==72 and notes.size()==1 and notes[0].Source.Value==result.Record.Value and
        notes[0].Figure.Id==result.Round.Partners.First.Value and notes[0].Note==words and
        held.PersonalCareer.Sport==initial.PersonalCareer.Sport and held.Transactions==initial.Transactions,
        "Wrong person, source or unexpected cost"):return false
    if not await reload_career() or not await click("read-annual",true):return false
    var source := node("sport-season-source")
    if not check(source!=null and source.get_meta("source")==result.Record.Value,"Season link lost"):return false
    if not await capture("13-annual.png") or not await click("sport-season-source",true):return false
    if not check(current_record()==result.Record.Value and node("sport-table")!=null,"Wrong final from season"):return false
    if not await click("read-sport",true) or not await click("sport-book",true):return false
    if not check((node("sport-memory") as LineEdit).text==words,"Stale personal notebook"):return false
    if not await click("sport-book-history",true):return false
    if not check(node("sport-private-copy")!=null and (node("sport-private-copy") as Label).text==words,"History lost private note"):return false
    if not await capture("14-memory.png") or not await click("sport-memory-result",true):return false
    if not check(current_record()==result.Record.Value,"Memory opened wrong receipt"):return false
    if not await click("read-sport",true) or not await click("sport-book",true):return false
    if not await click("sport-memory-remove",true):return false
    var withdrawn := await read_pointer_save()
    if not check(withdrawn.PersonalCareer.SportingMemories.size()==2 and
            not withdrawn.PersonalCareer.SportingMemories[1].Following and
            withdrawn.PersonalCareer.SportingMemories[0]==notes[0],"Withdrawal erased history"):return false
    if not await reload_career() or not await click("read-annual",true):return false
    if not check(node("sport-season-source")==null,"Withdrawn entry still active"):return false
    print("GODOT SPORTING FAVOURITES PASS ",choose("EN","RU")," ",root.size," chosen player, dated note, yearbook, two reloads, withdrawal")
    return true
