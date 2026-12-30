extends "phase9_month.gd"

func spellings()->bool:
    if not await use("nav-group") or not await use("read-constitution"):return false
    var names:=view("assembly-member-list") as ItemList
    var search:=view("assembly-member-search") as LineEdit
    if not need(names!=null and search!=null,"Missing roster or filter"):return false
    for alias in ["kArIm","кАрИм"]:
        search.grab_focus()
        search.select_all()
        await key(KEY_BACKSPACE)
        for letter in alias:
            var e:=InputEventKey.new()
            e.keycode=letter.to_upper().unicode_at(0)
            e.unicode=letter.unicode_at(0)
            e.pressed=true
            root.push_input(e,true)
            await process_frame
        if not need(names.item_count==1 and names.get_item_metadata(0)=="30000000-0000-0000-0000-000000000002" and
            names.get_item_text(0).begins_with(local("Aida Karimova","Аида Каримова")) and names.get_item_tooltip(0)=="Aida Karimova",
            "Wrong identity "+alias+" / "+search.text+" / "+str(names.item_count)+" / "+names.get_item_text(0)):return false
    names.grab_focus()
    await key(KEY_HOME)
    await key(KEY_DOWN)
    var profile:=view("assembly-member-profile") as Label
    if not need(profile!=null and local("Aida Karimova","Аида Каримова") in profile.text and
        local("Red Stars","Красные звёзды") in profile.text,"Profile and roster disagree"):return false
    for visible in current_scene.find_children("*","Label",true,false):
        if visible.is_visible_in_tree() and ru:
            for literal in ["North Stand Collective","Red Stars","Aida Karimova","White Borough"]:
                if not need(not literal in visible.text,"Unlocalized "+str(visible.name)+" / "+visible.text):return false
    await create_timer(.3).timeout
    await mark(local("roster-en","roster-ru"))
    return true

func switch_language()->bool:
    if not view("interface-language") and not await use("campaign-tools"):return false
    var pick_language:=view("interface-language") as OptionButton
    if not need(pick_language!=null and pick_language.selected==(1 if ru else 0),"Wrong language on entry"):return false
    pick_language.grab_focus()
    await key(KEY_SPACE)
    var menu:=pick_language.get_popup()
    for i in 45:
        if menu.visible and menu.has_focus():break
        await process_frame
    if not need(menu.visible and menu.has_focus(),"Language picker cannot take focus"):return false
    await key(KEY_UP if ru else KEY_DOWN)
    if not need(menu.get_focused_item()==(0 if ru else 1),"Wrong locale selection"):return false
    await key(KEY_ENTER)
    ru=not ru
    for i in 15:await process_frame
    return true

func exercise()->void:
    dry=true
    if not await use("start-new"):return
    for i in 180:
        if view("nav-group"):break
        await process_frame
    var state:=await saved()
    if not need(not state.is_empty(),"No baseline"):return
    for i in 2:
        if not await spellings() or not await switch_language():return
        if not need(state==await saved(),"Display language changed the save"):return
    if not await use("campaign-load-command"):return
    for i in 180:
        if view("nav-group"):break
        await process_frame
    if not await spellings() or not need(state==await saved(),"Alias selection changed history"):return
    print("GODOT PHASE 9.1 ALIASES PASS ",local("EN","RU")," ",root.size)
