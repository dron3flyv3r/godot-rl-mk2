@tool
extends RefCounted
## Reads a run's metrics file (metrics.bin, written by the C# MetricsWriter) as it grows: poll() reads only the bytes
## added since the last call and keeps a record cut in half for the next. Each metric the file defines becomes an
## RLMetric (name, group, format, reduce, label) with a MetricSeries; look one up by its key (series(), with the
## RLStd.RLMetrics names or a game's RLMetric). A file that shrank (a new run in the same place) is read again from
## the start. Preloaded, no class_name.
##
## Format: "GDRLMET2", then records. Define: u8 0, u16 id, u8 group, u8 format, u8 reduce, u16 name length, name,
## u16 label length, label (UTF-8). Value: u8 1, u16 id, i64 step, f64 wall seconds, f32 value. Little-endian.

const RLMetricSeries := preload("res://addons/godot_rl/editor/common/metric_series.gd")
const RLLessonChange := preload("res://addons/godot_rl/editor/common/lesson_change.gd")

const MAGIC := "GDRLMET2"
const DEFINE := 0
const VALUE := 1
const VALUE_SIZE := 1 + 2 + 8 + 8 + 4
## Error: A run's metrics file cannot be read.
## Fix: The run folder is damaged or from another version: train again, or remove the run.
const BAD_FILE := &"metrics.bad_file"

var path := ""
## The problem that stopped reading (not a metrics file, an unknown record), or null.
var problem: RLDiagnostic

var _offset := 0
var _header_read := false
var _pending := PackedByteArray()
var _by_id := {}
var _by_name := {}
var _order: Array[RLMetricSeries] = []


func _init(path_: String) -> void:
	path = path_


## Reads what was added since the last poll; returns the number of new points.
func poll() -> int:
	if problem != null or not FileAccess.file_exists(path):
		return 0
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return 0
	var length := file.get_length()
	if length < _offset:
		_restart()
	if length == _offset:
		return 0
	file.seek(_offset)
	var bytes := file.get_buffer(length - _offset)
	_offset += bytes.size()
	_pending.append_array(bytes)
	return _parse()


## Every metric the file defined, in definition order.
func metrics() -> Array[RLMetric]:
	var found: Array[RLMetric] = []
	for series_ in _order:
		found.append(series_.metric)
	return found


## The series of a metric by its name (an RLStd.RLMetrics key), or null when the file has none.
func series(name: StringName) -> RLMetricSeries:
	return _by_name.get(name)


func series_of(metric: RLMetric) -> RLMetricSeries:
	return series(metric.name)


## Every series of a group (RLMetric.RLMetricGroup): REWARD gives the reward by source.
func in_group(group: RLMetric.RLMetricGroup) -> Array[RLMetricSeries]:
	var found: Array[RLMetricSeries] = []
	for series_ in _order:
		if series_.metric.group == group:
			found.append(series_)
	return found


## Every lesson change, from the curriculum lesson series.
func lesson_changes() -> Array[RLLessonChange]:
	var changes: Array[RLLessonChange] = []
	var lessons := series(RLStd.RLMetrics.LESSON)
	if lessons == null:
		return changes
	for i in range(1, lessons.size()):
		var before := int(lessons.values[i - 1])
		var now := int(lessons.values[i])
		if now != before:
			changes.append(RLLessonChange.new(lessons.steps[i], lessons.times[i], before, now))
	return changes


func _restart() -> void:
	_offset = 0
	_header_read = false
	_pending.clear()
	_by_id.clear()
	_by_name.clear()
	_order.clear()


func _parse() -> int:
	var at := 0
	if not _header_read:
		if _pending.size() < MAGIC.length():
			return 0
		if _pending.slice(0, MAGIC.length()).get_string_from_ascii() != MAGIC:
			problem = RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, BAD_FILE, path, "Not a GodotRL metrics file (%s)." % MAGIC)
			return 0
		_header_read = true
		at = MAGIC.length()
	var points := 0
	var reader := StreamPeerBuffer.new()
	reader.data_array = _pending
	while at < _pending.size():
		var used := _record_at(reader, at)
		if used < 0:
			return points
		if used == 0:
			break
		if _pending[at] == VALUE:
			points += 1
		at += used
	_pending = _pending.slice(at)
	return points


## Reads the record at `at`: its size, 0 when it is not all there yet, -1 when it is not a record.
func _record_at(reader: StreamPeerBuffer, at: int) -> int:
	var left := _pending.size() - at
	var kind := _pending[at]
	if kind == VALUE:
		if left < VALUE_SIZE:
			return 0
		reader.seek(at + 1)
		var id := reader.get_u16()
		var step := reader.get_64()
		var time := reader.get_double()
		var value := reader.get_float()
		var target: RLMetricSeries = _by_id.get(id)
		if target != null:
			target.append(step, time, value)
		return VALUE_SIZE
	if kind == DEFINE:
		if left < 8:
			return 0
		var name_length := _pending.decode_u16(at + 6)
		if left < 8 + name_length + 2:
			return 0
		var label_length := _pending.decode_u16(at + 8 + name_length)
		var size := 8 + name_length + 2 + label_length
		if left < size:
			return 0
		var id := _pending.decode_u16(at + 1)
		var name := StringName(_pending.slice(at + 8, at + 8 + name_length).get_string_from_utf8())
		var label := _pending.slice(at + 10 + name_length, at + size).get_string_from_utf8()
		var metric := RLMetric.new(name, _pending[at + 3], _pending[at + 4], _pending[at + 5], label)
		var defined := RLMetricSeries.new(metric)
		if _by_name.has(name):
			defined = _by_name[name]
		else:
			_by_name[name] = defined
			_order.append(defined)
		_by_id[id] = defined
		return size
	problem = RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, BAD_FILE, path, "Unknown record kind %d." % kind)
	return -1
