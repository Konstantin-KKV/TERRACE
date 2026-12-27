extends "phase8_anniversary.gd"

func programme_key(key:Key,point:int=0)->void:
    var input:=InputEventKey.new()
    input.keycode=key
    input.unicode=point
    input.pressed=true
    root.push_input(input)
    input.pressed=false
    root.push_input(input)
    if point==0:
        for i in 3:await process_frame

func programme_text(key:String,words:String)->bool:
    var field:=node(key) as Control
    if not check(field!=null and field.is_visible_in_tree(),"Missing field "+key):return false
    field.grab_focus()
    await process_frame
    for point in words.to_utf32_buffer().to_int32_array():
        await programme_key(KEY_SPACE if point==32 else KEY_A,point)
    return check(field.get("text")==words,"Lost keystrokes on "+key)

func capacity(before:Dictionary)->bool:
    var owner:String=before.SelectedOrganizationId
    var poster:=OS.get_cmdline_user_args().has("--poster")
    var show:=OS.get_cmdline_user_args().has("--exhibit")
    var copies:=not show and not poster
    if not await charter():return false
    var options:=node("anniversary-programme") as OptionButton
    if not check(options!=null and options.item_count>=3,"No programme"):return false
    var target:=1 if copies else 2
    options.grab_focus()
    await process_frame
    await programme_key(KEY_SPACE)
    var popup:=options.get_popup()
    if not check(popup.visible,"Cannot open programme choices"):return false
    for i in options.item_count:
        if popup.get_focused_item()==target:break
        await programme_key(KEY_DOWN)
    await programme_key(KEY_ENTER)
    if not check(options.selected==target,"Wrong programme"):return false
    var title:=choose("Second platform","Вторая платформа")
    if copies:
        if not check(node("anniversary-Culture").disabled,"Blank issue allowed"):return false
        if not await programme_text("anniversary-title",title):return false
        if not await programme_text("anniversary-text",choose("Our first meeting was by the last train","Впервые собрались у последней электрички")):return false
    var proof:=node("anniversary-proof")
    if not check((proof!=null)==poster,"Print preview"):return false
    var edition:String=proof.get_meta("edition") if poster else ""
    if not await capture_folio("01-programme.png",node("anniversary-Culture")):return false
    if not await click("anniversary-Culture",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await charter():return false
    var booked:=read_slot()
    var cash:Dictionary=before.Organizations.filter(func(o):return o.Id==owner)[0]
    var rest:Dictionary=booked.Organizations.filter(func(o):return o.Id==owner)[0]
    var fee:=65 if copies else 45 if poster else 35
    var label:=node("anniversary-edition") as Label
    if not check(cash.Cash-rest.Cash==fee and label!=null and label.text.contains(choose("On the bill","В программе")),
        "Wrong charge or missing reservation"):return false
    if not await click("campaign-advance-week",true) or not await click("campaign-save-command",true):return false
    if not await reload_career() or not await charter():return false
    var after:=read_slot()
    var report:Array=after.History.filter(func(r):return r.Type=="AnniversaryEditionShown" and r.RestrictedTo==[owner])
    var final:=node("anniversary-edition") as Label
    if not check(report.size()==1 and report[0].Date==after.CurrentDate and final!=null and
        final.text.contains(choose("Presented","Показ состоялся")),"Lost presentation"):return false
    if not await capture_folio("02-presented.png",final):return false
    if poster:
        var year:=node("anniversary-imprint-year") as Label
        if not check(node("anniversary-proof").get_meta("edition")==edition and year!=null and
            year.text=="2027" and year.get_line_count()==1,"Changed edition or broken date line"):return false
    else:
        if copies and not check(final.text.contains(title),"Changed issue"):return false
        if not await click("anniversary-open",true):return false
        for frame in 8:await process_frame
        if not await capture("03-original.png"):return false
    print("GODOT ANNIVERSARY EDITION PASS ",fee," ",after.CurrentDate)
    return true
