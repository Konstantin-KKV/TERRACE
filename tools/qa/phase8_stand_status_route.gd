extends "phase73_balance_route.gd"

func capacity(_before:Dictionary)->bool:
    if not await click("nav-group",true) or not await click("council-open-roll",true):return false
    for frame in 8:await process_frame
    var active:=OS.get_cmdline_user_args().has("--active")
    var label:=node("stand-current") as Label
    var opening:=node("stand-verdict") as Label
    var expected:=choose("Back in the stand","Группа на трибуне") if active else choose("New group","Новая группа")
    if not check(label!=null and label.text.begins_with(expected),"Attendance state after reload"):return false
    if not check((node("stand-first-season")==null)==active,"First-season conditions"):return false
    if not check(opening!=null and opening.text.begins_with(choose("At the opening","На старте"))==active,"Opening vs current report"):return false
    if not await capture_folio("01-status.png",label):return false
    print("GODOT STAND ACTIVITY PASS ",label.text)
    return true
