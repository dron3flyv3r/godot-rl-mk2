@tool
@abstract
class_name RLPlan
extends RefCounted
## What a form dialog (RLPlanDialog) does when confirmed, as data the dialog's choices fill in: Use Model, Export, adding
## or editing a chart. The dialog asks problem() after every change (OK is disabled while it is not empty) and calls
## perform() when confirmed.


## Why the plan cannot run as it is, in words for the user; empty when it can.
@abstract func problem() -> String


## Does it. Returns the problems that came up; none means everything was done.
@abstract func perform(context: RLEditorContext) -> Array[RLDiagnostic]
