@tool
@abstract
class_name RLCheckAdvice
extends RefCounted
## How to fix the problems a scene check names, when the fix depends on the diagnostic (its path or message) or the code
## is declared outside the plugin: each kind answers for the diagnostic codes it knows and says what to change. The
## plugin's own codes carry their fix beside their declaration, which the editor shows when no advice answers. A kind is
## one class_name script extending this, found among the project's global classes (check_advice.gd), so a feature that
## adds a check adds its advice as a new file.


## The diagnostic codes this advice answers for (RLDiagnostic.code).
@abstract func codes() -> Array[StringName]


## What to change to fix `diagnostic`, one sentence; empty when it has nothing to add.
@abstract func how_to_fix(diagnostic: RLDiagnostic) -> String
