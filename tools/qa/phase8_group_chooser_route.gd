extends "phase73_balance_route.gd"

func press_menu(menu:PopupMenu,code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=code
        event.pressed=down
        if menu.is_embedded():root.push_input(event,true)
        else:menu.push_input(event,true)
        await process_frame

func capacity(before:Dictionary)->bool:
    var picker:=node("campaign-group") as OptionButton
    if not check(picker!=null and picker.visible and picker.item_count>=2,"Missing group chooser"):return false
    var names:Array[String]=[]
    for i in picker.item_count:names.append(picker.get_item_text(i))
    var north:=names.find("North Stand Collective")
    var rail:=names.find("Railway Terrace Group")
    if not check(north>=0 and rail>=0 and picker.selected==north,"Wrong starting organizations"):return false
    var other:String=picker.get_item_metadata(rail)
    var menu:=picker.get_popup()
    for change in [false,true]:
        for i in 90:
            var turn:=node("paper-curl")
            if root.has_focus() and (turn==null or not turn.visible):break
            await process_frame
        picker.grab_focus()
        for i in 5:await process_frame
        if not check(picker.has_focus(),"Keyboard focus missing before opening the chooser"):return false
        await step(KEY_SPACE)
        for i in 32:
            if menu.visible and menu.has_focus():break
            await process_frame
        for i in 6:await process_frame
        if not check(menu.visible,"Chooser did not open"):return false
        var left:=menu.get_item_text(north)
        var right:=menu.get_item_text(rail)
        print("ORGANIZATIONS ",left," | ",right," width=",menu.size.x," embedded=",menu.is_embedded())
        if not check(choose("Neutral stand","Нейтралитет") in left and "Red Stars" in left and
            choose("Independent organization","Самостоятельность группы") in right and
            choose("Home 1","Дома 1") in menu.get_item_tooltip(north) and
            "Red Stars" in right and not "620" in right and not "700" in right,"Incorrect terms or hidden figures"):return false
        if not change:
            if menu.is_embedded():
                if not await capture("01-chooser.png"):return false
            else:
                await RenderingServer.frame_post_draw
                if not check(menu.get_texture().get_image().save_png(OS.get_environment("TERRACE_CAPTURE_DIR").path_join("01-chooser.png"))==OK,"No window image"):return false
            await press_menu(menu,KEY_ESCAPE)
        else:
            for i in picker.item_count+2:
                if menu.get_focused_item()==rail:break
                await press_menu(menu,KEY_DOWN if menu.get_focused_item()<rail else KEY_UP)
            if not check(menu.get_focused_item()==rail,"Cannot reach second group"):return false
            await press_menu(menu,KEY_ENTER)
        for i in 16:await process_frame
        if not check(not menu.visible and picker.selected==(rail if change else north),"Wrong selection after closing visible=%s selected=%d change=%s"%[menu.visible,picker.selected,change]):return false
        for i in names.size():
            if not check(picker.get_item_text(i)==names[i],"Popup changed the closed group names"):return false
    if not await click("campaign-save-command",true):return false
    var saved:=await read_pointer_save()
    if not check(saved.SelectedOrganizationId==other and saved.PolicyDisputes==before.PolicyDisputes and
        saved.History==before.History and saved.Organizations==before.Organizations and saved.Transactions==before.Transactions,
        "Comparison or group switch wrote an event or changed the club"):return false
    if not await reload_career() or not check(saved==await read_pointer_save(),"Reload lost the selection"):return false
    if not await capture("02-selected.png"):return false
    print("GODOT GROUP CHOOSER PASS ",root.size," clubs=1 groups=2")
    return true
