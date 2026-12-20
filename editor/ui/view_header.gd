@tool
extends HFlowContainer
## The one row over a run's or a model's view, laid out as the editor's own toolbars are (the 2D editor's is a flow of
## groups): the identity first (the name in bold and a dim detail beside it, filling the room left), then groups of
## controls (a state, the actions) that each wrap to the next line as a whole when the row is too narrow, at its right
## end. Before anything wraps the detail elides, then the name (it has the room first, a PriorityRow), each with its
## tooltip whole, down to DETAIL_MIN_EM and NAME_MIN_EM font sizes (less only when the whole text is shorter). So the
## row asks for no more width than its identity or its widest group, and the page never pushes the editor's docks
## aside. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const PriorityRow := preload("res://addons/godot_rl/editor/ui/priority_row.gd")

## The detail's and the name's widths before groups wrap, in font sizes.
const DETAIL_MIN_EM := 10.0
const NAME_MIN_EM := 8.0

## The name, the detail and whatever a header puts before them (a colour square), on the first line.
var identity := PriorityRow.new()
var name_label := Label.new()
var detail_label := Label.new()
var groups: Array[HBoxContainer] = []


func _init() -> void:
	alignment = FlowContainer.ALIGNMENT_END
	identity.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	name_label.mouse_filter = Control.MOUSE_FILTER_PASS
	name_label.theme_changed.connect(func() -> void: _fit(name_label, NAME_MIN_EM), CONNECT_DEFERRED)
	identity.add_child(name_label)
	detail_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	detail_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	detail_label.mouse_filter = Control.MOUSE_FILTER_PASS
	detail_label.theme_changed.connect(func() -> void: _fit(detail_label, DETAIL_MIN_EM), CONNECT_DEFERRED)
	identity.add_child(detail_label)
	add_child(identity)


## A new group after the ones before it: its controls stay on one line and wrap together.
func add_group() -> HBoxContainer:
	var group := HBoxContainer.new()
	groups.append(group)
	add_child(group)
	return group


## Shows `text` as the name; its tooltip is `tooltip`, or the text itself when that is empty.
func set_title(text: String, tooltip := "") -> void:
	name_label.text = text
	name_label.tooltip_text = text if tooltip.is_empty() else tooltip
	_fit(name_label, NAME_MIN_EM)


## Shows `text` as the detail; its tooltip is `tooltip`, or the text itself when that is empty.
func set_detail(text: String, tooltip := "") -> void:
	detail_label.text = text
	detail_label.tooltip_text = text if tooltip.is_empty() else tooltip
	_fit(detail_label, DETAIL_MIN_EM)


## Gives `label` a minimum width of its whole text, or of `least_em` font sizes when that is narrower. Measured in the
## label's own theme, so it runs again when that changes (deferred: a label's theme_changed comes before its theme is
## read anew).
func _fit(label: Label, least_em: float) -> void:
	var least := RLTheme.label_width(label, "") + RLTheme.font_size(label) * least_em
	var width := ceilf(minf(RLTheme.label_width(label, label.text), least))
	if label.custom_minimum_size.x != width:
		label.custom_minimum_size.x = width
	identity.queue_sort()


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		name_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
		detail_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
