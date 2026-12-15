class_name RLDiagnostic
extends RefCounted
## One problem: severity, code, path, message. Formats exactly like the C# Diagnostic.

enum Severity { INFO, WARNING, ERROR }

var severity: Severity = Severity.ERROR
var code: StringName
var path: String
var message: String


static func make(severity_: Severity, code_: StringName, path_: String, message_: String) -> RLDiagnostic:
	var d := RLDiagnostic.new()
	d.severity = severity_
	d.code = code_
	d.path = path_
	d.message = message_
	return d


## From the JSON form C# writes: {"severity": "error", "code", "path", "message"}.
static func from_dict(data: Dictionary) -> RLDiagnostic:
	var names := {"info": Severity.INFO, "warning": Severity.WARNING, "error": Severity.ERROR}
	return make(names.get(String(data.get("severity", "error")), Severity.ERROR),
			StringName(data.get("code", "")), String(data.get("path", "")), String(data.get("message", "")))


## "<path>: <message> [<code>]", or "<message> [<code>]" without a path.
func format() -> String:
	if path.is_empty():
		return "%s [%s]" % [message, code]
	return "%s: %s [%s]" % [path, message, code]
