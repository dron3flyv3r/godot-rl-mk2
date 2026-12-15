@tool
class_name RLModel
extends Resource
## A trained policy (.rlmodel): the JSON header and the float32 weights. Readable without .NET.
## File: "GDRL", u16 LE version, u32 LE header length, UTF-8 JSON header, float32 LE weights.

const MAGIC := "GDRL"
const NEWEST_READABLE := 5

@export var header: RLModelHeader
@export var weights := PackedFloat32Array()


## Reads a model from file bytes; null (with diagnostics) when it cannot.
static func from_bytes(bytes: PackedByteArray, diagnostics: Array[RLDiagnostic] = []) -> RLModel:
	push_error("RLModel.from_bytes: not implemented")
	return null


static func load_file(path: String, diagnostics: Array[RLDiagnostic] = []) -> RLModel:
	var bytes := FileAccess.get_file_as_bytes(path)
	if bytes.is_empty():
		diagnostics.append(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, &"model.unreadable", path, "The file cannot be read."))
		return null
	return from_bytes(bytes, diagnostics)


## The weights of one {offset, count} block.
func block(offset: int, count: int) -> PackedFloat32Array:
	return weights.slice(offset, offset + count)
