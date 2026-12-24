@tool
class_name RLLog
extends RefCounted
## GodotRL's log. Messages start with `GodotRL: ` in the Output panel; a diagnostic reported here also shows in the
## scene check.
##
## Formatted exactly like the C# RLLog. Every diagnostic reported (report(), warn_once(), error_once()) also reaches
## the listeners, which collect them (the scene check, the editor link), and so does every diagnostic the C# log reports
## (deliver()).

const PREFIX := "GodotRL: "

static var _seen := {}
static var _listeners: Array[Callable] = []


## Prints a line. It is no diagnostic: the scene check does not see it.
static func info(message: String) -> void:
	print(PREFIX + message)


## Shows a warning. It is no diagnostic: the scene check does not see it.
static func warn(message: String) -> void:
	push_warning(PREFIX + message)


## Shows an error. It is no diagnostic: the scene check does not see it.
static func error(message: String) -> void:
	push_error(PREFIX + message)


## Shows a diagnostic as its severity says and hands it to the listeners, every time it is called.
static func report(diagnostic: RLDiagnostic) -> void:
	deliver(diagnostic)
	match diagnostic.severity:
		RLDiagnostic.RLSeverity.ERROR:
			error(diagnostic.format())
		RLDiagnostic.RLSeverity.WARNING:
			warn(diagnostic.format())
		_:
			info(diagnostic.format())


## Reports a warning the first time this code is seen at this path, and stays quiet after that.
static func warn_once(code: StringName, message: String, path := "") -> void:
	if is_new(code, path):
		report(RLDiagnostic.make(RLDiagnostic.RLSeverity.WARNING, code, path, message))


## Like warn_once(), for an error.
static func error_once(code: StringName, message: String, path := "") -> void:
	if is_new(code, path):
		report(RLDiagnostic.make(RLDiagnostic.RLSeverity.ERROR, code, path, message))


## True the first time this code and path are asked about, and records them: warn_once() and error_once() then stay
## quiet for the pair.
static func is_new(code: StringName, path := "") -> bool:
	var key := "%s|%s" % [code, path]
	if _seen.has(key):
		return false
	_seen[key] = true
	return true


# docs: internal
static func reset_once() -> void:
	_seen.clear()


# docs: internal
## Hands a diagnostic to the listeners without printing it: one the C# log already printed (log_contract.gd).
static func deliver(diagnostic: RLDiagnostic) -> void:
	for listener in _listeners:
		listener.call(diagnostic)


## Calls `listener(diagnostic: RLDiagnostic)` with every diagnostic reported from now on, the C# ones included.
static func add_listener(listener: Callable) -> void:
	if not _listeners.has(listener):
		_listeners.append(listener)


## Stops calling a listener; remove yours before its node goes away.
static func remove_listener(listener: Callable) -> void:
	_listeners.erase(listener)
