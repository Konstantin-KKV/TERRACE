"""Load the Expansion Kit's supplied Godot resources in a disposable project."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile
import zipfile


SCENES = ("action_button", "navigation", "document", "ticket", "passport", "portrait",
          "relationship_node", "map_marker", "editor_layer", "museum_item", "status")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--design-kit", type=Path, help="Also generate and load the Design Kit 2 theme in the isolated editor")
    parser.add_argument("--godot", default=os.environ.get("GODOT_BIN", "godot"))
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="terrace-kit-lab-") as temp, zipfile.ZipFile(args.archive) as source:
        lab = Path(temp)
        for resource in ["theme.tres", *[f"components/{scene}.tscn" for scene in SCENES]]:
            target = lab / resource
            target.parent.mkdir(exist_ok=True, parents=True)
            data = source.read("godot/" + resource)
            # Supplied kit components are declarative, self-contained instances.
            if b"[ext_resource" in data or b"script =" in data:
                raise ValueError(f"{resource} now has dependencies; inspect the updated kit")
            target.write_bytes(data)
        (lab / "project.godot").write_text('config_version=5\n[application]\nconfig/name="TERRACE Kit Laboratory"\n')
        check = """extends SceneTree
func _initialize():
    var theme := load("res://theme.tres") as Theme
    if not theme or not theme.has_stylebox("focus", "Button"):
        quit(1)
        return
    for scene in %s:
        var resource := load("res://components/" + scene + ".tscn") as PackedScene
        if not resource:
            quit(2)
            return
        var control := resource.instantiate() as Control
        if not control:
            quit(3)
            return
        control.theme = theme
        root.add_child(control)
        control.free()
    print("GODOT KIT PASS: 11 supplied controls instantiated and original focus theme loaded")
    quit()
""" % repr(list(SCENES))
        (lab / "probe.gd").write_text(check)
        subprocess.run([args.godot, "--headless", "--path", temp, "--script", "res://probe.gd"], check=True)
        if args.design_kit:
            with zipfile.ZipFile(args.design_kit) as kit:
                (lab / "terrace_theme.gd").write_bytes(kit.read("godot/terrace_theme.gd"))
            # EditorScript can only run inside the actual editor. A transient editor
            # plugin waits for the initial filesystem scan before invoking the generator.
            plugin = lab / "addons" / "check"
            plugin.mkdir(parents=True)
            (plugin / "plugin.cfg").write_text('[plugin]\nname="Kit probe"\ndescription="Kit theme validation"\nauthor="TERRACE"\nversion="1"\nscript="check.gd"\n')
            with (lab / "project.godot").open("a") as project:
                project.write('\n[editor_plugins]\nenabled=PackedStringArray("res://addons/check/plugin.cfg")\n')
            (plugin / "check.gd").write_text("""@tool
extends EditorPlugin
func _enter_tree():
    probe.call_deferred()
func probe():
    await get_tree().create_timer(0.5).timeout
    while EditorInterface.get_resource_filesystem().is_scanning():
        await get_tree().process_frame
    var generator := load("res://terrace_theme.gd") as GDScript
    if not generator or not generator.can_instantiate():
        return
    generator.new()._run()
""")
            subprocess.run([args.godot, "--headless", "--editor", "--path", temp,
                            "--quit-after", "150", "--max-fps", "60"], timeout=40, check=True)
            (lab / "generated_check.gd").write_text("""extends SceneTree
func _initialize():
    var generated := load("res://terrace_theme.tres") as Theme
    if not generated:
        quit(2)
        return
    for state in ["normal", "hover", "pressed", "disabled", "focus"]:
        if not generated.has_stylebox(state, "Button"):
            quit(3)
            return
    print("GODOT KIT PASS: Design Kit 2 generated theme loaded with all five button states")
    quit()
""")
            subprocess.run([args.godot, "--headless", "--path", temp, "--script", "res://generated_check.gd"],
                           check=True, timeout=30)


if __name__ == "__main__":
    main()
