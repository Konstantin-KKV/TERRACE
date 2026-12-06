extends SceneTree

# Reproduce quitting while the room loop is playing. Use the same close signal as the main window.
func _initialize() -> void:
    exercise.call_deferred()

func exercise() -> void:
    var isolated := "terrace-codex-audio-close-" + str(OS.get_process_id())
    ProjectSettings.set_setting("application/config/use_custom_user_dir", true)
    ProjectSettings.set_setting("application/config/custom_user_dir_name", isolated)
    if ProjectSettings.globalize_path("user://").trim_suffix("/").get_file() != isolated:
        push_error("Could not isolate the audio route")
        quit(1)
        return
    change_scene_to_file("res://StartScene.tscn")
    await scene_changed
    (current_scene.find_child("start-new", true, false) as Button).pressed.emit()
    await scene_changed
    var audible := false
    for frame in 600:
        await process_frame
        var host := root.get_node_or_null("presentation-audio")
        if host == null: continue
        for player in host.get_children():
            if player is AudioStreamPlayer and player.playing and player.bus == &"Environment":
                audible = true
                break
        if audible: break
    if not audible:
        push_error("Room loop did not start")
        quit(1)
        return
    # Hold the loop long enough for an audio mix, including the headless Dummy driver.
    await create_timer(0.25).timeout
    print("AUDIO WINDOW CLOSE: active room playback")
    root.close_requested.emit()
    # Application shutdown should finish before this timer is resumed.
    await create_timer(2.0).timeout
    push_error("The application did not finish its close request")
    quit(1)
