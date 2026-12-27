extends "phase73_balance_route.gd"

func capacity(before:Dictionary)->bool:
    var spoken:=OS.get_cmdline_user_args().has("--spoken")
    if not await click("nav-group",true) or not await click("read-admissions",true):return false
    var names:=node("assembly-recruitment-list") as ItemList
    var dossier:=node("assembly-candidate-grounds") as Label
    if not check(names!=null and dossier!=null and names.item_count>1,"Missing application register"):return false
    if not check(names.item_count==7,"Pilot roster changed"):return false
    var words:={"Dmitri":"абонемента","Irina":"кассу","Nikita":"выездами","Sofia":"продуктов",
        "Timur":"копейки","Vera":"депо","Yuri":"микроавтобуса"}
    names.grab_focus()
    await priority_key(KEY_HOME)
    var target:=-1
    for i in names.item_count:
        if i>0:await priority_key(KEY_DOWN)
        if not check(names.is_selected(i),"Keyboard navigation skipped an application"):return false
        var first:=names.get_item_text(i).get_slice(" ",0)
        if first=="Nikita":target=i
        var line:=dossier.text
        if not check(first in words and ((words[first] in line and "«" in line and not "On record:" in line and
            not "How they came" in line and not "What they say" in line) if russian else
            ("On record:" in line and "How they came" in line and "What they say" in line)),"Missing biography in "+first+": "+line):return false
    if not check(target>=0,"No Nikita"):return false
    for i in range(names.item_count-1,target,-1):await priority_key(KEY_UP)
    var marker:=choose("spoke against","расходится")
    if not check("Nikita" in names.get_item_text(names.get_selected_items()[0]) and
        (marker in dossier.text)==spoken and before==await read_pointer_save(),"Private view leaked or selection changed the world"):return false
    if not await capture_folio("01-grounds.png",dossier) or not await click("assembly-nominate-candidate",true):return false
    var after:=await read_pointer_save()
    if not check(after.MembershipCandidacies.size()==1 and after.MembershipCandidacies[0].CharacterId.ends_with("000005") and
        (marker in dossier.text)==spoken,"Nomination refused or dossier changed"):return false
    if not await capture_folio("02-nominated.png",dossier) or not await reload_career():return false
    if not check(after==await read_pointer_save(),"Nomination changed on reload"):return false
    print("GODOT STAND PRIORITIES PASS ",root.size," spoken=",spoken)
    return true

func priority_key(code:Key)->void:
    var event:=InputEventKey.new()
    event.keycode=code
    event.pressed=true
    root.push_input(event)
    event.pressed=false
    root.push_input(event)
    for frame in 4:await process_frame
