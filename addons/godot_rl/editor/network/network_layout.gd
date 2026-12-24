@tool
extends RefCounted
## Where the network view draws each box, frame and arrow, computed from the graph, top to bottom. Each module is laid
## out on its own (an open module is a block inside its parent's layout): its items get a row each by the longest path
## from what they read, an item read by others but reading nothing at its level sits just above its first reader (a
## learned constant), and an input stays on the top row. In a row the items stand under what they read, as close as
## they fit, the inputs in the order their readers come. An arrow leaves its box's bottom and enters its reader's top,
## several arrows of one box spread across its width. Preloaded, no class_name.

const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLModuleGroup := preload("res://addons/godot_rl/editor/network/module_group.gd")
const RLLayoutBox := preload("res://addons/godot_rl/editor/network/layout_box.gd")
const RLLayoutFrame := preload("res://addons/godot_rl/editor/network/layout_frame.gd")
const RLLayoutMetrics := preload("res://addons/godot_rl/editor/network/layout_metrics.gd")


## A module's items laid out on their own, from (0, 0).
class RLBlock:
	extends RefCounted
	var size := Vector2.ZERO
	var entries: Array[RLEntry] = []


class RLEntry:
	extends RefCounted
	var item: Variant
	var position := Vector2.ZERO
	var size := Vector2.ZERO
	## The open module's own block; null for a box.
	var block: RLBlock
	var rank := 0
	## Its place among the module's items.
	var order := 0
	## The entries of its module it reads.
	var reads := PackedInt32Array()

	func center_x() -> float:
		return position.x + size.x * 0.5


var boxes: Array[RLLayoutBox] = []
var frames: Array[RLLayoutFrame] = []
## Each arrow's points, from its source box to its reader.
var edges: Array[PackedVector2Array] = []
var size := Vector2.ZERO

var _metrics: RLLayoutMetrics
var _visible := {}
var _open := {}
## Node id -> the box it is drawn in (itself, or its closed module).
var _box_of_node := {}


## The layout of the nodes of `visible` (node id -> true) under `root`, with the modules whose paths are in `open` drawn
## open.
static func of(root: RLModuleGroup, visible: Dictionary, open: Dictionary, metrics: RLLayoutMetrics) -> RefCounted:
	var layout: RefCounted = load("res://addons/godot_rl/editor/network/network_layout.gd").new()
	layout._metrics = metrics
	layout._visible = visible
	layout._open = open
	var block: RLBlock = layout._block_of(root)
	layout._place(block, Vector2(metrics.margin, metrics.margin), root)
	layout.size = block.size + Vector2(metrics.margin, metrics.margin) * 2.0
	layout._route()
	return layout


## The box at `point`, or null.
func box_at(point: Vector2) -> RLLayoutBox:
	for box in boxes:
		if box.rect.has_point(point):
			return box
	return null


## The open module whose frame header is at `point`, or null.
func frame_at(point: Vector2) -> RLLayoutFrame:
	for i in range(frames.size() - 1, -1, -1):
		if frames[i].header_rect().has_point(point):
			return frames[i]
	return null


## The box `node` is drawn in (itself, or the closed module it is in), or null when it is not drawn.
func box_of(node: RLNetworkNode) -> RLLayoutBox:
	return _box_of_node.get(node.id)


## The box drawn for `item` (a node or a closed module), or null.
func box_for(item: Variant) -> RLLayoutBox:
	for box in boxes:
		if box.item == item:
			return box
	return null


func frame_of(group: RLModuleGroup) -> RLLayoutFrame:
	for frame in frames:
		if frame.group == group:
			return frame
	return null


func _block_of(group: RLModuleGroup) -> RLBlock:
	var block := RLBlock.new()
	var owner := {}
	for item: Variant in group.items:
		var shown := _shown_nodes(item)
		if shown.is_empty():
			continue
		var entry := RLEntry.new()
		entry.item = item
		entry.order = block.entries.size()
		if item is RLModuleGroup and _open.has(item.path):
			entry.block = _block_of(item)
			entry.size = entry.block.size + Vector2(_metrics.frame_padding * 2.0, _metrics.frame_padding * 2.0 + _metrics.frame_header)
		else:
			entry.size = _metrics.box_size
		for node in shown:
			owner[node.id] = entry.order
		block.entries.append(entry)
	var readers := _rank(block, owner)
	_arrange(block, readers)
	return block


## Gives each entry its row; returns, per entry, the entries that read it.
func _rank(block: RLBlock, owner: Dictionary) -> Array[PackedInt32Array]:
	var count := block.entries.size()
	var reads: Array[PackedInt32Array] = []
	var readers: Array[PackedInt32Array] = []
	reads.resize(count)
	readers.resize(count)
	for entry in block.entries:
		for node in _shown_nodes(entry.item):
			for input in node.inputs:
				var from: int = owner.get(input, -1)
				if from >= 0 and from != entry.order and not reads[entry.order].has(from):
					reads[entry.order].append(from)
					readers[from].append(entry.order)
	for entry in block.entries:
		for from in reads[entry.order]:
			if from < entry.order:
				entry.rank = maxi(entry.rank, block.entries[from].rank + 1)
	for i in range(count - 1, -1, -1):
		var entry := block.entries[i]
		if not reads[i].is_empty() or readers[i].is_empty() or _is_input(entry.item):
			continue
		var first_reader_rank := INF
		for reader in readers[i]:
			first_reader_rank = minf(first_reader_rank, block.entries[reader].rank)
		entry.rank = maxi(entry.rank, int(first_reader_rank) - 1)
	for entry in block.entries:
		entry.reads = reads[entry.order]
	return readers


func _arrange(block: RLBlock, readers: Array[PackedInt32Array]) -> void:
	var rows := {}
	for entry in block.entries:
		(rows.get_or_add(entry.rank, []) as Array).append(entry)
	var ranks := rows.keys()
	ranks.sort()
	var top := 0.0
	for rank: int in ranks:
		var row: Array = rows[rank]
		var wanted := {}
		for entry: RLEntry in row:
			wanted[entry] = _wanted_center(entry, block, readers)
		row.sort_custom(func(a: RLEntry, b: RLEntry) -> bool:
			var p: Vector2 = wanted[a]
			var q: Vector2 = wanted[b]
			return p.y < q.y or p.y == q.y and (p.x < q.x or p.x == q.x and a.order < b.order))
		var right := -INF
		var height := 0.0
		for entry: RLEntry in row:
			var center: Vector2 = wanted[entry]
			var left := center.x - entry.size.x * 0.5 if center.y == 0.0 else 0.0
			if right > -INF:
				left = maxf(left, right + _metrics.column_gap) if center.y == 0.0 else right + _metrics.column_gap
			entry.position = Vector2(left, top)
			right = left + entry.size.x
			height = maxf(height, entry.size.y)
		top += height + _metrics.row_gap
	var least := INF
	for entry in block.entries:
		least = minf(least, entry.position.x)
	for entry in block.entries:
		entry.position.x -= least
		block.size = block.size.max(entry.position + entry.size)


## Where an entry wants its centre: under the mean centre of what it reads (x, with y 0), or, reading nothing placed,
## after the others in the order of its first reader (y 1, x that order).
func _wanted_center(entry: RLEntry, block: RLBlock, readers: Array[PackedInt32Array]) -> Vector2:
	var sum := 0.0
	var placed := 0
	for from in entry.reads:
		var source := block.entries[from]
		if source.rank < entry.rank:
			sum += source.center_x()
			placed += 1
	if placed > 0:
		return Vector2(sum / placed, 0.0)
	var first_reader := block.entries.size()
	for reader in readers[entry.order]:
		first_reader = mini(first_reader, reader)
	return Vector2(first_reader * block.entries.size() + entry.order, 1.0)


func _place(block: RLBlock, origin: Vector2, group: RLModuleGroup) -> void:
	for entry in block.entries:
		var at := origin + entry.position
		if entry.block != null:
			frames.append(RLLayoutFrame.make(Rect2(at, entry.size), entry.item, _metrics.frame_header))
			_place(entry.block, at + Vector2(_metrics.frame_padding, _metrics.frame_padding + _metrics.frame_header), entry.item)
			continue
		var box: RLLayoutBox = RLLayoutBox.make(Rect2(at, entry.size), entry.item, group)
		boxes.append(box)
		for node in _shown_nodes(entry.item):
			_box_of_node[node.id] = box


func _route() -> void:
	var pairs: Array[Array] = []
	var seen := {}
	for box in boxes:
		for node in _shown_nodes(box.item):
			for input in node.inputs:
				var source: RLLayoutBox = _box_of_node.get(input)
				if source == null or source == box:
					continue
				var key := Vector2i(boxes.find(source), boxes.find(box))
				if not seen.has(key):
					seen[key] = true
					pairs.append([source, box])
	var exits := _ports(pairs, 0, 1)
	var entries := _ports(pairs, 1, 0)
	for i in pairs.size():
		var start := Vector2(exits[i], (pairs[i][0] as RLLayoutBox).rect.end.y)
		var target: RLLayoutBox = pairs[i][1]
		var end := Vector2(entries[i], target.rect.position.y)
		if is_equal_approx(start.x, end.x) or start.y >= end.y:
			edges.append(PackedVector2Array([start, end]))
			continue
		var turn := end.y - minf(_metrics.row_gap * 0.5, (end.y - start.y) * 0.5)
		edges.append(PackedVector2Array([start, Vector2(start.x, turn), Vector2(end.x, turn), end]))


## The x where each pair's arrow meets its box at `side` (0 the source, 1 the reader): spread over the box's width in the
## order of the other ends.
func _ports(pairs: Array[Array], side: int, other: int) -> PackedFloat32Array:
	var xs := PackedFloat32Array()
	xs.resize(pairs.size())
	var by_box := {}
	for i in pairs.size():
		(by_box.get_or_add(pairs[i][side], []) as Array).append(i)
	for box: RLLayoutBox in by_box:
		var indexes: Array = by_box[box]
		indexes.sort_custom(func(a: int, b: int) -> bool:
			return (pairs[a][other] as RLLayoutBox).rect.get_center().x < (pairs[b][other] as RLLayoutBox).rect.get_center().x)
		for k in indexes.size():
			xs[indexes[k]] = box.rect.position.x + box.rect.size.x * (k + 1) / (indexes.size() + 1)
	return xs


func _shown_nodes(item: Variant) -> Array[RLNetworkNode]:
	var all: Array[RLNetworkNode] = []
	if item is RLNetworkNode:
		all.append(item)
	else:
		all = item.nodes()
	return all.filter(func(node: RLNetworkNode) -> bool: return _visible.has(node.id))


static func _is_input(item: Variant) -> bool:
	return item is RLNetworkNode and (item as RLNetworkNode).is_input()
