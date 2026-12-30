extends "home_order_tradeoff_route.gd"

func key_on(target:Window, code:Key, rune:=0)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.pressed=down
        event.keycode=code
        event.unicode=rune if down else 0
        if down and target!=root and not target.has_focus():fail("Lost subwindow focus")
        root.push_input(event,true)
        await process_frame
    for i in 4:await process_frame

func open_paper(field:OptionButton, pointer:bool)->bool:
    var scroll:=named("campaign-scroll") as ScrollContainer
    scroll.ensure_control_visible(field)
    for i in 6:await process_frame
    if pointer:
        var pt:=field.get_global_rect().get_center()
        var motion:=InputEventMouseMotion.new()
        motion.position=pt
        root.push_input(motion,true)
        await process_frame
        for down in [true,false]:
            var event:=InputEventMouseButton.new()
            event.button_index=MOUSE_BUTTON_LEFT
            event.position=pt
            event.pressed=down
            root.push_input(event,true)
            await process_frame
    else:
        field.grab_focus()
        await key_on(root,KEY_SPACE)
    var menu:=field.get_popup()
    for i in 30:
        if menu.visible and menu.has_focus():break
        await process_frame
    if not menu.visible or not menu.has_focus() or not menu.allow_search:return fail("Popup or search unavailable "+field.name)
    var rect:=Rect2i(menu.position,menu.size)
    var extent:=Rect2i(Vector2i.ZERO,Vector2i(root.get_visible_rect().size))
    print("POPUP ",field.name," ",rect," in ",extent)
    if not extent.encloses(rect):return fail("Menu outside client")
    await RenderingServer.frame_post_draw
    if root.get_texture().get_image().save_png(capture_dir.path_join(field.name+".png"))!=OK:return fail("Capture")
    return true

func probe_opening_terms()->bool:
    root.gui_embed_subwindows=true
    if not await action("hq-priority-home") or not await action("room-open-fixture-plan") or not await enter_order_book():return false
    var first:=await read_saved()
    var field:=named("matchday-layout-picker") as OptionButton
    var game_list:=named("matchday-fixture-picker") as OptionButton
    if not await open_paper(field,false):return false
    var menu:=field.get_popup()
    var target:=caption("Card stripes","Полосы из карточек")
    await key_on(menu,KEY_G if ru else KEY_C,target.to_lower().unicode_at(0))
    print("prefix 1 ",menu.get_focused_item()," ",menu.get_item_text(1)," ",menu.search_bar_enabled)
    await key_on(menu,KEY_J if ru else KEY_A,target.to_lower().unicode_at(1))
    print("prefix 2 ",menu.get_focused_item()," ",menu.get_item_text(1)," ",menu.search_bar_enabled)
    if menu.get_focused_item()<0 or menu.get_item_text(menu.get_focused_item())!=target:return fail("Live prefix search")
    await key_on(menu,KEY_ENTER)
    if field.text!=target or field.tooltip_text!=target or menu.visible or not field.has_focus():return fail("Selection/focus mismatch")
    var stored:=game_list.text
    if not await open_paper(game_list,true):return false
    await key_on(game_list.get_popup(),KEY_DOWN)
    await key_on(game_list.get_popup(),KEY_ESCAPE)
    if game_list.text!=stored or not game_list.has_focus() or game_list.get_popup().visible:return fail("Escape changed fixture or lost focus")
    if not await action("home-order-defer"):return false
    if await read_saved()!=first:return fail("Viewing a proposal mutated the world")
    print("NATIVE PICKER PASS ",target," ",root.size," ",root.content_scale_factor)
    quit()
    return false
