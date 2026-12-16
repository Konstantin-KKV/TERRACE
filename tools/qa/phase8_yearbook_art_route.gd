extends "phase8_design_commissions_route.gd"

# Wait for the option popup to acquire keyboard focus before navigating its items.
func select_revision(title: String) -> bool:
    for node in current_scene.find_children("*","OptionButton",true,false):
        var picker := node as OptionButton
        if not picker.is_visible_in_tree() or picker.item_count!=2 or picker.get_item_text(1)!=title:continue
        picker.grab_focus()
        await process_frame
        for key in [KEY_SPACE,KEY_DOWN,KEY_ENTER]:
            for pressed in [true,false]:
                var event := InputEventKey.new()
                event.keycode = key
                event.pressed = pressed
                root.push_input(event)
                await process_frame
            if key==KEY_SPACE:
                for i in 45:
                    if picker.get_popup().visible and picker.get_popup().has_focus():break
                    await process_frame
                if not need(picker.get_popup().visible,"Workshop list did not open"):return false
        for i in 45:
            if picker.selected==1 and not picker.get_popup().visible:return true
            await process_frame
        return need(false,"No recorded revision selection")
    return need(false,"Missing commissioned drawing")

func exercise() -> void:
    await super.exercise()
    if failed:return
    var state := await snapshot()
    var job: Dictionary = state.PersonalCareer.DesignCommissions[0]
    var display: Dictionary = state.Choreographies[0]
    if not need(display.Outcome != null and display.Outcome.Quality != null,"Missing design quality"):return
    if not await use("read-annual"):return
    var source := named("honours-contribution")
    if not need(source!=null and gid(source.get_meta("source"))==gid(job.Brief),"Wrong brief on annual page"):return
    if not need(named("honours-design-win")==null and named("honours-partners")!=null,
            "Missing actual collaborator or premature award"):return
    var author := (named("honours-partners") as Label).text
    if not need(author.contains("Aida Karimova") or author.contains("Mikhail Orlov"),"Unknown coauthor"):return
    if not await shot("08-credit",source) or not await use("honours-contribution"):return
    desk = current_scene.find_child("art-desk",true,false) as Window
    if not need(desk!=null and desk.visible and goods("catalog").is_visible_in_tree() and
            goods("quote").get_meta("published")==gid(job.Closure.Drawing),"Wrong portfolio drawing"):return
    if not await studio_frame("09-original") or not await tap_good("close"):return
    for week in 26:
        if not await use("campaign-advance-week"):return
    var january := await snapshot()
    if not need(str(january.CurrentDate).begins_with("2027-01-"),"Did not cross New Year "+str(january.CurrentDate)):return
    if not await activate(button("Load","Загрузить")):return
    for i in 600:
        await process_frame
        if named("campaign-loading")==null:break
    if not await use("read-annual"):return
    var years := named("honours-year") as OptionButton
    if not need(years.item_count==2 and named("honours-contribution")==null,"Wrong edition after reload "+years.text):return
    years.select(1)
    years.item_selected.emit(1)
    for i in 5:await process_frame
    if not need(named("honours-design-win")!=null and gid(named("honours-contribution").get_meta("source"))==gid(job.Brief),
            "Award missing after year close or receipt changed on load"):return
    var index := named("honours-index") as ItemList
    var selected := -1
    for i in index.item_count:
        if index.get_item_text(i).contains(local("Design · ","Эскиз · ")): selected=i
    if not need(selected>=0,"No contextual category"):return
    index.select(selected)
    index.item_selected.emit(selected)
    for i in 5:await process_frame
    var score := named("honours-score") as Label
    if not need(score.text.contains("%d/100"%int(display.Outcome.Quality)),"Award is not based on actual quality"):return
    var grid := named("honours-drawing") as GridContainer
    if not need(grid!=null and gid(grid.get_meta("source"))==gid(display.Outcome.HistoryId) and
            Array(grid.get_meta("pattern"))==display.Pattern and grid.get_child_count()==48,
            "The annual proof does not match the performed revision"):return
    if not await shot("10-closed",years):return
    print("GODOT ART AWARDS PASS ",root.size," ",local("EN","RU")," brief=",gid(job.Brief)," quality=",int(display.Outcome.Quality))
