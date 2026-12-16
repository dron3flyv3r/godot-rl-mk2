@tool
class_name RLObservationAdvice
extends RLCheckAdvice
## The fixes for observations that are out of range or not numbers.


func codes() -> Array[StringName]:
	return [&"observation.out_of_range", &"observation.not_finite", &"observation.bad_range", &"observation.bad_scaled"]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		&"observation.out_of_range":
			return "Widen the observation's range where it is declared, or scale the value into it before adding it."
		&"observation.not_finite":
			return "Guard the computation behind the value (a division by zero or a missing node gives infinity or NaN)."
		&"observation.bad_range":
			return "Give the observation a low below its high."
	return "Declare the observation's range as a low below a high, with scaling on or off."
