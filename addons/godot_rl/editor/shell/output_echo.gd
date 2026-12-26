@tool
extends RefCounted
## Prints what the game of a launch printed in the editor's Output panel (RLEditorPort.print_output), the lines of an error
## apart from the others. An error and the lines under it may arrive in two pieces. Preloaded, no class_name.

const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")

var _in_error := false


## Prints `text`, whole lines, in `editor`.
func print_in(editor: RLEditorPort, text: String) -> void:
	var lines := text.trim_suffix("\n").split("\n")
	var errors := RLProcessOutput.error_lines(lines, _in_error)
	var from := 0
	for i in range(1, lines.size() + 1):
		if i == lines.size() or errors[i] != errors[from]:
			editor.print_output("\n".join(lines.slice(from, i)), errors[from])
			from = i
	_in_error = errors[-1]
