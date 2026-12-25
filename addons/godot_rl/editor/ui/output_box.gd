@tool
extends RichTextLabel
## The last output of a process: monospaced, selectable, its errors in the editor's error colour, scrolled to the last one.
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLProcessOutput := preload("res://addons/godot_rl/editor/common/process_output.gd")

const MAX_LINES := 200
const VISIBLE_LINES := 12
## Lines kept in view above the error the output is scrolled to.
const LINES_ABOVE_ERROR := 2


func _init() -> void:
	selection_enabled = true
	context_menu_enabled = true
	focus_mode = Control.FOCUS_CLICK


## Shows the newest lines of `output`. Call it once the box is in the tree: its height follows the theme's font.
func show_output(output: RLProcessOutput) -> void:
	var lines := output.tail(MAX_LINES)
	add_theme_font_override(&"normal_font", RLTheme.mono_font(self))
	custom_minimum_size.y = RLTheme.line_height(self, mini(lines.size(), VISIBLE_LINES) + 1.0)
	clear()
	var errors := RLProcessOutput.error_lines(lines)
	for i in lines.size():
		if i > 0:
			newline()
		if errors[i]:
			push_color(RLTheme.error(self))
		add_text(lines[i])
		if errors[i]:
			pop()
	var error := RLProcessOutput.last_error(lines)
	scroll_to_paragraph.call_deferred(maxi((error if error >= 0 else lines.size()) - LINES_ABOVE_ERROR, 0))
