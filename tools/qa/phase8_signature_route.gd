extends "phase8_press_route.gd"

func ink_before() -> bool:
    if not await click("read-personal-profile",true):return false
    var selector := current_scene.find_child("signature-source-Stand",true,false) as Button
    var audience := current_scene.find_child("signature-audience",true,false) as Button
    if not check(selector != null and audience != null and not audience.button_pressed,"Incorrect default or missing stamp"):return false
    if not await click("signature-source-Stand",true) or not await click("signature-audience",true):return false
    if not await capture("02a-name.png") or not await click("career-identity-save",true):return false
    var slot := await read_pointer_save()
    var changes: Array = slot.PersonalCareer.get("Names",[])
    return check(changes.size()==1 and changes[0].Public and changes[0].Source != null and slot.FormatVersion==53,"No signed consent for earned name")

func ink_after(stored: Dictionary) -> bool:
    if not check(stored.get("Byline")==choose("Front Row","Первый ряд"),"Wrong signature on draft"):return false
    if not await click("read-personal-profile",true) or not await click("signature-audience",true):return false
    if not await click("career-identity-save",true) or not await capture("02b-private.png"):return false
    var slot := await read_pointer_save()
    var changes: Array = slot.PersonalCareer.get("Names",[])
    if not check(changes.size()==2 and not changes[1].Public and changes[1].Source==changes[0].Source,"Lost previous signature or source"):return false
    return check(slot.PersonalCareer.Press.Reports[0].Byline==stored.Byline,"Rewrote a draft after privacy change")
