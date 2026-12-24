@tool
extends PanelContainer
## Why a network cannot be built, on a panel tinted with the editor's error colour: a title, the message (naming the
## layer at the problem's module path and its kind), the line of the network script that made it (a link that opens it)
## over that line's code, and the problem's code. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLNetworkProblem := preload("res://addons/godot_rl/editor/network/network_problem.gd")
const RLNetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")
const SourceText := preload("res://addons/godot_rl/editor/network/source_text.gd")
const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")

const TITLE := "The network cannot be built"
## How dark the panel is next to the error colour, and its border.
const FILL_DARKEN := 0.78
const BORDER_DARKEN := 0.35

var title_label := Label.new()
var message_label := Label.new()
var source_link := LinkButton.new()
var code_line_label := Label.new()
var code_label := Label.new()
var problem: RLNetworkProblem

var _context: RLEditorContext
var _panel := StyleBoxFlat.new()


func _init(context: RLEditorContext) -> void:
	_context = context
	var column := VBoxContainer.new()
	add_child(column)
	title_label.text = TITLE
	column.add_child(title_label)
	message_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	message_label.custom_minimum_size.x = 1.0
	column.add_child(message_label)
	var source_row := VBoxContainer.new()
	source_link.underline = LinkButton.UNDERLINE_MODE_ON_HOVER
	source_link.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	source_link.pressed.connect(_open_source)
	source_row.add_child(source_link)
	code_line_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	code_line_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	code_line_label.custom_minimum_size.x = 1.0
	source_row.add_child(code_line_label)
	column.add_child(source_row)
	column.add_child(code_label)


## Shows the problem of `document` (none: hidden).
func show_problem(document: RLNetworkDocument) -> void:
	problem = document.problem if document != null else null
	visible = problem != null
	if problem == null:
		return
	var where := "%s: " % problem.path if not problem.path.is_empty() else ""
	var layer := document.node_at(problem.path) if not problem.path.is_empty() else null
	if layer != null and not layer.layer.is_empty():
		where = "%s (%s): " % [problem.path, layer.layer]
	message_label.text = where + problem.message
	source_link.get_parent().visible = problem.has_source()
	if problem.has_source():
		source_link.text = RLNetworkWords.source(problem.file, problem.line)
		source_link.tooltip_text = problem.file
		code_line_label.text = SourceText.line_of(problem.file, problem.line)
		code_line_label.tooltip_text = code_line_label.text
	code_label.text = String(problem.code)


func _open_source() -> void:
	if problem != null and problem.has_source():
		_context.open_script(problem.file, problem.line)


func _notification(what: int) -> void:
	if what != NOTIFICATION_THEME_CHANGED:
		return
	var error := RLTheme.error(self)
	var fill := error.darkened(FILL_DARKEN)
	if _panel.bg_color != fill:
		_panel.bg_color = fill
		_panel.border_color = error.darkened(BORDER_DARKEN)
		_panel.set_border_width_all(1)
		_panel.set_corner_radius_all(get_theme_constant(&"corner_radius", &"Button"))
		_panel.set_content_margin_all(float(get_theme_constant(&"separation", &"BoxContainer") + 6))
	if get_theme_stylebox(&"panel") != _panel:
		add_theme_stylebox_override(&"panel", _panel)
	title_label.add_theme_color_override(&"font_color", error.lightened(0.3))
	title_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
	code_line_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
	code_line_label.add_theme_font_override(&"font", RLTheme.mono_font(self))
	code_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
