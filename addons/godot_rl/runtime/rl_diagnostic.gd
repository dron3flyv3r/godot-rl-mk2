class_name RLDiagnostic
extends RefCounted
## One problem GodotRL found, or one you report: how bad it is, a code that names it, where it is, and a message.
##
## Formats exactly like the C# Diagnostic.

## How bad a problem is.
enum RLSeverity {
	## A line that says something passed or what will run.
	INFO,
	## Worth a look; the run goes on.
	WARNING,
	## Something is broken; it fails the scene check.
	ERROR,
}

## How bad the problem is.
var severity: RLSeverity = RLSeverity.ERROR
## What kind of problem it is, such as `observation.out_of_range`. Code compares this, never the message.
var code: StringName
## Where the problem is: a node path, a file or a setting's name. Empty when it has no place.
var path: String
## What is wrong, in words.
var message: String


## A new diagnostic with the four values.
static func make(severity_: RLSeverity, code_: StringName, path_: String, message_: String) -> RLDiagnostic:
	var d := RLDiagnostic.new()
	d.severity = severity_
	d.code = code_
	d.path = path_
	d.message = message_
	return d


# docs: internal
## From the JSON form C# writes: {"severity": "error", "code", "path", "message"}.
static func from_dict(data: Dictionary) -> RLDiagnostic:
	var names := {"info": RLSeverity.INFO, "warning": RLSeverity.WARNING, "error": RLSeverity.ERROR}
	return make(names.get(String(data.get("severity", "error")), RLSeverity.ERROR),
			StringName(data.get("code", "")), String(data.get("path", "")), String(data.get("message", "")))


## The one-line form: `<path>: <message> [<code>]`, or `<message> [<code>]` without a path.
func format() -> String:
	if path.is_empty():
		return "%s [%s]" % [message, code]
	return "%s: %s [%s]" % [path, message, code]
