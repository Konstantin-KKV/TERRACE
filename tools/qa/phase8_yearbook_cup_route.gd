extends "phase8_sport_route.gd"

func play_cup() -> bool:
    if not await super.play_cup(): return false
    var state := await read_pointer_save()
    var semi: Dictionary = state.PersonalCareer.Sport[3].Round.Partners
    var game: Dictionary = state.PersonalCareer.Sport[4]
    var team: Dictionary = game.Round.Partners
    var earlier := []
    for id in [semi.First.Value,semi.Second.Value]:
        if id!=team.First.Value and id!=team.Second.Value: earlier.append(id)
    if not await click("read-annual",true):return false
    var receipt := find_button("honours-contribution",true)
    if not check(receipt!=null and receipt.get_meta("source")==game.Record.Value and node("honours-partners")!=null,
            "The annual cup record is missing the actual placing game"):return false
    if not check((node("honours-qualifiers")!=null)==(earlier.size()>0),"Wrong semifinal attribution"):return false
    if not await capture("11-yearbook.png") or not await click_button(receipt):return false
    if not check(current_record()==game.Record.Value,"Annual honours opened the wrong cup record"):return false
    if not await capture("12-source.png"):return false
    print("GODOT CUP CREDIT PASS ",choose("EN","RU")," ",root.size," place=",int(game.Round.Place)," semifinal-only=",earlier.size())
    return true
