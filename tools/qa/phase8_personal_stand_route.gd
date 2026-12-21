extends "phase8_interval_route.gd"

# Operate the embedded review through its own keyboard focus chain. On close
# the second opening depends on the journal actually regaining focus.
func review_key(window: Window, key: Key) -> void:
    for down in [true, false]:
        if not is_instance_valid(window) or not window.visible: return
        var event := InputEventKey.new()
        event.keycode = key
        event.pressed = down
        window.push_input(event)
        await process_frame

func review_action(window: Window, key: String) -> bool:
    var button := window.find_child(key, true, false) as Button
    if not check(button != null and button.is_visible_in_tree() and not button.disabled,
        "Missing personal review action " + key): return false
    for i in 24:
        if window.gui_get_focus_owner() == button:
            await review_key(window, KEY_SPACE)
            return true
        await review_key(window, KEY_TAB)
    return check(false, "Tab could not reach " + key)

func review_fact(window: Window, moment: String, status: String) -> bool:
    var text := window.find_child("review-personal", true, false) as Label
    return check(window.get_meta("moment", "") == moment and text != null and text.is_visible_in_tree()
        and not text.text.strip_edges().is_empty() and text.get_meta("status", "") == status
        and Rect2(Vector2.ZERO, window.size).encloses(text.get_global_rect()),
        "Missing, clipped or incorrect personal caption at " + moment + " / " + status)

func personal_review(separate: bool, volunteer: bool) -> bool:
    var record := current_record()
    var opener := platform_control("career-stand-review") as Button
    if not check(not record.is_empty() and opener != null and not opener.disabled,
        "Missing stadium link on the selected half-time entry"): return false
    for visit in 2:
        if visit == 0:
            if not await click_button(opener): return false
        else:
            await step(KEY_SPACE)
        for i in 4: await process_frame
        var window := current_scene.find_child("stand-review", true, false) as Window
        if not check(window != null and window.visible, "Personal review failed to open"): return false
        var picker := window.find_child("review-moment", true, false) as OptionButton
        var play := window.find_child("review-play", true, false) as Button
        if not check(picker != null and picker.selected == 0 and picker.item_count >= 7 and
            play != null and window.gui_get_focus_owner() == play, "Lost initial beat or focus"): return false
        if not review_fact(window, "Arrival", "Served" if volunteer else "Arrival"): return false
        if visit == 0:
            if window.get_meta("playing", false): await review_key(window, KEY_SPACE)
            var interval := false
            for index in range(1, picker.item_count):
                if not await review_action(window, "review-next"): return false
                for i in 3: await process_frame
                if not check(picker.selected == index and not window.get_meta("playing", true),
                    "The review skipped an episode or resumed automatically"): return false
                if index == 1:
                    if not review_fact(window, "Entrance", "Attended" if volunteer or separate else "AttendedWithGroup"): return false
                    if not await capture("06-entrance.png"): return false
                if window.get_meta("moment") == "Interval":
                    if not check(not interval, "Duplicate interval"): return false
                    interval = true
                    if not review_fact(window, "Interval", "Separated" if separate else "Met"): return false
                    if not await capture("07-interval.png"): return false
            if not check(interval, "No half-time episode") or not review_fact(window, "Response", "Response"): return false
            if not await review_action(window, "review-close"): return false
        else:
            await review_key(window, KEY_ESCAPE)
        for i in 5: await process_frame
        if not check(not is_instance_valid(window) or not window.visible,
            "The review ignored " + ("Escape" if visit == 1 else "Return")): return false
        if not check(is_instance_valid(opener) and root.gui_get_focus_owner() == opener and current_record() == record,
            "The review failed to return focus to the selected personal record"): return false
    print("GODOT PERSONAL STAND PASS ", choose("EN", "RU"), " ", root.size, " volunteer=", int(volunteer),
        " met=", int(not separate), " reviews=2")
    return true
