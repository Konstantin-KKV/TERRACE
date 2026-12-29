extends SceneTree

var scene: Node
var russian: bool
var snapshot_path: String

func _initialize() -> void:
    run.call_deferred()

func fail(message: String) -> void:
    printerr(message)
    quit(1)

func press(english: String, translated: String) -> bool:
    var caption := translated if russian else english
    for button in scene.find_children("*", "Button", true, false):
        var action_text: String = button.tooltip_text if str(button.name).begins_with("nav-") else button.text
        if button.is_visible_in_tree() and not button.disabled and action_text == caption:
            button.pressed.emit()
            return true
    fail("Community route button unavailable: " + caption)
    return false

func select_group(index: int) -> bool:
    for picker in scene.find_children("*", "OptionButton", true, false):
        if picker.is_visible_in_tree() and picker.item_count == 2 and picker.get_item_text(0) == "North Stand Collective" and picker.get_item_text(1) == "Railway Terrace Group":
            picker.select(index)
            picker.item_selected.emit(index)
            return true
    fail("Both supporter groups were missing from the group selector.")
    return false

func select_event(events: ItemList, event_id: String) -> bool:
    for row in events.item_count:
        if str(events.get_item_metadata(row)) != event_id:
            continue
        events.select(row)
        events.item_selected.emit(row)
        return true
    fail("The paid gathering was missing from the archive.")
    return false

func run() -> void:
    var isolated := "terrace-codex-community-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    snapshot_path = ProjectSettings.globalize_path("user://campaign-save.json")
    if snapshot_path.get_base_dir().get_file() != isolated or FileAccess.file_exists(snapshot_path):
        fail("The community route could not isolate its save.")
        return
    russian = OS.get_cmdline_user_args().has("--language=ru")
    scene = (load("res://MainScene.tscn") as PackedScene).instantiate()
    root.add_child(scene)
    await process_frame
    for fixture_index in range(24):
        if not press("To next fixture", "К матчу"):
            return
    if not press("+7 days", "+7 дней") or not press("Save", "Сохранить") or not press("Load", "Загрузить"):
        return
    var state: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    if not state is Dictionary or state.get("Collectibles", []).size() < 2:
        fail("Expected separate artifacts from at least two NPC gatherings.")
        return
    var artifact: Dictionary = state["Collectibles"][0]
    var source_id: String = artifact["SourceEventId"]
    var linked_event: Dictionary = {}
    for event in state.get("CommunityEvents", []):
        if event["Id"] == source_id:
            linked_event = event
            break
    if linked_event.is_empty():
        fail("The museum artifact has no matching event in the saved slot.")
        return
    var names := {
        "Stand story programme": "Программа вечера историй",
        "Food drive thank-you card": "Благодарность за сбор продуктов",
        "Five-a-side tournament badge": "Значок турнира"
    }
    var events_ru := {
        "Stand story evening": "Вечер историй трибуны",
        "Rail depot food drive": "Сбор продуктов у депо",
        "Supporters' five-a-side cup": "Кубок болельщиков по мини-футболу"
    }
    var title: String = names.get(artifact.Name, artifact.Name) if russian else artifact.Name
    var origin: String = events_ru.get(linked_event.Name, linked_event.Name) if russian else linked_event.Name
    if not select_group(1) or not press("Terrace Workshop", "Мастерская"):
        return
    if not press("Events and collection", "Афиша и коллекция"):
        return
    var events := scene.find_child("community-event-archive", true, false) as ItemList
    var display := scene.find_child("community-collectibles", true, false) as ItemList
    var source := scene.find_child("community-artifact-note", true, false) as Label
    if events == null or display == null or source == null:
        fail("The workshop did not expose its archive and collection.")
        return
    if not select_event(events, source_id) or not press("Open the event memento  →", "Открыть памятный предмет  →"):
        return
    var selected := display.get_selected_items()
    var matches:=source.text.contains(artifact.Description)
    if russian and events_ru.has(linked_event.Name):
        var impacts:=["Историй для архива", "Наборов продуктов", "Результат команды"]
        var facts:String=impacts[int(linked_event.Kind)]+" · "+str(int(linked_event.Outcome.Impact))
        matches=source.text.contains(origin) and source.text.contains(facts)
        if linked_event.Outcome.get("TournamentPlace")!=null:
            matches=matches and source.text.contains("Место %d из 4"%int(linked_event.Outcome.TournamentPlace))
    if selected.size() != 1 or str(display.get_item_metadata(selected[0])) != artifact["Id"] or not matches:
        fail("The event did not open its own artifact with the recorded provenance.")
        return
    var destination := OS.get_environment("TERRACE_CAPTURE_DIR")
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        if not destination.is_absolute_path() or not DirAccess.dir_exists_absolute(destination):
            fail("TERRACE_CAPTURE_DIR must name an existing absolute directory.")
            return
        for frame in range(3):
            await process_frame
        var viewport := display.get_parent().get_global_rect() as Rect2
        if not root.get_visible_rect().has_point(viewport.get_center()):
            fail("The archive link left the collection outside the visible window.")
            return
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(destination.path_join("community-archive.png")) != OK:
            fail("Could not save the community archive.")
            return
    if not press("View in the museum  →", "Посмотреть в музее  →"):
        return
    var museum := scene.find_child("museum-list", true, false) as ItemList
    var museum_title := scene.find_child("museum-title", true, false) as Label
    var provenance := scene.find_child("museum-provenance", true, false) as Label
    if museum == null or museum_title == null or provenance == null or not museum.is_visible_in_tree():
        fail("The museum did not open its accession list and object details.")
        return
    selected = museum.get_selected_items()
    if selected.size() != 1 or not str(museum.get_item_metadata(selected[0])).contains(artifact["Id"]):
        fail("The museum did not open the specific artifact from the archive.")
        return
    var record := scene.find_child("museum-record", true, false) as Control
    if museum_title.text != title or not provenance.text.contains(origin) or not museum.get_item_text(selected[0]).contains(title):
        fail("The accession title, register or event label has the wrong language.")
        return
    if str(record.get_meta("object_id")) != str(artifact.Id).replace("-", "") or str(provenance.get_meta("source_event")) != source_id.replace("-", "") \
        or museum_title.get_meta("saved_name") != artifact.Name or provenance.get_meta("saved_origin") != linked_event.Name:
        fail("The translated inscription lost the saved item, source or original names.")
        return
    if not press("Save", "Сохранить") or not press("Load", "Загрузить"):
        return
    var reloaded: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    if not reloaded is Dictionary or not reloaded.Collectibles.has(artifact) or not reloaded.CommunityEvents.has(linked_event):
        fail("Localising the museum changed the saved artifact or source event.")
        return
    if museum_title.text != title or not provenance.text.contains(origin) or str(provenance.get_meta("source_event")) != source_id.replace("-", ""):
        fail("Reload lost the localized label or event identity.")
        return
    selected = museum.get_selected_items()
    if selected.size() != 1 or not str(museum.get_item_metadata(selected[0])).contains(artifact["Id"]):
        fail("Reload lost the focused accession.")
        return
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(destination.path_join("museum-collection.png")) != OK:
            fail("Could not save the museum screen.")
            return
    if not await exercise_exhibition(museum, artifact["Id"], destination):
        return
    if not select_group(0):
        return
    for row in museum.item_count:
        if str(museum.get_item_metadata(row)).contains(artifact["Id"]):
            fail("The museum showed another group's collectible.")
            return
    if museum_title.text == title or museum_title.text == artifact.Name or str(record.get_meta("object_id", "")) == str(artifact.Id).replace("-", "") \
        or str(provenance.get_meta("source_event", "")) == source_id.replace("-", ""):
        fail("The previous group's object stayed open after switching groups.")
        return
    var register := scene.find_child("museum-exhibition-register", true, false) as OptionButton
    if register == null or register.visible:
        fail("The previous group's exhibition register stayed visible.")
        return
    scene.queue_free()
    await process_frame
    await process_frame
    print("GODOT COMMUNITY PASS: event, exact museum accession, opened and archived exhibition after reload, and group isolation.")
    quit()

func exercise_exhibition(museum: ItemList, first_artifact: String, destination: String) -> bool:
    if not press("Add selected object", "Добавить выбранный предмет"):
        return false
    var second_artifact := ""
    for row in museum.item_count:
        var id := str(museum.get_item_metadata(row))
        if id == first_artifact:
            continue
        museum.select(row)
        museum.item_selected.emit(row)
        second_artifact = id
        break
    if second_artifact.is_empty():
        fail("The exhibition route needs a second earned artifact.")
        return false
    if not press("Add selected object", "Добавить выбранный предмет") or not press("Open exhibition", "Открыть выставку") or not press("Save", "Сохранить"):
        return false
    var opened: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    var opening := exhibition_record(opened, "MuseumExhibitionOpened")
    if opening.get("RelatedEntityIds") != [opened["SelectedOrganizationId"], first_artifact, second_artifact]:
        fail("The opening record did not persist both selected objects in order.")
        return false
    if not press("Load", "Загрузить"):
        return false
    var record := scene.find_child("museum-exhibition-record", true, false) as Label
    if record == null or not record.text.begins_with("Открыта с" if russian else "Open since"):
        fail("The exhibition was lost on reload.")
        return false
    if not destination.is_empty() and DisplayServer.get_name() != "headless":
        await process_frame
        await RenderingServer.frame_post_draw
        if root.get_texture().get_image().save_png(destination.path_join("museum-exhibition.png")) != OK:
            fail("Could not save the exhibition screen.")
            return false
    if not press("+1 day", "+1 день") or not press("Close exhibition", "Закрыть выставку") or not press("Save", "Сохранить"):
        return false
    var closed: Variant = JSON.parse_string(FileAccess.get_file_as_string(snapshot_path))
    var closing := exhibition_record(closed, "MuseumExhibitionClosed")
    if closing.get("RelatedEntityIds") != [opened["SelectedOrganizationId"], opening["Id"]] or closing.get("Date") == opening["Date"]:
        fail("Closing lost the opening record or its distinct date.")
        return false
    var register := scene.find_child("museum-exhibition-register", true, false) as OptionButton
    if not press("Load", "Загрузить") or register == null or not register.visible or register.item_count != 2:
        fail("The closed exhibition could not be found in the register after reload.")
        return false
    register.select(1)
    register.item_selected.emit(1)
    if not record.text.begins_with("Прошла с" if russian else "Displayed from"):
        fail("The exhibition register lost the opening and closing dates.")
        return false
    return true

func exhibition_record(snapshot: Variant, kind: String) -> Dictionary:
    if snapshot is Dictionary:
        for event in snapshot.get("History", []):
            if event["Type"] == kind:
                return event
    return {}
