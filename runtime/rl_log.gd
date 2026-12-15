class_name RLLog
extends RefCounted
## GodotRL's log, formatted exactly like the C# RLLog ("GodotRL: " prefix).

const PREFIX := "GodotRL: "

static var _seen := {}


static func info(message: String) -> void:
	print(PREFIX + message)


static func warn(message: String) -> void:
	push_warning(PREFIX + message)


static func error(message: String) -> void:
	push_error(PREFIX + message)


static func report(diagnostic: RLDiagnostic) -> void:
	match diagnostic.severity:
		RLDiagnostic.Severity.ERROR:
			error(diagnostic.format())
		RLDiagnostic.Severity.WARNING:
			warn(diagnostic.format())
		_:
			info(diagnostic.format())


## Warns once per (code, path).
static func warn_once(code: StringName, message: String, path := "") -> void:
	if is_new(code, path):
		warn(RLDiagnostic.make(RLDiagnostic.Severity.WARNING, code, path, message).format())


static func error_once(code: StringName, message: String, path := "") -> void:
	if is_new(code, path):
		error(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, code, path, message).format())


## True the first time (code, path) is seen; records it.
static func is_new(code: StringName, path := "") -> bool:
	var key := "%s|%s" % [code, path]
	if _seen.has(key):
		return false
	_seen[key] = true
	return true


static func reset_once() -> void:
	_seen.clear()
