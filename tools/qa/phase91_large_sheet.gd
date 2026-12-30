extends "phase91_worktop.gd"

# These controls leave the visible text list on the focused sketch. They
# must return with the same enabled states after the estimate and preview.
func surrounding_tools()->Dictionary:
    var result:={}
    for id in ["design-sector-proof-lens","design-sector-proof-wide","design-preview-fill",
            "design-print-match","design-print-deadline","design-run-study","design-away-study"]:
        var tool:=named(id)
        if tool and tool.is_visible_in_tree() and tool.size.x>0 and tool.size.y>0:
            result[id]=not tool.disabled if tool is BaseButton else true
    return result

func exercise()->void:
    if not await activate(named("nav-culture")):return
    await frames()
    if not await click_command("design-template-station"):return
    await frames()
    var layers:=named("design-layers") as ItemList
    var canvas:=named("design-canvas")
    var label:=named("design-name-input") as LineEdit
    var draft:=label.text
    var material:=named("design-material-choice") as OptionButton
    var selection:=layers.get_selected_items()
    var count:=layers.item_count
    var home:=material.get_parent().get_parent().get_parent()
    var standard:=percent(canvas)
    if not expect(count>1 and not selection.is_empty(),"No active draft"):return
    var tools_before:=surrounding_tools()
    if not expect(tools_before.size()==7,"Missing initial preview controls "+str(tools_before)):return
    if not await desk_photo("01-standard"):return
    if not await activate(named("read-bench")):return
    await frames()
    var window:=root.get_visible_rect().intersection(named("campaign-scroll").get_global_rect())
    var pixels:Rect2=canvas.get_meta("print_rect",Rect2())
    pixels.position+=canvas.global_position
    var enlarged:=percent(canvas)
    print("P91 LARGE ",root.size," canvas %.2f -> %.2f paper %.2f" % [standard,enlarged,
        100*window.intersection(pixels).get_area()/root.get_visible_rect().get_area()])
    if not await desk_photo("02-large"):return
    if not expect(enlarged>standard+7.0 and enlarged>=(
        26.0 if "--large-ui" in OS.get_cmdline_user_args() else 42.0),"Print did not grow enough"):return
    if not expect(named("design-drawing-tools").size.y<130 and window.grow(2).encloses(canvas.get_global_rect()),
        "Tool row or canvas cropped "+str(canvas.get_global_rect())):return
    for id in ["design-layer-undo","design-layer-redo","design-view-stage","design-material-choice",
            "design-inspect","design-view-estimate","design-save","design-layers"]:
        var control:=named(id)
        if not expect(control.is_visible_in_tree() and window.grow(2).encloses(control.get_global_rect()),
                "Unreachable "+id+" "+str(control.get_global_rect())+" in "+str(window)):return
    if not expect(material.get_parent().get_parent().get_parent()!=home and material.item_count>0,
        "No active material control"):return
    var old_material:=material.selected
    material.grab_focus()
    await press_code(KEY_ENTER)
    await frames()
    if not expect(material.get_popup().visible,"No keyboard access to the material list"):return
    material.get_popup().hide()
    await frames()
    if not await click_command("design-inspect"):return
    await frames()
    var modal:=game.find_child("design-inspection",true,false) as Window
    if not expect(modal!=null and modal.visible and modal.is_ancestor_of(named("design-sector-proof")),
        "Lost inspection on the large sheet"):return
    if not await desk_photo("03-proof"):return
    await press_code(KEY_ESCAPE)
    await frames()
    if not expect(root.gui_get_focus_owner()==named("design-inspect"),"Focus not restored"):return
    if not await click_command("design-view-stage"):return
    await frames()
    if not expect(named("design-sector-proof").is_visible_in_tree() and not canvas.is_visible_in_tree()
            and material.get_parent().get_parent().get_parent()==home,"Stage failed to reclaim the tools"):return
    if not await click_command("design-view-sketch"):return
    await frames()
    if not expect(absf(enlarged-percent(canvas))<1.0,"Stage exit lost enlarged view"):return
    if not await click_command("design-layer-undo"):return
    await frames()
    if not expect(layers.item_count<count,"Undo did nothing"):return
    if not await click_command("design-layer-redo"):return
    await frames()
    if not await click_command("design-view-estimate"):return
    await frames()
    if not expect(named("design-production").is_visible_in_tree(),"Quote missing"):return
    if not await click_command("design-view-sketch"):return
    await frames()
    if not await activate(named("workshop-back")):return
    await frames()
    if not await desk_photo("04-restored"):return
    if not expect(material.get_parent().get_parent().get_parent()==home and material.selected==old_material and
        layers.item_count==count and selection==layers.get_selected_items() and label.text==draft and
        absf(percent(canvas)-standard)<1.0 and named("design-inspect").is_visible_in_tree(),
        "Lost tool, material, draft or selection on return"):return
    if not expect(surrounding_tools()==tools_before,"Unrestored preview controls "+str(surrounding_tools())):return
    print("P91 RESTORED TOOLS ",tools_before)
    print("P91 LARGE PASS ",root.size," layers=",count," selected=",selection)
