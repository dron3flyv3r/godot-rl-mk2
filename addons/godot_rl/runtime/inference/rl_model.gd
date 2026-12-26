@tool
class_name RLModel
extends Resource
## A trained model (.rlmodel): what it expects and what it learned. Readable without .NET.
##
## File: "GDRL", u16 LE version, u32 LE header length, UTF-8 JSON header, float32 LE weights.

const MAGIC := "GDRL"
const NEWEST_READABLE := 5
const OLDEST_READABLE := 5
const HEADER_OFFSET := 10

## Diagnostic codes, the same as GodotRL.Models.ModelFile's (a test compares them).
const BAD_MAGIC := &"model.bad_magic"
const TOO_NEW := &"model.too_new"
const TOO_OLD := &"model.too_old"
const TRUNCATED := &"model.truncated"
const BAD_HEADER := &"model.bad_header"
const UNREADABLE := &"model.unreadable"
## Warning: The model was trained deciding at another rate than this agent decides, so it may act poorly.
## Fix: Set the agent's (or behavior's) Decision Mode and Decision Period to the ones the model was trained with, or train
## again.
const DECISION_PERIOD_DIFFERS := &"model.decision_period_differs"

## What the model expects and how it was trained.
@export var header: RLModelHeader
## The learned numbers of the network, all layers in one array.
@export var weights := PackedFloat32Array()

var _shared_policy: WeakRef


## The model in `bytes`, such as a download. Null when it is not a model that can be read; `diagnostics` then says why.
static func from_bytes(bytes: PackedByteArray, diagnostics: Array[RLDiagnostic] = []) -> RLModel:
	if bytes.size() < HEADER_OFFSET:
		return _fail(diagnostics, TRUNCATED, "The data is too short to be an .rlmodel file.")
	if bytes.slice(0, 4).get_string_from_ascii() != MAGIC:
		return _fail(diagnostics, BAD_MAGIC, "Not an .rlmodel file (bad magic bytes).")
	var version := bytes.decode_u16(4)
	if version > NEWEST_READABLE:
		return _fail(diagnostics, TOO_NEW,
				"Model format %d needs a newer GodotRL (this one reads up to %d)." % [version, NEWEST_READABLE])
	if version < OLDEST_READABLE:
		return _fail(diagnostics, TOO_OLD,
				"Model format %d is too old (this GodotRL reads %d); export the model again." % [version, OLDEST_READABLE])
	var header_end := HEADER_OFFSET + bytes.decode_u32(6)
	if header_end > bytes.size():
		return _fail(diagnostics, TRUNCATED, "The header runs past the end of the file.")
	var weight_bytes := bytes.size() - header_end
	if weight_bytes % 4 != 0:
		return _fail(diagnostics, TRUNCATED, "The weight data ends inside a value.")
	var json := JSON.new()
	if json.parse(bytes.slice(HEADER_OFFSET, header_end).get_string_from_utf8()) != OK or not json.data is Dictionary:
		return _fail(diagnostics, BAD_HEADER, "The header is not a JSON object.")
	var parsed := RLModelHeader.from_json(json.data, diagnostics)
	if parsed == null:
		return null
	if parsed.version != version:
		return _fail(diagnostics, BAD_HEADER, "The header says format %d, the file %d." % [parsed.version, version], "format")
	@warning_ignore("integer_division")
	var weight_values := weight_bytes / 4
	if weight_values < parsed.weight_count:
		return _fail(diagnostics, TRUNCATED, "The file holds %d of the %d weights." % [weight_values, parsed.weight_count])
	if weight_values > parsed.weight_count:
		return _fail(diagnostics, BAD_HEADER, "The file holds %d weights, the header names %d." % [weight_values, parsed.weight_count])
	var model := RLModel.new()
	model.header = parsed
	model.weights = bytes.slice(header_end).to_float32_array()
	return model


## Reads a model file from disk, such as one a player brings. Null when it cannot; `diagnostics` then says why.
##
## For a model of your project use load(): an exported game holds the imported resource, not the file.
static func load_file(path: String, diagnostics: Array[RLDiagnostic] = []) -> RLModel:
	var bytes := FileAccess.get_file_as_bytes(path)
	if bytes.is_empty():
		diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, UNREADABLE, path, "The file cannot be read."))
		return null
	return from_bytes(bytes, diagnostics)


## A copy of `count` weights starting at `offset`.
func block(offset: int, count: int) -> PackedFloat32Array:
	return weights.slice(offset, offset + count)


## The `RLPolicy` that runs this model, shared by everyone who asks while one of them holds it. Null when the model
## cannot run; `diagnostics` then says why.
##
## It runs in C# in a game with .NET, and in GDScript in every other game and in the editor.
##
## The model keeps only a weak reference, so it does not keep its policy alive.
func shared_policy(diagnostics: Array[RLDiagnostic] = []) -> RLPolicy:
	var policy: RLPolicy = _shared_policy.get_ref() if _shared_policy != null else null
	if policy == null:
		policy = RLPolicy.fastest_of(self, diagnostics)
		_shared_policy = weakref(policy) if policy != null else null
	return policy


static func _fail(diagnostics: Array[RLDiagnostic], code: StringName, message: String, path := "") -> RLModel:
	diagnostics.append(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, path, message))
	return null
