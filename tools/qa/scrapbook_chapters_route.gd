extends "cashbook_museum_route.gd"
# Two real home bookings, a blank away page and the same ground in two calendar months.

func go(id: String) -> bool:
    var action := named(id) as Button
    if not verify(action != null and action.is_visible_in_tree() and not action.disabled, "Cannot use " + id): return false
    return await activate(action)

func album() -> bool:
    return await go("nav-museum") and await go("read-visits")

func print_page(file_name: String, empty := false) -> bool:
    for frame in 4: await process_frame
    var spread := named("album-spread")
    var scroll := named("campaign-scroll") as ScrollContainer
    var photo := named("album-photo") as TextureRect
    if not verify(spread != null and scroll != null and photo != null and photo.is_visible_in_tree(),
        "Missing mounted photo: " + file_name): return false
    var fallback:=OS.get_cmdline_user_args().has("--without-local-kit")
    var stamp:=named("album-credit") as Label
    if not verify(stamp and stamp.tooltip_text==photo.accessibility_description and not stamp.tooltip_text.is_empty()
        and photo.get_meta("fallback")==fallback and (photo.texture==null)==fallback
        and (photo.get_meta("source_key")=="linocut")==fallback,
        "An illustration lost its provenance: "+file_name):return false
    if fallback and not verify(local("Linocut","Гравюра") in stamp.text and photo.clip_contents,
        "Missing engraved fallback"):return false
    if not empty and not verify(photo.get_parent().get_meta("venue_id")=="73000000-0000-0000-0000-000000000001"
        and photo.get_parent().get_meta("fixture_id").replace("-","")==str(named("album-open-match").get_meta("fixture_id")).replace("-",""),
        "Ticket address or fixture changed"):return false
    if not verify(spread.size.x <= scroll.size.x + 1 and photo.size.x > 150, "Album exceeds the workspace: " + file_name): return false
    if not empty:
        var stub := named("album-open-match-stub")
        var people := named("album-attendees") as Label
        var left:=named("album-open-match-leaf")
        var score:=named("album-open-match-seal")
        if not verify(stub and left and score,"No ticket and counterfoil"):return false
        var tear:float=stub.global_position.x+stub.size.x*.76
        for line in ["home","visitor","venue"]:
            var label:=named("album-open-match-"+line) as Label
            if not verify(label and label.get_global_rect().end.x<tear-8 and label.text==label.tooltip_text
                and label.text==label.accessibility_name and label.get_line_count()>0
                and label.get_visible_line_count()==label.get_line_count(),"Clipped ticket "+line):return false
        if not verify(score.get_global_rect().position.x>tear+2,"Score intrudes into perforation "+str(score.get_global_rect())+" cut="+str(tear)):return false
        if file_name=="02-first-ticket" and OS.get_cmdline_user_args().has("--type-proof"):
            var long_name:=named("album-open-match-visitor") as Label
            var original:=long_name.text
            long_name.text=local("Ayleswick and Old Borough Railway Athletic Supporters","Спортивное общество железнодорожников Северной набережной")
            for frame in 7:await process_frame
            var ground:=named("album-open-match-venue") as Label
            if not verify(long_name.get_line_count()>=2 and long_name.get_line_count()==long_name.get_visible_line_count()
                and long_name.get_global_rect().end.x<tear-8 and long_name.get_global_rect().end.y<=ground.global_position.y,
                "Long ticket line clipped or crossed into venue"):return false
            long_name.text=original
            for frame in 7:await process_frame
        if not verify(stub != null and stub.size.x < stub.size.y * 2.4 and people != null and not people.text.is_empty(),
            "Stretched stub or missing witnesses: " + file_name): return false
        if not verify(photo.size.y >= (280 if OS.get_cmdline_user_args().has("--large-ui") else 400),
            "The print shrank back to a thin banner"): return false
    var folder := OS.get_environment("TERRACE_CAPTURE_DIR")
    if DisplayServer.get_name() == "headless" or folder.is_empty(): return true
    scroll.scroll_vertical = 0
    for frame in 90:
        await process_frame
        var curl := named("paper-curl")
        if frame > 15 and (curl == null or not curl.visible): break
    RenderingServer.force_draw(false)
    return verify(root.get_texture().get_image().save_png(folder.path_join(file_name + ".png")) == OK, "Could not capture " + file_name)

func next_date() -> bool:
    return await activate(button(local("To next fixture", "К матчу")))

func check_pages() -> bool:
    if not await album() or not await print_page("01-first", true): return false
    if not await go("album-plan-*") or not await go("matchday-book-on-ticket-home-banner") or not await next_date(): return false
    if not await album() or not await print_page("02-first-ticket"): return false
    if not verify((named("album-month") as Label).text == local("JULY 2026", "ИЮЛЬ 2026"), "Unexpected chapter heading"): return false
    var original := str(named("album-open-match").get_meta("fixture_id"))
    if not await go("album-away") or not await print_page("03-first-away", true): return false
    if not verify(named("album-open-match") == null, "A home ticket leaked through the away filter"): return false
    if not await go("album-away") or not await next_date(): return false
    if not await go("nav-records") or not await go("cashbook-open-stand"): return false
    if not await go("matchday-book-on-ticket-home-banner") or not await next_date(): return false
    if not await album() or not await go("album-month-2026-08") or not await print_page("04-august"): return false
    var second := str(named("album-open-match").get_meta("fixture_id"))
    var note := named("album-return") as Label
    if not verify(original != second and note != null and "2" in note.text, "Repeat visit did not get its own ticket"): return false
    if not await go("album-month-2026-07") or not await print_page("05-july"): return false
    if not verify(named("album-month-2026-07").has_focus(), "Changing months broke keyboard navigation"): return false
    if not verify(str(named("album-open-match").get_meta("fixture_id")) == original, "The July tab lost the original ticket"): return false
    var index := named("album-index") as ItemList
    index.grab_focus()
    for command in [KEY_HOME, KEY_END]:
        await key(command)
        await process_frame
        var latest: bool = command == KEY_HOME
        if not verify(index.is_selected(0 if latest else 1) and index.has_focus() and
                str(named("album-open-match").get_meta("fixture_id")) == (second if latest else original),
                "Home/End must update both the selected row and the displayed ticket"): return false
    return true

func run() -> void:
    ru = OS.get_cmdline_user_args().has("--language=ru")
    var profile := "terrace-album-" + Crypto.new().generate_random_bytes(12).hex_encode()
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", profile)
    var path := ProjectSettings.globalize_path("user://campaign-save.json")
    if not verify(path.get_base_dir().get_file() == profile and not FileAccess.file_exists(path), "Unsafe test folder"):
        quit(1)
        return
    change_scene_to_file("res://MainScene.tscn")
    await scene_changed
    game = current_scene
    if OS.get_cmdline_user_args().has("--large-ui"):
        root.content_scale_factor = 1.25
        await process_frame
    if await check_pages() and not failed:
        print("GODOT SCRAPBOOK CHAPTERS PASS ", local("EN", "RU"))
        quit()
    else:
        quit(1)
