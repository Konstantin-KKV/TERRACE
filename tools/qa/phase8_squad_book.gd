extends "phase8_platform_route.gd"

func contribution(before:Dictionary)->bool:
    var words := choose("First summer","Первое лето")
    if not await click("read-shirt-counter",true) or not await click("shirt-choice-MatchWorn",true):return false
    if not await click("kit-check",true) or not await click("kit-player",true):return false
    var memory := node("sport-memory") as LineEdit
    if not check(memory != null and node("sport-memory-remove") == null,"No private memory field"):return false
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
    if not check(memory.text == words,"Private memory lost"):return false
    if not await click("sport-memory-save",true) or not await capture("01-follow.png"):return false
    var held := await read_pointer_save()
    var person:Dictionary = held.PersonalCareer.KitReports[0]
    var entry:Dictionary = held.PersonalCareer.SportingMemories[0]
    if not check(entry.Figure.Id == person.Player.Id and entry.Source == person.Record and entry.Note == words
        and held.Transactions == before.Transactions and not held.PersonalCareer.has("Sport"),
        "Incorrect source or charged favourite"):return false
    if not await reload_career() or not await click("read-day",true):return false
    var interest := platform_control("fixture-player-interest")
    if not check(interest != null and (interest as Button).text.contains(choose("not confirmed","неизвестен")),
        "Wrong forecast before a team sheet exists"):return false
    if not await capture_folio("02-interest.png",interest) or not await click("fixture-player-interest",true):return false
    if not check((node("sport-memory") as LineEdit).text == words,"Changed notebook after reload"):return false
    if not await click("sport-book-history",true) or not await click("sport-memory-result",true):return false
    if not check(current_record() == person.Record.Value,"Another squad record opened"):return false
    if not await capture("03-proof.png") or not await click("read-sport",true):return false
    if not await click("sport-book",true) or not await click("sport-memory-remove",true):return false
    if not await click("read-day",true):return false
    if not check(platform_control("fixture-player-interest") == null,"Removed player still highlighted"):return false
    var after := await read_pointer_save()
    if not check(after.PersonalCareer.SportingMemories.size() == 2 and after.PersonalCareer.SportingMemories[0] == entry
        and not after.PersonalCareer.SportingMemories[1].Following and after.Transactions == before.Transactions,
        "An old note or account changed"):return false
    print("SQUAD BOOK ",person.Player.Number," ",person.Played)
    return true
