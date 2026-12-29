extends "terrace_display_chain_route.gd"

# These are labelled projections in a real running workshop and matchday.
# Keep the separate paid/reloaded checks in the parent and save no projections.
func mark_study(stage: Control) -> Label:
    var tag := Label.new()
    tag.mouse_filter = Control.MOUSE_FILTER_IGNORE
    tag.add_theme_font_size_override("font_size",17)
    tag.add_theme_color_override("font_color",Color("f7dfb0"))
    var paper := StyleBoxFlat.new()
    paper.bg_color = Color("10151b")
    paper.set_content_margin_all(6)
    tag.add_theme_stylebox_override("normal",paper)
    stage.add_child(tag)
    tag.position = Vector2(12,12)
    return tag

func check_camera(proof: Control, expected: int) -> bool:
    if not await super.check_camera(proof,expected):return false
    if proof.name != "design-sector-proof": return true
    (named("preview-drawer") as FoldableContainer).folded = false
    await process_frame
    var picker := named("design-venue-preview") as OptionButton
    if not need(picker != null and picker.item_count == 6, "Six workshop plates unavailable"):return false
    if OS.get_cmdline_user_args().has("--empty-plates"):
        return await check_empty_plates(proof, picker, expected)
    var original := picker.selected
    var tag := mark_study(proof)
    for i in [0,1,2,3,4,5]:
        picker.select(i)
        picker.item_selected.emit(i)
        proof.call("StudyLight", [0,5,4,2,1,3][i])
        proof.call("PresentAtmosphere", [17,255,96,44,138,209][i],8,.46,2,1.0)
        proof.call("SetWide",i in [1,4,5])
        var name_key := str(proof.get_meta("preview_venue"))
        tag.text = local("Render test","Проверка отрисовки") + " · " + name_key
        if not await shot("venue-"+name_key,proof,.16): return false
        if not need(proof.get_meta("rendered_people") == expected and proof.get_meta("atmosphere_sources",0)>0,
                "Venue, occupancy or cue source lost"):return false
    picker.select(original)
    picker.item_selected.emit(original)
    proof.call("SetWide",false)
    proof.call("StudyLight",0)
    proof.call("PresentAtmosphere",0,0,-1.0,2,1.0)
    tag.queue_free()
    return true

# Inspect the actual six image-backed workshop surfaces at identical settings.
# The editor has no MatchEnvironment. It may have no background_marks probe at
# all. Do not report that as a measured zero or infer empty pixels from counters.
# The plate-empty-* captures also need an independent visual check.
func check_empty_plates(proof: Control, picker: OptionButton, expected: int) -> bool:
    if not need(not folder.is_empty() and DisplayServer.get_name() != "headless",
            "The empty bank study needs a native viewport and a capture directory"): return false
    var names := ["compact-english", "modern-arena", "eastern-europe", "balkan-terrace", "italian-curved", "south-american"]
    var previous := picker.selected
    var previous_plate := str(proof.get_meta("preview_venue", ""))
    var previous_coverage := float(proof.get_meta("coverage"))
    var old_fraction := float(proof.get_meta("public_fraction",-1.0))
    var old_closed := bool(proof.get_meta("public_closed",false))
    var empty_hashes := {}
    proof.call("SetLens",0)
    proof.call("SetWide",true)
    proof.call("StudyLight",0)
    proof.call("SetPublicOccupancy",0.0,true)
    proof.call("PresentAtmosphere",0,0,.46,1.0)
    for i in names.size():
        var key: String = names[i]
        picker.select(i)
        picker.item_selected.emit(i)
        if not need(picker.selected == i and not picker.is_item_disabled(i) and
                proof.get_meta("preview_venue","") == key, "Missing, disabled or substituted plate " + key):return false
        var pictures := {}
        for people in [0,5,1008]:
            var state := "empty" if people == 0 else ("sparse" if people == 5 else "full")
            var frame_name := "plate-" + state + "-" + key
            proof.call("Stage",people,0.0,false,0)
            if not await shot(frame_name,proof,.16):return false
            if not need(proof.get_meta("empty_bank_verified",false) and proof.get_meta("preview_venue","") == key and proof.get_meta("public_closed",false)
                    and proof.get_meta("wide_view",false) and proof.get_meta("rendered_people",-1) == people
                    and proof.get_meta("coverage",-1.0) == 0.0 and proof.get_meta("visible_extent",-1.0) == 0.0,
                    "Unexpected plate, camera or occupancy on " + frame_name):return false
            for metric in ["positioned_holders","deployed_cells","visible_gripping_hands","fixed_flag_sockets",
                    "handheld_flags","suspended_panels","cloth_supports","atmosphere_cues","atmosphere_sources"]:
                if not need(proof.has_meta(metric) and proof.get_meta(metric) == 0,
                        "Nonzero or missing " + metric + " on " + frame_name):return false
            if proof.has_meta("background_marks") and not need(proof.get_meta("background_marks") == 0,
                    "Public overlay appeared behind " + frame_name):return false
            if people == 0 and not need(proof.get_meta("atmosphere_flags",-1) == 0 and
                    proof.get_meta("atmosphere_scarves",-1) == 0, "Empty venue retained flags or scarves: " + key):return false
            # Exclude the picker, text captions and adjacent editor when comparing the images.
            var pixels := root.get_texture().get_image()
            var visible := proof.get_global_rect()
            var scroll := named("campaign-scroll") as ScrollContainer
            if scroll != null and scroll.is_ancestor_of(proof):
                visible = visible.intersection(scroll.get_global_rect())
            # The 1920-wide layout can render into a 1280-wide target.
            # Clip in layout units, then sample only the bank in device pixels.
            visible = visible.grow_side(SIDE_TOP,-50).grow_side(SIDE_BOTTOM,-42)
            var screen := root.get_final_transform() * visible
            var area := Rect2i(screen).intersection(Rect2i(Vector2i.ZERO,pixels.get_size()))
            if not need(area.size.x >= 140 and area.size.y >= 70, "Stand was clipped: " + frame_name):return false
            var mark := hash(pixels.get_region(area).get_data())
            if not need(not pictures.has(mark),"Changing turnout did not change stand pixels on " + frame_name):return false
            pictures[mark] = true
            if people == 0:
                if not need(not empty_hashes.has(mark), "Duplicate empty surface for " + key):return false
                empty_hashes[mark] = true
            print("PLATE SAMPLE ",key," ",state," people=",people," public=",proof.get_meta("background_marks","no-overlay"),
                " frame=",area," hash=",mark)
    picker.select(previous)
    picker.item_selected.emit(previous)
    proof.call("SetWide",false)
    proof.call("SetPublicOccupancy",old_fraction,old_closed)
    proof.call("PresentAtmosphere",0,0,-1.0,1.0)
    proof.call("Stage",-1,1.0,false,0)
    await process_frame
    await present_frame()
    if not need(proof.get_meta("preview_venue","") == previous_plate and
            proof.get_meta("rendered_people",-1) == expected and proof.get_meta("coverage") == previous_coverage,
            "The plate check did not restore the populated design"):return false
    print("PLATE STUDY PASS empty=",empty_hashes.size()," sparse=6 full=6 restored=",expected)
    return true

func profile_stand(stage: Control, people: int, extent: float, label: String) -> bool:
    if OS.get_cmdline_user_args().has("--empty-plates"):return true
    if people != 1008 or label != "repeat":return true
    var tag := mark_study(stage)
    var old_caption: String = stage.get("PrintCaption")
    stage.set("PrintCaption","")
    var sky := named("matchday-light") as OptionButton
    var lens := named("matchday-stand-stage-lens") as OptionButton
    var ink: Variant = stage.get("ClubInk")
    print("STAND CLUB INK ",ink)
    var distinct := {}
    # Captures sample the same figure and seat allocations at different cue states.
    # Visual stress is explicit and must leave the ledger untouched.
    for study in [
        ["empty",0,0,0,255,0,0,.4,2],
        ["sparse",5,0,0,64,1,1,.48,2],
        ["pair",2,0,0,255,1,5,.44,2],
        ["pair-day",2,0,0,255,1,0,.49,2],
        ["pair-held",2,2,1,255,8,5,.44,2],
        ["partial",2,2,2.0/7,131,8,1,.52,2],
        ["night",600,7,1,255,8,5,.44,2],
        ["reduced",600,7,1,255,8,5,.44,0],
        ["light",200,7,1,64,2,4,.62,2],
        ["day",1008,7,1,60,8,0,.53,2],
        ["rain",1008,7,1,138,1,2,.56,2],
        ["evening",1008,7,1,255,8,1,.5,2],
        ["late",600,7,1,255,8,5,.92,2],
        ["cleared",600,7,1,255,8,5,1.0,2],
        ["palette",600,7,1,255,8,5,.44,2],
        ["sector",600,7,1,255,8,5,.49,2],
        ["wide",600,7,1,255,8,5,.49,2]
    ]:
        var key: String = study[0]
        stage.set("IsResult",key not in ["pair","pair-day"])
        if key == "palette" and ink is Color:stage.set("ClubInk",Color("2456c4"))
        stage.call("Stage",study[1],study[3],false,study[2])
        sky.select(study[6])
        lens.select(2 if key == "sector" else 0)
        stage.call("StudyLight",study[6])
        stage.call("PresentAtmosphere",study[4],study[5],study[7],study[8],1.0)
        stage.call("SetPublicOccupancy",-1.0,key == "empty")
        stage.call("SetWide",key == "wide")
        stage.call("SetLens",2 if key == "sector" else 0)
        tag.text = local("Render test","Проверка отрисовки") + " · %s · %s" % [key,study[1]]
        if not await shot("projection-"+key,stage,.1): return false
        print("PROJECT ", key, " count=",stage.get_meta("rendered_people"), " sources=",stage.get_meta("atmosphere_sources"),
            " flags=",stage.get_meta("atmosphere_flags")," scarves=",stage.get_meta("atmosphere_scarves"),
            " public=",stage.get_meta("background_marks")," cells=",stage.get_meta("deployed_cells"))
        var active: bool = key not in ["empty","cleared"]
        if not need(stage.get_meta("rendered_people")==study[1] and stage.get_meta("positioned_holders")==study[2] and
            (stage.get_meta("atmosphere_sources")>0)==active,"Projection/occupancy mismatch "+key):return false
        if key == "empty" and not need(stage.get_meta("background_marks")==0 and stage.get_meta("deployed_cells")==0,
            "Closed, empty sector grew a crowd or cloth"): return false
        if key == "night" and not need(stage.get_meta("atmosphere_flags")>0 and stage.get_meta("atmosphere_scarves")>0,
            "Flags or scarves missing from combination"):return false
    if not need(ink is Color, "Missing palette property"):return false
    stage.set("ClubInk",ink)
    sky.select(0)
    lens.select(0)
    tag.queue_free()
    stage.call("SetWide",false)
    stage.call("StudyLight",0)
    stage.call("Stage",360,0,false,0)
    var names := ["Attendance","Anticipation","Cheering","Applause","Scarves","Flags","Disappointment","Quiet","Celebration","Whistle"]
    for mood in 10:
        stage.set("PrintCaption",local("Render test","Проверка отрисовки") + " · " + names[mood])
        stage.call("PresentAtmosphere",0,mood,.47,2,.94)
        if not await shot("mood-%02d" % mood,stage,.1): return false
        var rect := Rect2i(stage.get_global_rect()).grow_side(SIDE_TOP,-70)
        var pixels := root.get_texture().get_image().get_region(rect).get_data()
        distinct[hash(pixels)] = true
    print("CROWD MOODS distinct=",distinct.size())
    if not need(distinct.size()==10,"Two crowd cues produced identical projections"):return false
    if not await check_controls(stage):return false
    stage.set("PrintCaption",old_caption)
    stage.call("PresentAtmosphere",0,0,-1.0,2,1.0)
    return true

func cue_pixels(stage: Control, mask: int, t: float, detail: int) -> int:
    stage.call("PresentAtmosphere",mask,0,t,detail,1.0)
    await process_frame
    await present_frame()
    var rect := Rect2i(stage.get_global_rect()).grow_side(SIDE_TOP,-70)
    return hash(root.get_texture().get_image().get_region(rect).get_data())

func check_controls(stage: Control) -> bool:
    # Hash only the stand, excluding the label and the surrounding UI.
    # A pass must exercise real pixels, not just echo the input metadata.
    var neutral := await cue_pixels(stage,0,.51,2)
    var samples := {neutral: true}
    for cue in [1,2,4,8,16,32,64,128]:
        samples[await cue_pixels(stage,cue,.51,2)] = true
        if not need(stage.get_meta("rendered_people")==360 and stage.get_meta("positioned_holders")==0,
                "Cue altered turnout or fabricated a gripping hand"):return false
    if not need(samples.size()==9,"One or more cue masks produced the same stand"):return false
    var frozen := await cue_pixels(stage,255,.17,0)
    if not need(frozen == await cue_pixels(stage,255,.87,0),"Reduced cue drifted"):return false
    for level in [1,2]:
        var start := await cue_pixels(stage,255,.17,level)
        if not need(start != await cue_pixels(stage,255,.87,level),"Animation frozen"):return false
    var counts := []
    for fraction in [0.0,.4,1.0,-1.0]:
        stage.call("SetPublicOccupancy",fraction,false)
        var sample := await cue_pixels(stage,0,.51,2)
        counts.append(stage.get_meta("background_marks"))
        if fraction < 0 and not need(sample==neutral,"Reset changed the neutral frame"):return false
    print("CUE TEST distinct=",samples.size()," static=1 animated=2 public=",counts)
    return need(counts[0]==0 and counts[1]>0 and counts[2]>counts[1],"Public density failed")
