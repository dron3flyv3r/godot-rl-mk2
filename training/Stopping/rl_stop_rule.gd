@tool
@abstract
class_name RLStopRule
extends Resource
## A stop rule written in GDScript. Set it as the Rule of an RLStopByRule node under the Academy. Training asks
## _stop_reason after every update and about once a second: return why training should end, or "" to go on.
## Every training session works on its own copy of the rule, so a variable the rule keeps (a best reward, a count)
## starts fresh in each session, and again when a run is resumed.


## Why training should end now ("collected every coin"), or "" to go on.
@abstract func _stop_reason(progress: RLTrainingProgress) -> String
