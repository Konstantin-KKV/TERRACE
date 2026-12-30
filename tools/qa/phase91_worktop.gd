extends "workshop_transforms_route.gd"

func frames()->void:
    for frame in 8:await process_frame

func percent(ctrl:Control)->float:
    var rect:=root.get_visible_rect()
    var clip:=rect.intersection(named("campaign-scroll").get_global_rect())
    return 100*clip.intersection(ctrl.get_global_rect()).get_area()/rect.get_area()

func press_code(key:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=key
        event.pressed=down
        root.push_input(event,true)
        await process_frame

func exercise()->void:
    if not await activate(named("nav-culture")):return
    await frames()
    var canvas:=named("design-canvas")
    var pane:=named("design-bench")
    var window:=named("campaign-scroll").get_global_rect()
    var clips:=window.intersection(canvas.get_global_rect())
    var pixels:Rect2=canvas.get_meta("print_rect",Rect2())
    pixels.position+=canvas.global_position
    var field:=percent(canvas.get_parent().get_parent().get_parent())
    print("P91 COVERAGE paper=%.2f canvas=%.2f central=%.2f bench=%.2f screen=" % [
        100*clips.intersection(pixels).get_area()/root.get_visible_rect().get_area(),
        percent(canvas),field,percent(pane)],root.size," canvas=",canvas.get_global_rect())
    if not await desk_photo("01-workbench"):return
    var reference:=OS.get_cmdline_user_args().has("--reference")
    if not reference:
        for key in ["design-view-stage","design-view-estimate","design-layer-undo","design-layer-redo",
            "design-layer-add","design-inspect","design-save","workshop-tool"]:
            var item:=named(key)
            if not expect(item and item.is_visible_in_tree() and window.grow(1).encloses(item.get_global_rect()),
                "Essential action outside viewport "+key):return
    var starter:="design-club-print"
    if "--station" in OS.get_cmdline_user_args():starter="design-template-station"
    if "--lamps" in OS.get_cmdline_user_args():starter="design-template-floodlights"
    if not reference:
        for id in ["design-template-station","design-template-floodlights"]:
            var entry:=named(id) as Button
            if not expect(entry and entry.is_visible_in_tree() and not entry.disabled and
                entry.icon and not entry.text.is_empty() and window.grow(1).encloses(entry.get_global_rect()),
                "No labelled template "+id):return
    if not await click_command(starter):return
    await frames()
    var layers:=named("design-layers") as ItemList
    var count:=layers.item_count
    var selected:=layers.get_selected_items()
    var name_input:=named("design-name-input") as LineEdit
    var draft:=name_input.text
    if not expect(count>1 and not selected.is_empty(),"No editable starter"):return
    if not expect(layers.is_visible_in_tree() and window.grow(1).encloses(layers.get_global_rect()),"Layer stack clipped"):return
    if not reference:
        var tools:=named("workshop-tool") as OptionButton
        var tabs:=named("workshop-tabs") as TabContainer
        if not expect(tools and tools.item_count==5 and not tabs.tabs_visible,"Missing workshop selector"):return
        for index in [1,2,3,4,0]:
            if not await activate(tools):return
            await frames()
            var popup:=tools.get_popup()
            if not expect(popup.visible,"Tool menu did not open"):return
            if index==0:
                for up in 4:await press_code(KEY_UP)
            else:await press_code(KEY_DOWN)
            await press_code(KEY_ENTER)
            await frames()
            if not expect(tabs.current_tab==index and tools.selected==index and
                tabs.get_current_tab_control().is_visible_in_tree(),"Failed to reach tool "+str(index)+" saw "+str(tabs.current_tab)):return
        if not expect(layers.item_count==count and layers.get_selected_items()==selected and name_input.text==draft,
            "Switching tools changed draft"):return
    if not await desk_photo("02-layers"):return
    if not reference:
        for id in ["design-layer-rotate","design-layer-opacity","design-sector-proof-wide","design-sector-proof-lens",
            "design-inspect","design-print-match","design-print-deadline","design-run-study","design-away-study"]:
            var action:=named(id)
            if not expect(action and action.is_visible_in_tree() and window.grow(1).encloses(action.get_global_rect()),
                "Control outside active workbench "+id+" "+str(action.get_global_rect())+" in "+str(window)):return
    if not await click_command("design-inspect"):return
    await frames()
    var modal:=game.find_child("design-inspection",true,false) as Window
    if not expect(modal and modal.visible and modal.is_ancestor_of(named("design-sector-proof")),"Missing actual projection"):return
    if not await desk_photo("03-proof"):return
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=KEY_ESCAPE
        event.pressed=down
        # Dispatch to the root, as a keyboard event would reach the embedded window.
        root.push_input(event,true)
        if not is_instance_valid(modal):break
    await frames()
    print("P91 BACK modal=",is_instance_valid(modal) and modal.visible," name=",name_input.text==draft,
        " count=",layers.item_count," selection=",selected==layers.get_selected_items()," focus=",root.gui_get_focus_owner())
    if not expect((not is_instance_valid(modal) or not modal.visible) and name_input.text==draft and
        layers.item_count==count and selected==layers.get_selected_items() and root.gui_get_focus_owner()==named("design-inspect"),
        "Inspection changed name, selection, layer count or focus"):return
    if not await activate(named("design-layer-undo")):return
    await frames()
    if not expect(layers.item_count<count,"Preview destroyed undo history") or not await activate(named("design-layer-redo")):return
    await frames()
    if not expect(layers.item_count==count and name_input.text==draft,"Could not restore real layers"):return
    if not await click_command("design-view-stage"):return
    await frames()
    if not await desk_photo("04-stage") or not await click_command("design-view-sketch"):return
    await frames()
    if not expect(canvas.is_visible_in_tree() and layers.item_count==count,"Stage exit lost work"):return
    if not await desk_photo("05-return"):return
    print("P91 WORKTOP PASS ",root.size," layers=",count," selected=",selected)
