extends "component_laboratory.gd"

# Exercise the real campaign tab. Nothing here is loaded by the shipped scene.
var contrast:={}
var measures:Array=[]
var captures:Array=[]
var input_counts:={"pointer":0,"keyboard":0}
var destination:String
var phase:=""

func settle(n:=7)->void:
    for frame in n:await process_frame

func find(id:String)->Control:
    for item in tabs.find_children(id,"Control",true,false):
        if item.is_visible_in_tree():return item
    return null

func bounded(item:Control,key:String,full:=true)->bool:
    if item==null or not item.is_visible_in_tree():
        expect(false,"Not visible "+key)
        return false
    var bounds:=root.get_visible_rect()
    var parent:=item.get_parent()
    while parent is Control:
        if parent.clip_contents:bounds=bounds.intersection(parent.get_global_rect())
        parent=parent.get_parent()
    var rect:=item.get_global_rect()
    var visible:=rect.intersection(bounds)
    var ok:=visible.has_area() and (not full or bounds.grow(2).encloses(rect))
    measures.append([phase,key,rect.position.x,rect.position.y,rect.size.x,rect.size.y,visible.size.x,visible.size.y,full,ok])
    if not ok:print("LAB AREA ",key," ",rect," vs ",bounds)
    expect(ok,"Clipped "+key)
    return ok

func shot(name:String)->void:
    if failure:return
    await RenderingServer.frame_post_draw
    var file:=name+".png"
    var data:=root.get_texture().get_image()
    expect(data.get_size()==root.size,"Wrong native image size")
    expect(data.save_png(destination.path_join(file))==OK,"Cannot save "+name)
    captures.append(file)

func reveal(item:Control)->void:
    if not item:return
    var parent:=item.get_parent()
    while parent is Control:
        if parent is ScrollContainer:
            parent.ensure_control_visible(item)
        parent=parent.get_parent()
    await settle()

func pointer(point:Vector2)->void:
    var move:=InputEventMouseMotion.new()
    move.position=point
    root.push_input(move,true)
    await process_frame
    for down in [true,false]:
        var event:=InputEventMouseButton.new()
        event.button_index=MOUSE_BUTTON_LEFT
        event.position=point
        event.pressed=down
        root.push_input(event,true)
        await process_frame
    input_counts.pointer+=1

func press(window:Window,code:Key)->void:
    for down in [true,false]:
        var event:=InputEventKey.new()
        event.keycode=code
        event.pressed=down
        window.push_input(event,true)
        await process_frame
    input_counts.keyboard+=1

func use_control(id:String,keyboard:=false)->bool:
    var target:=find(id) as BaseButton
    await reveal(target)
    if not bounded(target,id):return false
    if target.disabled:
        expect(false,"Unavailable "+id)
        return false
    var fired:=[false]
    target.pressed.connect(func():fired[0]=true,CONNECT_ONE_SHOT)
    if keyboard:
        target.grab_focus()
        await process_frame
        await press(root,KEY_SPACE)
    else:
        await pointer(target.get_global_rect().get_center())
    await settle()
    expect(fired[0],"Did not activate "+id)
    return fired[0]

func printing()->bool:
    phase="press"
    var toggle:=find("proof-inspect") as Button
    if not await use_control("proof-inspect"):return false
    expect(toggle.button_pressed and not toggle.tooltip_text.is_empty(),"Missing toggle or help")
    var heading:=action.get_parent().get_parent().get_child(0) as Label
    if not bounded(heading,"long-name") or not bounded(state_text,"warning"):return false
    expect(state_text.text==states[7].text and action.disabled,"Warning and action disagree")
    var over:=InputEventMouseMotion.new()
    over.position=toggle.get_global_rect().get_center()+Vector2.ONE
    root.push_input(over,true)
    await create_timer(.75).timeout
    expect(tip(root,toggle.tooltip_text),"No tooltip")
    await shot("01-warning")
    if not await use_control("proof-tools",true):return false
    var menu:=(find("proof-tools") as MenuButton).get_popup()
    if not menu.visible:
        expect(false,"Tools menu did not open")
        return false
    if menu.get_focused_item()!=0:await press(root,KEY_DOWN)
    expect(menu.get_focused_item()==0,"First menu command unavailable")
    await press(root,KEY_ENTER)
    await settle()
    var modal:=tabs.find_child("proof-modal",true,false) as AcceptDialog
    if not modal.visible:
        expect(false,"Missing inspection modal")
        return false
    expect(modal.dialog_text==state_text.text and modal.get_ok_button().is_visible_in_tree(),"Wrong modal")
    popup_ink(modal,"press")
    await shot("02-dialog")
    await press(root,KEY_ESCAPE)
    await settle()
    expect(not modal.visible and toggle.button_pressed,"Modal lost selection")
    var header:=tabs.get_tab_bar()
    await pointer(header.get_global_transform()*header.get_tab_rect(1).get_center())
    await settle(14)
    expect(tabs.current_tab==1,"Pilot tab did not open")
    return not failure

func visit()->bool:
    phase="council"
    if not await use_control("nav-group"):return false
    var faces:=find("assembly-front-people")
    await shot("03-arrival")
    await reveal(faces)
    if not bounded(faces,"council"):return false
    expect(faces.get_child_count()>=2,"Missing participants")
    var boxes:Array[Rect2]=[]
    for person in faces.get_children():
        var art:=person.get_child(0) as TextureRect
        expect(art!=null and art.texture!=null,"Missing portrait")
        var box:Rect2=person.get_global_transform()*Rect2(Vector2.ZERO,person.size)
        expect(not boxes.any(func(b):return b.intersects(box)),"Overlapping portraits")
        boxes.append(box)
        if not bounded(art,"portrait"):return false
    await shot("03-council")
    phase="atlas"
    if not await use_control("nav-world",true):return false
    var picker:=find("world-atlas-layer") as OptionButton
    await reveal(picker)
    if not bounded(picker,"map-layers"):return false
    var legend:=find("atlas-key")
    if not bounded(legend,"map-legend"):return false
    for mark in ["Home","Open","Booked"]:
        var row:=find("atlas-key-"+mark)
        if not row or row.get_child_count()!=2:
            expect(false,"Missing mark "+mark)
            return false
        var caption:=row.get_child(1) as Label
        expect(caption and not caption.text.is_empty() and row.get_child(0).size.x>0 and
            legend.get_global_rect().grow(1).encloses(row.get_global_rect()),"Empty or clipped mark "+mark)
    if not await use_control("atlas-zoom-in") or not await use_control("atlas-zoom-reset",true):return false
    await shot("04-map")
    phase="ticket"
    if not await use_control("nav-matchday"):return false
    var top:=find("matchday-ticket-title")
    await reveal(top)
    if not bounded(top,"title"):return false
    var stamp:=find("matchday-ticket-status")
    await reveal(stamp)
    if not bounded(stamp,"status"):return false
    var paper:=find("matchday-ticket-paper")
    await reveal(paper)
    if not bounded(paper,"ticket",false):return false
    if not bounded(find("clock-deadline"),"deadline"):return false
    await shot("05-ticket")
    phase="cash"
    if not await use_control("nav-records",true):return false
    if not bounded(find("cashbook-no-payment"),"empty"):return false
    await shot("06-empty")
    if not await use_control("nav-overview") or not await use_control("hq-rent-room",true) or not await use_control("nav-records"):return false
    if not bounded(find("cashbook-daily-balance"),"chart") or not bounded(find("cash-day-2026-07-01"),"day"):return false
    await shot("07-chart")
    if not await use_control("read-receipts",true):return false
    var items:=find("cashbook-movements") as ItemList
    await reveal(items)
    if not bounded(items,"ledger"):return false
    expect(items.item_count==2,"Expected rent and deposit")
    items.grab_focus()
    await press(root,KEY_END)
    await settle()
    expect(items.is_selected(1) and items.get_item_metadata(1)==find("cashbook-receipt").get_meta("transaction_id"),"Lost selected receipt")
    await shot("08-table")
    return await review_ledger(items)

func popup_ink(dialog:AcceptDialog,tag:String)->void:
    var style:=dialog.get_theme_stylebox("panel")
    var panel:Color
    if style is StyleBoxFlat:panel=style.bg_color
    elif style is StyleBoxTexture:
        var texture:Image=style.texture.get_image()
        if texture.is_compressed():texture.decompress()
        panel=texture.get_pixelv(texture.get_size()/2)*style.modulate_color
    else:
        expect(false,"No dialog background")
        return
    var ink:=dialog.get_label().get_theme_color("font_color")
    var score:=(ink.srgb_to_linear().get_luminance()+.05)/(panel.srgb_to_linear().get_luminance()+.05)
    contrast[tag]=score
    expect(score>=4.5,"Low contrast "+tag+" "+str(score))
    expect(Rect2i(Vector2i.ZERO,Vector2i(root.get_visible_rect().size)).encloses(Rect2i(dialog.position,dialog.size)),"Dialog outside viewport "+tag)

func tip(n:Node,value:String)->bool:
    if n is Label and n.is_visible_in_tree() and n.text==value:return true
    for child in n.get_children(true):
        if tip(child,value):return true
    return false

func review_ledger(items:ItemList)->bool:
    var receipt:=find("cashbook-receipt")
    var before:String=receipt.get_meta("transaction_id")
    if not await use_control("campaign-main-menu",true):return false
    var dialog:=campaign.find_child("leave-campaign",true,false) as ConfirmationDialog
    if not dialog or not dialog.visible or not dialog.get_cancel_button().has_focus():
        expect(false,"Unsafe initial focus")
        return false
    popup_ink(dialog,"leave")
    await shot("09-confirm")
    await press(root,KEY_ESCAPE)
    await settle()
    expect(not dialog.visible and receipt.get_meta("transaction_id")==before,"Cancellation disturbed receipt")
    if not await use_control("accounts-back") or not await use_control("read-audit",true):return false
    var spend:=find("cashbook-spend") as Button
    var amount:=find("cashbook-expense-amount") as SpinBox
    var reason:=spend.get_parent().get_child(1) as LineEdit
    amount.value=1
    for i in 33:
        reason.text=t("Hand lettering for the anniversary programme ","Набор юбилейной программки вручную ")+"#%03d"%(i+1)
        if i in [0,32]:
            if not await use_control("cashbook-spend",i==0):return false
        else:
            spend.pressed.emit()
            if i%4==0:await process_frame
    if not await use_control("accounts-back",true) or not await use_control("read-receipts"):return false
    expect(items.item_count==3 and receipt.get_meta("transaction_id")==before,"Did not retain selected deposit after posting")
    if not await use_control("cashbook-newer"):return false
    await reveal(items)
    if not bounded(items,"long-list"):return false
    expect(items.item_count==32 and "#033" in items.get_item_tooltip(0),"Incorrect first page")
    await shot("10-page")
    if not await use_control("cashbook-older",true):return false
    expect(items.item_count==3,"Incorrect last page")
    var query:=find("cashbook-search") as LineEdit
    await reveal(query)
    if not bounded(query,"search"):return false
    query.grab_focus()
    for entry in ["#021","#0210"]:
        query.text=entry
        query.text_changed.emit(entry)
        await settle()
        if entry=="#021":
            if not bounded(items,"single"):return false
            expect(items.item_count==1 and "#021" in items.get_item_tooltip(0) and receipt.get_meta("transaction_id")==items.get_item_metadata(0),"Missing single receipt")
            await shot("11-single")
        else:
            expect(items.item_count==0 and not receipt.is_visible_in_tree(),"Receipt leak")
            await shot("12-none")
    if not await use_control("cashbook-reset"):return false
    expect(items.item_count==32 and query.text=="" and receipt.is_visible_in_tree(),"Could not restore list")
    return not failure


func run()->void:
    destination=OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_absolute_path() or DisplayServer.get_name()=="headless":
        quit(1)
        return
    root.gui_embed_subwindows=true
    await exercise_library()
    if failure or not await printing() or not await visit():
        quit(1)
        return
    var report:=FileAccess.open(destination.path_join("bounds.json"),FileAccess.WRITE)
    report.store_string(JSON.stringify({"language":t("en","ru"),"width":root.size.x,"height":root.size.y,
        "zoom":root.content_scale_factor,"actions":input_counts,"contrast":contrast,"areas":measures,"captures":captures}))
    report.close()
    print("GODOT NATIVE LAB PASS ",t("EN","RU")," ",root.size," ",root.content_scale_factor," ",input_counts)
    quit(0)
