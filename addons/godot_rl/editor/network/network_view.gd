@tool
extends VBoxContainer
## The one view of a network, read-only, wherever the editor shows one (a run's Network tab, a model's Network tab,
## Show network from the Inspector; Analyze's network analysis later): a toolbar (the Actor / Critic switch when the
## network has more than one stream, the script's name, Expand all, Collapse all, Fit; on two lines when narrow), the
## drawing (NetworkCanvas) and a side panel of RLNetworkCards (the selected layer, the network) over a note and Open
## script, beside the drawing or, on a narrow view, under it. The drawing starts at its own size, so its texts are the editor's. Modules start closed;
## selecting a layer opens the modules it is in. What to be wary of in the network (its document's warning) shows
## above the drawing; a network that cannot be built shows why there too, and the layer to blame is marked and selected. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLSegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")
const RLCardFrame := preload("res://addons/godot_rl/editor/ui/card_frame.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLNetworkSelection := preload("res://addons/godot_rl/editor/network/network_selection.gd")
const RLNetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")
const RLNetworkCanvas := preload("res://addons/godot_rl/editor/network/network_canvas.gd")
const RLNetworkLayout := preload("res://addons/godot_rl/editor/network/network_layout.gd")
const ModuleTree := preload("res://addons/godot_rl/editor/network/module_tree.gd")
const RLModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")
const RLProblemPanel := preload("res://addons/godot_rl/editor/network/problem_panel.gd")
const WarningLine := preload("res://addons/godot_rl/editor/ui/warning_line.gd")

const EXPAND_ALL := "Expand all"
const COLLAPSE_ALL := "Collapse all"
const FIT := "Fit"
const OPEN_SCRIPT := "Open script"
const READ_ONLY := "This view is read-only. Change the network in its script."
const UNTITLED := "Network"
## The side panel's width, in font sizes. A view narrower than STACK_BELOW_EM font sizes puts the panel under the
## drawing, at full width and STACKED_SHARE of the height, so its values are never cut short.
const SIDE_EM := 24.0
const STACK_BELOW_EM := 45.0
const STACKED_SHARE := 0.45

var canvas: RLNetworkCanvas
var stream_switch: RLSegmentedControl
var title_label := Label.new()
var detail_label := Label.new()
var expand_button := Button.new()
var collapse_button := Button.new()
var fit_button := Button.new()
var open_script_button := Button.new()
var note_label := Label.new()
var warning_line := WarningLine.new(false)
var problem_panel: RLProblemPanel
## The cards, the note and Open script, scrolling.
var side_panel := ScrollContainer.new()
var cards: Array[RLNetworkCard] = []
var frames: Array[RLCardFrame] = []

var document: RLNetworkDocument
var stream := ""
var selected: RLNetworkNode
## The module paths drawn open.
var open := {}
var tree: RLModuleGroup

var _context: RLEditorContext
var _toolbar := HFlowContainer.new()
var _side: VBoxContainer
var _body := BoxContainer.new()
var _start_when_sized := false


func _init(context: RLEditorContext) -> void:
	_context = context
	_build_toolbar()
	add_child(warning_line)
	problem_panel = RLProblemPanel.new(context)
	problem_panel.visible = false
	add_child(problem_panel)
	_body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(_body)
	canvas = RLNetworkCanvas.new()
	canvas.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	canvas.size_flags_vertical = Control.SIZE_EXPAND_FILL
	canvas.node_clicked.connect(select)
	canvas.group_clicked.connect(toggle)
	canvas.resized.connect(_on_canvas_resized)
	canvas.metrics_changed.connect(_relayout)
	_body.add_child(canvas)
	_body.add_child(_build_side(context))


## Shows `next`: the first stream, every module closed, nothing selected; the layer a problem names marked and selected.
func show_document(next: RLNetworkDocument) -> void:
	document = next
	open.clear()
	selected = null
	_show_streams()
	stream = document.streams[0] if not document.streams.is_empty() else ""
	title_label.text = document.title if not document.title.is_empty() else UNTITLED
	open_script_button.visible = not document.script_path.is_empty()
	warning_line.say(document.warning)
	problem_panel.show_problem(document)
	canvas.marked = _problem_node()
	_relayout()
	if canvas.marked != null:
		select(canvas.marked)
	_start_when_sized = true
	_show_start()


## Selects `node` (null: none), opening the modules it is in.
func select(node: RLNetworkNode) -> void:
	selected = node
	if node != null:
		for path in node.module_paths():
			open[path] = true
	_relayout()


## Selects the layer at `path` of the stream on screen.
func select_path(path: String) -> void:
	if document != null:
		select(document.node_at(path, stream))


## Opens a closed module, closes an open one.
func toggle(group: RLModuleGroup) -> void:
	if open.has(group.path):
		open.erase(group.path)
	else:
		open[group.path] = true
	_relayout()


func expand_all() -> void:
	if tree == null:
		return
	for group: RLModuleGroup in tree.groups():
		open[group.path] = true
	_relayout()


func collapse_all() -> void:
	open.clear()
	_relayout()


## Zooms the drawing out until all of it shows (Fit).
func fit() -> void:
	canvas.fit()


## Whether the side panel sits under the drawing (a narrow view) rather than beside it.
func is_stacked() -> bool:
	return _body.vertical


func _show_start() -> void:
	if canvas.size.x > 0.0:
		_start_when_sized = false
		canvas.show_actual_size()


## Shows the stream `shown` ("actor", "critic"); the selected layer's twin there stays selected.
func show_stream(shown: String) -> void:
	if document == null or not document.streams.has(shown) or shown == stream:
		return
	stream = shown
	stream_switch.select(document.streams.find(shown))
	if selected != null:
		selected = document.node_at(selected.path, stream)
	_relayout()


func _relayout() -> void:
	if document == null:
		return
	var shown := document.nodes_in(stream)
	tree = ModuleTree.of(shown)
	var shown_ids := {}
	for node in shown:
		shown_ids[node.id] = true
	canvas.selected = selected
	canvas.show_layout(RLNetworkLayout.of(tree, shown_ids, open, canvas.metrics()), document)
	detail_label.text = _detail()
	detail_label.tooltip_text = detail_label.text
	var selection: RLNetworkSelection = RLNetworkSelection.make(document, stream, selected, tree)
	for frame in frames:
		frame.show_subject(selection)


func _detail() -> String:
	var parts := PackedStringArray()
	if not document.script_path.is_empty():
		parts.append(document.script_path.get_file())
	if not document.behavior.is_empty():
		parts.append("behavior %s" % document.behavior)
	var weights := document.weights_in(stream) if document.streams.size() > 1 else document.weights()
	parts.append("%s weights" % RLNetworkWords.count(weights))
	return RLNetworkWords.SEPARATOR.join(parts)


func _problem_node() -> RLNetworkNode:
	if document.problem == null or document.problem.path.is_empty():
		return null
	return document.node_at(document.problem.path, stream if not stream.is_empty() else "")


## The Actor / Critic switch: one option per stream, hidden for a network of one stream. Made again only when the
## streams differ from the ones shown.
func _show_streams() -> void:
	var names := PackedStringArray(Array(document.streams).map(RLNetworkWords.stream))
	if stream_switch != null and _options_of(stream_switch) == names:
		stream_switch.select(0)
	else:
		var next := RLSegmentedControl.new()
		for option in names:
			next.add_option(option)
		next.selected_changed.connect(func(index: int) -> void: show_stream(document.streams[index]))
		if stream_switch != null:
			_toolbar.remove_child(stream_switch)
			stream_switch.queue_free()
		stream_switch = next
		_toolbar.add_child(stream_switch)
		_toolbar.move_child(stream_switch, 0)
	stream_switch.visible = names.size() > 1


static func _options_of(control: RLSegmentedControl) -> PackedStringArray:
	var names := PackedStringArray()
	for i in control.option_count():
		names.append(control.option_text(i))
	return names


func _build_toolbar() -> void:
	add_child(_toolbar)
	title_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_toolbar.add_child(title_label)
	detail_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	detail_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	detail_label.custom_minimum_size.x = 1.0
	detail_label.mouse_filter = Control.MOUSE_FILTER_PASS
	_toolbar.add_child(detail_label)
	for pair in [[expand_button, EXPAND_ALL, expand_all], [collapse_button, COLLAPSE_ALL, collapse_all], [fit_button, FIT, fit]]:
		var button: Button = pair[0]
		button.text = pair[1]
		button.pressed.connect(pair[2])
		_toolbar.add_child(button)


func _build_side(context: RLEditorContext) -> Control:
	side_panel.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_side = VBoxContainer.new()
	_side.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	side_panel.add_child(_side)
	for view in ViewCatalog.create(RLNetworkCard, context):
		var card: RLNetworkCard = view
		var frame := RLCardFrame.new(card, context)
		frame.visible = false
		_side.add_child(frame)
		cards.append(card)
		frames.append(frame)
	note_label.text = READ_ONLY
	note_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note_label.custom_minimum_size.x = 1.0
	_side.add_child(note_label)
	open_script_button.text = OPEN_SCRIPT
	open_script_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	open_script_button.pressed.connect(func() -> void: _context.open_script(document.script_path, 1))
	_side.add_child(open_script_button)
	return side_panel


## The card of class `script`, or null.
func card_of(script: Script) -> RLNetworkCard:
	for card in cards:
		if card.get_script() == script:
			return card
	return null


func is_card_shown(card: RLNetworkCard) -> bool:
	return frames[cards.find(card)].visible


func _on_canvas_resized() -> void:
	if _start_when_sized:
		_show_start()


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_THEME_CHANGED:
			title_label.add_theme_font_override(&"font", RLTheme.bold_font(self))
			detail_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
			note_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
			_size_side()
		NOTIFICATION_RESIZED:
			_size_side()


func _size_side() -> void:
	var font_size := RLTheme.font_size(self)
	_body.vertical = size.x > 0.0 and size.x < font_size * STACK_BELOW_EM
	var minimum := Vector2(0.0, roundf(size.y * STACKED_SHARE)) if _body.vertical else Vector2(font_size * SIDE_EM, 0.0)
	if side_panel.custom_minimum_size != minimum:
		side_panel.custom_minimum_size = minimum
