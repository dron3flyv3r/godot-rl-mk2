@tool
@abstract
class_name RLOpponentRule
extends Resource
## Your own way to choose opponents, in GDScript: extend it, and set it as the Rule of an RLSamplerByRule.


## How likely a saved version is to be the next opponent, against the others: 0 for never, and twice as much is twice as often.
## `age` is 0 for the newest saved version, 1 for the one before it, and so on.
@abstract func _weight(rating: float, age: int, own_rating: float) -> float
