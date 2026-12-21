@tool
class_name RLLog
extends RefCounted
## GodotRL's log, formatted exactly like the C# RLLog ("GodotRL: " prefix). Every diagnostic reported (report(),
## warn_once(), error_once()) also reaches the listeners, which collect them (the scene check, the editor link), and so
## does every diagnostic the C# log reports (deliver()).

const PREFIX := "GodotRL: "

static var _seen := {}
static var _listeners: Array[Callable] = []


static func info(message: String) -> void:
	print(PREFIX + message)


static func warn(message: String) -> void:
	push_warning(PREFIX + message)


static func error(message: String) -> void:
	push_error(PREFIX + message)


static func report(diagnostic: RLDiagnostic) -> void:
	deliver(diagnostic)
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
		report(RLDiagnostic.make(RLDiagnostic.Severity.WARNING, code, path, message))


static func error_once(code: StringName, message: String, path := "") -> void:
	if is_new(code, path):
		report(RLDiagnostic.make(RLDiagnostic.Severity.ERROR, code, path, message))


## True the first time (code, path) is seen; records it.
static func is_new(code: StringName, path := "") -> bool:
	var key := "%s|%s" % [code, path]
	if _seen.has(key):
		return false
	_seen[key] = true
	return true


static func reset_once() -> void:
	_seen.clear()


## Hands a diagnostic to the listeners without printing it: one the C# log already printed (log_contract.gd).
static func deliver(diagnostic: RLDiagnostic) -> void:
	for listener in _listeners:
		listener.call(diagnostic)


## `listener(diagnostic: RLDiagnostic)` is called with every diagnostic reported from now on.
static func add_listener(listener: Callable) -> void:
	if not _listeners.has(listener):
		_listeners.append(listener)


static func remove_listener(listener: Callable) -> void:
	_listeners.erase(listener)
