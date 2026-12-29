extends Control
# Written in Godot's own language on purpose: when C# does not start on a device, this still can say so.

func _ready() -> void:
	print("engine ", Engine.get_version_info().string, " on ", OS.get_name(), " ", OS.get_version(), ", ", OS.get_model_name(), ", ", RenderingServer.get_current_rendering_driver_name())
	await get_tree().create_timer(3.0).timeout
	var app := $App
	if app.has_method("IsRunning") and app.IsRunning():
		return
	push_error("C# did not start")
	var label := Label.new()
	label.text = "C# Did Not Start"
	label.set_anchors_preset(Control.PRESET_FULL_RECT)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.add_theme_font_size_override("font_size", 64)
	add_child(label)
