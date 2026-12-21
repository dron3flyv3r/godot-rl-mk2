@tool
extends RefCounted
## The sections a run or a live session reports, by key, read on demand into their typed readers (RLRunSection) and
## kept until the data changes. Preloaded, no class_name.

var _data := {}
var _read := {}


func _init(data: Dictionary = {}) -> void:
	_data = data


## The section `reader` (an RLRunSection script) reads, filled from its object ({} when absent).
func of(reader: Script) -> RLRunSection:
	var section: RLRunSection = _read.get(reader)
	if section != null:
		return section
	section = reader.new()
	var value: Variant = _data.get(String(section.key()))
	section.read(value if value is Dictionary else {})
	_read[reader] = section
	return section


func has(reader: Script) -> bool:
	var section: RLRunSection = reader.new()
	return _data.get(String(section.key())) is Dictionary


## Every section key the run holds, its own and those no reader knows.
func keys() -> PackedStringArray:
	return PackedStringArray(_data.keys())
