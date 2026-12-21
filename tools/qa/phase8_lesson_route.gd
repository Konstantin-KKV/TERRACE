extends "phase8_banner_route.gd"

# A real draft and lesson already exist for the same group when the practice
# module opens. Both editors use the same controls but different storage roots.
const LIVE_SAVE := "user://campaign-save.json"
const LIVE_ART := "user://first-banner-v1.json"
const STUDY := "user://practice-v1/relations/"
var live_hash: String
var guide_hash: String

func arrived(key: String) -> bool:
    for frame in 600:
        if is_instance_valid(current_scene) and named(key) != null and named("campaign-loading") == null:
            for i in 6: await process_frame
            return true
        await process_frame
    return need(false, "Scene not ready for " + key)

func key_action(key: String) -> bool:
    if not await activate(named(key) as Button): return false
    for i in 4: await process_frame
    return true

func leave_live() -> bool:
    if not await key_action("campaign-main-menu"): return false
    var dialog := current_scene.find_child("leave-campaign", true, false) as ConfirmationDialog
    if not need(dialog != null and dialog.visible, "No return confirmation"): return false
    dialog.get_ok_button().grab_focus()
    for down in [true,false]:
        var event := InputEventKey.new()
        event.keycode = KEY_SPACE
        event.pressed = down
        if is_instance_valid(dialog): dialog.push_input(event,true)
        await process_frame
    return await arrived("study-open")

func protected_files() -> bool:
    return need(not live_hash.is_empty() and not guide_hash.is_empty()
        and FileAccess.get_sha256(LIVE_SAVE) == live_hash and FileAccess.get_sha256(LIVE_ART) == guide_hash
        and not FileAccess.file_exists("user://campaign-save-2.json")
        and not FileAccess.file_exists("user://campaign-save-3.json"), "A lesson wrote to the active campaign")

func workprint() -> Array:
    var list := named("design-layers") as ItemList
    var mark := [(named("design-name-input") as LineEdit).text, list.get_selected_items(),
        (named("design-layer-remove") as Button).disabled, (named("workshop-cut-price") as Label).text]
    for i in list.item_count:
        var texture := list.get_item_icon(i)
        mark.append([list.get_item_text(i), texture.get_image().get_data().hex_encode().sha256_text() if texture else ""])
    return mark

func new_art(title: String, lock: bool) -> Array:
    var field := named("design-name-input") as LineEdit
    field.grab_focus()
    field.select_all()
    for point in title.to_utf32_buffer().to_int32_array():
        var key := InputEventKey.new()
        key.unicode = point
        key.keycode = KEY_A if point != 32 else KEY_SPACE
        key.pressed = true
        root.push_input(key)
        key.pressed = false
        root.push_input(key)
    if not need(field.text == title, "Keyboard failed to name the draft"): return []
    if not await key_action("design-cut-cards"): return []
    if lock and not await key_action("design-lock"): return []
    if not lock and not await key_action("design-cut-cards"): return []
    var result := workprint()
    if not need(result.size() == (5 if lock else 6) and result[2] == lock and not result[4][1].is_empty(),
        "Expected distinct draft layers, locks and preview"): return []
    return result

func recover(expected: Array) -> bool:
    var offer := named("design-recover") as Button
    if not need(offer != null and offer.is_visible_in_tree() and expected[0] in offer.tooltip_text
        and (named("design-layers") as ItemList).item_count == 0, "Wrong draft offered or silently applied"): return false
    if not await pointer_action(offer): return false
    for i in 5: await process_frame
    return need(workprint() == expected and not offer.visible, "Lost title, thumbnail, lock, selection or quote")

func enter_lesson(resume: bool) -> bool:
    if not await key_action("study-open"): return false
    if not await key_action("study-resume-relations" if resume else "study-start-relations"): return false
    if not await arrived("study-hint"): return false
    if not await key_action("nav-culture"): return false
    return protected_files()

func quit_lesson() -> String:
    if not await key_action("study-return") or not await arrived("study-open") or not protected_files(): return ""
    var file := STUDY + "bookmark.json"
    if not need(FileAccess.file_exists(file), "Missing saved lesson"): return ""
    var cursor: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(file))
    var attempt := gid(cursor.Attempt)
    var path := STUDY + attempt + "/first-banner-v1.json"
    if not need(not cursor.Complete and FileAccess.file_exists(path) and FileAccess.get_sha256(path) != guide_hash,
        "Expected a distinct nested lesson in this attempt"): return ""
    return attempt

func exercise() -> void:
    if not await activate(button("New campaign", "Новая кампания")) or not await arrived("nav-culture"): return
    if not await key_action("campaign-advance-day"): return
    var base := await snapshot()
    if not need(base.CurrentDate == "2026-07-02", "Expected an existing campaign"): return
    if not await key_action("nav-culture"): return
    var personal := await new_art(local("River", "Берег"), true)
    if personal.is_empty() or not await shot("01-unpublished"): return
    if not await open_sheet(false) or not step("Free") or not await tap("disc"): return
    if not need(sheet.get_meta("layers",0) == 2, "No edit to discard"): return
    if not await tap("close",true) or not need(workprint() == personal, "Discard applied simple changes"): return
    if not await open_sheet() or not await setup() or not await tap("skip"): return
    if not need(workprint() == personal, "Skip overwrote draft"): return
    if not await open_sheet() or not await setup() or not await tap("restart",true): return
    if not step("Format") or not await setup() or not await shot("02-paused"): return
    if not await tap("close",true) or not need(workprint() == personal and await snapshot() == base,
        "Practice changed live draft, clock or inventory"): return
    live_hash = FileAccess.get_sha256(LIVE_SAVE)
    guide_hash = FileAccess.get_sha256(LIVE_ART)
    if not await leave_live() or not await enter_lesson(false): return
    if not need(not named("design-recover").visible, "Ordinary draft leaked into practice"): return
    if not await open_sheet() or not step("Format") or not await tap("lower",true) or not step("Shape"): return
    if not await shot("03-independent") or not await tap("close"): return
    var nested := await new_art(local("Bridge", "Мост"), false)
    if nested.is_empty() or not await shot("04-practice"): return
    var attempt := await quit_lesson()
    if attempt.is_empty() or not await enter_lesson(true) or not await recover(nested): return
    if not await open_sheet() or not step("Shape") or not await tap("close",true): return
    if not await shot("05-resumed") or not need(await quit_lesson() == attempt, "Resume started another attempt"): return
    if not await key_action("start-continue") or not await arrived("nav-culture"): return
    if not need(named("study-hint") == null and protected_files(), "Continue entered practice"): return
    if not await key_action("nav-culture") or not await recover(personal): return
    if not await open_sheet() or not step("Text") or not await shot("06-original"): return
    await press(KEY_ESCAPE)
    for i in 4: await process_frame
    if not need((not is_instance_valid(sheet) or not sheet.visible) and workprint() == personal
        and await snapshot() == base, "Lost real draft or campaign on return"): return
    if not await shot("07-return") or not await key_action("design-save"): return
    var saved := await snapshot()
    if not need(saved.StandDesigns.size() == 1 and saved.StandDesigns[0].Name == personal[0]
        and saved.StandDesigns[0].Revisions[0].Layers.size() == 1 and saved.CurrentDate == base.CurrentDate
        and saved.Transactions == base.Transactions, "Saved practice artwork or charged for a draft"): return
    print("GODOT LESSON ISOLATION PASS ", root.size, " ", local("EN","RU"), " attempt=", attempt,
        " date=", saved.CurrentDate, " design=", saved.StandDesigns[0].Id)
