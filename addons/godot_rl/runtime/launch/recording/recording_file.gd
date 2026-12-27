extends RefCounted
## Writes a recording (.rlrec): "GDRLREC1", the header's length and JSON (recording_header.gd), then records appended after
## each other, little-endian. Preloaded, no class_name.
##
##   step: u8 1, u16 agent, u32 episode, u32 step, observation (row_bytes.gd), u8[choices], f32[action size], f32 reward
##   end:  u8 2, u16 agent, u32 episode, u8 result (RL.EpisodeResult), f32 reward of the last step
##
## The choices are those of every choice action, one after the other: 1 where the agent was allowed to make it, 0 where not.
## A step's reward is that of the step before it. Records are collected and written together, whole ones only and at least
## twice a second, so a game that is killed leaves a file whose last record alone may be cut. Until it is closed the file has
## UNFINISHED behind its name, so nobody takes it for a whole one.

const MAGIC := "GDRLREC1"
const UNFINISHED := ".part"
const STEP := 1
const END := 2
const FLUSH_MSEC := 500
const FLUSH_BYTES := 1 << 20

const STEP_HEAD := 11
const END_SIZE := 12

var path := ""
var _file: FileAccess
var _pending := PackedByteArray()
var _flushed_at := 0


## False when the file cannot be made.
func open(path_: String, header: String) -> bool:
	path = path_
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(path.get_base_dir()))
	_file = FileAccess.open(path + UNFINISHED, FileAccess.WRITE)
	if _file == null:
		return false
	var json := header.to_utf8_buffer()
	_pending = MAGIC.to_ascii_buffer()
	_pending.resize(MAGIC.length() + 4)
	_pending.encode_u32(MAGIC.length(), json.size())
	_pending.append_array(json)
	return true


## `observation` as row_bytes.gd makes it; `mask` as the agent core has it.
func add_step(agent: int, episode: int, step: int, observation: PackedByteArray, mask: PackedByteArray, actions: PackedFloat32Array,
		reward: float) -> void:
	var at := _pending.size()
	_pending.resize(at + STEP_HEAD)
	_pending[at] = STEP
	_pending.encode_u16(at + 1, agent)
	_pending.encode_u32(at + 3, episode)
	_pending.encode_u32(at + 7, step)
	_pending.append_array(observation)
	_pending.append_array(mask)
	_pending.append_array(actions.to_byte_array())
	at = _pending.size()
	_pending.resize(at + 4)
	_pending.encode_float(at, reward)


func add_end(agent: int, episode: int, result: RL.EpisodeResult, reward: float) -> void:
	var at := _pending.size()
	_pending.resize(at + END_SIZE)
	_pending[at] = END
	_pending.encode_u16(at + 1, agent)
	_pending.encode_u32(at + 3, episode)
	_pending[at + 7] = result
	_pending.encode_float(at + 8, reward)


## Writes what is due; false when the disk did not take it.
func write_when_due() -> bool:
	if _pending.size() < FLUSH_BYTES and Time.get_ticks_msec() - _flushed_at < FLUSH_MSEC:
		return true
	return _write()


## Gives what a game left at `path` its name; true when there is something. A game that ended by itself has done so.
static func take(path_: String) -> bool:
	if FileAccess.file_exists(path_ + UNFINISHED):
		DirAccess.rename_absolute(ProjectSettings.globalize_path(path_ + UNFINISHED), ProjectSettings.globalize_path(path_))
	return FileAccess.file_exists(path_)


## Writes the rest and gives the file its name; false when the disk did not take it.
func close() -> bool:
	if _file == null:
		return true
	var is_written := _write()
	_file.close()
	_file = null
	return take(path) and is_written


func _write() -> bool:
	if _pending.is_empty():
		return true
	var is_written := _file.store_buffer(_pending)
	_file.flush()
	_pending.resize(0)
	_flushed_at = Time.get_ticks_msec()
	return is_written and _file.get_error() == OK
