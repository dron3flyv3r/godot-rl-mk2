@tool
extends RefCounted
## The picture a grid sensor writes, shared by RLGridSensor2D and RLGridSensor3D (which differ only in their physics
## calls): the key, one number per cell and channel, and how a flat outline is put into the cells it covers. Preloaded,
## no class_name.
##
## Outlines are given in cells: x counts columns from the left, y counts rows from the top, so cell (2, 0) spans x 2 to 3
## and y 0 to 1. A convex outline covers one unbroken run of cells per row, so the cost follows the rows it spans.

## An outline that reaches less than this share of a cell into it only touches it, as a wall tile touches its neighbours.
const TOUCH := 0.01

var _columns := 0
var _rows := 0
var _groups: Array[StringName] = []
var _channel_count := 0
var _key: RLObservationKey
var _cells := PackedFloat32Array()


## One channel per group; one for everything without groups.
static func channel_count_of(groups: Array[StringName]) -> int:
	return maxi(1, groups.size())


static func key_for(size: Vector2i, groups: Array[StringName]) -> RLObservationKey:
	return RLObservationKey.image(&"cells", size.y, size.x, channel_count_of(groups))


## Sizes the picture for `size` (columns, rows) and `groups`; does nothing while both stay the same.
func configure(size: Vector2i, groups: Array[StringName]) -> void:
	if size.x == _columns and size.y == _rows and groups == _groups:
		return
	_columns = size.x
	_rows = size.y
	_groups = groups.duplicate()
	_channel_count = channel_count_of(groups)
	_key = key_for(size, groups)
	_cells.resize(_key.size)
	begin()


## Empties every cell.
func begin() -> void:
	_cells.fill(0.0)


## The channels `collider` shows in: one for each of the groups it is in. Empty for an object the picture leaves out.
func channels_of(collider: Object, sensor: Node) -> PackedInt32Array:
	var channels := PackedInt32Array()
	var node := collider as Node
	if _groups.is_empty():
		channels.append(0)
	elif node != null:
		for channel in _groups.size():
			if node.is_in_group(_groups[channel]):
				channels.append(channel)
	if not channels.is_empty() and _is_going_before(node, sensor):
		channels.clear()
	return channels


## Whether the node, or one it is below, was freed with queue_free(), so it is gone when the tick is over. What goes together
## with the sensor is still there for it: its last picture shows the arena it was in.
static func _is_going_before(node: Node, sensor: Node) -> bool:
	while node != null and not node.is_ancestor_of(sensor):
		if node.is_queued_for_deletion():
			return true
		node = node.get_parent()
	return false


## Fills the cells a convex outline covers, given its corners in order. Two corners are a line.
func cover_polygon(corners: PackedVector2Array, channels: PackedInt32Array) -> void:
	var low := corners[0]
	var high := low
	for corner in corners:
		low = low.min(corner)
		high = high.max(corner)
	if cover_by_bounds(low, high, channels):
		return
	var top := maxi(floori(low.y + TOUCH), 0)
	var bottom := mini(ceili(high.y - TOUCH) - 1, _rows - 1)
	if _is_upright_rectangle(corners, low, high):
		_cover_rows(top, bottom, low.x, high.x, channels)
		return
	for row in range(top, bottom + 1):
		_cover_row_of_polygon(row, corners, channels)


## Fills the cells an ellipse covers: `center`, and the two half axes a circle's own axes became.
func cover_ellipse(center: Vector2, axis_a: Vector2, axis_b: Vector2, channels: PackedInt32Array) -> void:
	var reach := Vector2(Vector2(axis_a.x, axis_b.x).length(), Vector2(axis_a.y, axis_b.y).length())
	if cover_by_bounds(center - reach, center + reach, channels):
		return
	var top := floori(center.y - reach.y + TOUCH)
	var bottom := ceili(center.y + reach.y - TOUCH) - 1
	var shear := axis_a.x * axis_a.y + axis_b.x * axis_b.y
	var slope := shear / (reach.y * reach.y)
	var half_width := absf(axis_a.cross(axis_b)) / reach.y
	var height_at_right_end := shear / reach.x
	for row in range(maxi(top, 0), mini(bottom, _rows - 1) + 1):
		var above := -reach.y if row == top else row + TOUCH - center.y
		var below := reach.y if row == bottom else row + 1.0 - TOUCH - center.y
		var at_left := clampf(-height_at_right_end, above, below)
		var at_right := clampf(height_at_right_end, above, below)
		_cover_rows(row, row,
				center.x + slope * at_left - half_width * sqrt(maxf(0.0, 1.0 - (at_left / reach.y) ** 2)),
				center.x + slope * at_right + half_width * sqrt(maxf(0.0, 1.0 - (at_right / reach.y) ** 2)), channels)


## Handles a convex outline whose bounds alone tell its cells: outside the grid, or in one row or column, as small objects
## are. False when its form matters; then nothing was filled.
func cover_by_bounds(low: Vector2, high: Vector2, channels: PackedInt32Array) -> bool:
	if high.x < 0.0 or high.y < 0.0 or low.x > _columns or low.y > _rows:
		return true
	var top := floori(low.y + TOUCH)
	var bottom := ceili(high.y - TOUCH) - 1
	if bottom > top and ceili(high.x - TOUCH) - 1 > floori(low.x + TOUCH):
		return false
	_cover_rows(maxi(top, 0), mini(maxi(top, bottom), _rows - 1), low.x, high.x, channels)
	return true


func cover_cell(column: int, row: int, channels: PackedInt32Array) -> void:
	var cell := (row * _columns + column) * _channel_count
	for channel in channels:
		_cells[cell + channel] = 1.0


## Whether something of `channel` is in the cell.
func is_covered(column: int, row: int, channel: int) -> bool:
	return _cells[(row * _columns + column) * _channel_count + channel] > 0.0


func write(obs: RLObservationWriter) -> void:
	obs.add(_key, _cells)


## The part of the outline inside one row reaches from its leftmost to its rightmost point there: corners in the row, and
## where edges cross the row's two borders.
func _cover_row_of_polygon(row: int, corners: PackedVector2Array, channels: PackedInt32Array) -> void:
	var above := row + TOUCH
	var below := row + 1.0 - TOUCH
	var left := INF
	var right := -INF
	var from := corners[corners.size() - 1]
	for to in corners:
		if to.y >= above and to.y <= below:
			left = minf(left, to.x)
			right = maxf(right, to.x)
		if (from.y < above) != (to.y < above):
			var x := from.x + (to.x - from.x) * (above - from.y) / (to.y - from.y)
			left = minf(left, x)
			right = maxf(right, x)
		if (from.y < below) != (to.y < below):
			var x := from.x + (to.x - from.x) * (below - from.y) / (to.y - from.y)
			left = minf(left, x)
			right = maxf(right, x)
		from = to
	if left <= right:
		_cover_rows(row, row, left, right, channels)


## Fills the cells from `left` to `right` in every row from `top` to `bottom`. An object thinner than TOUCH is still in one
## cell.
func _cover_rows(top: int, bottom: int, left: float, right: float, channels: PackedInt32Array) -> void:
	var first := floori(left + TOUCH)
	var last := mini(maxi(first, ceili(right - TOUCH) - 1), _columns - 1)
	first = maxi(first, 0)
	for row in range(top, bottom + 1):
		var cell := (row * _columns + first) * _channel_count
		for column in range(first, last + 1):
			for channel in channels:
				_cells[cell + channel] = 1.0
			cell += _channel_count


static func _is_upright_rectangle(corners: PackedVector2Array, low: Vector2, high: Vector2) -> bool:
	if corners.size() != 4:
		return false
	for corner in corners:
		if minf(corner.x - low.x, high.x - corner.x) > TOUCH * 0.1 or minf(corner.y - low.y, high.y - corner.y) > TOUCH * 0.1:
			return false
	return true
