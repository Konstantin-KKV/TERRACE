extends Control

func _ready() -> void:
	var label := Label.new()
	label.text = "TERRACE\n2026-07-01\nNorth Stand Collective\nFictional pilot organization"
	label.position = Vector2(64, 48)
	label.add_theme_font_size_override("font_size", 32)
	add_child(label)
	print("TERRACE client headless verification: 2026-07-01")
