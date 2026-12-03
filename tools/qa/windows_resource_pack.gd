extends SceneTree

func _initialize() -> void:
    for resource in ["res://StartScene.tscn.remap", "res://MainScene.tscn.remap", "res://fonts/PT-Sans-OFL.txt", "res://fonts/PT-Serif-OFL.txt", "res://project.binary"]:
        if not FileAccess.file_exists(resource):
            printerr("Missing exported resource: ", resource)
            quit(1)
            return
    for resource in ["res://fonts/PT_Sans-Web-Regular.ttf", "res://fonts/PT_Serif-Web-Regular.ttf"]:
        if not ResourceLoader.exists(resource):
            printerr("Missing exported font: ", resource)
            quit(1)
            return
    print("GODOT PACK PASS: main scene, both bundled fonts and both OFL notices.")
    quit()
