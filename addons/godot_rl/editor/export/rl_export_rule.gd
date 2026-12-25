@tool
@abstract
class_name RLExportRule
extends RefCounted
## One thing an export without .NET looks for or changes. Each rule is one class_name script that extends this; it is found
## by its class, so a rule of your own is one new file.


## Looks at `contents`, changes in it what the exported game needs, and adds to `report` what the user should know. An
## error keeps the export from starting. The project itself is never changed.
@abstract func apply(contents: RLExportContents, report: Array[RLDiagnostic]) -> void
