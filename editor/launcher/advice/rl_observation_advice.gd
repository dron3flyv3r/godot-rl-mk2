@tool
class_name RLObservationAdvice
extends RLCheckAdvice
## The fixes for observations that are out of range or not numbers.


func codes() -> Array[StringName]:
	return [RLObservationRangeRule.OUT_OF_RANGE, RLObservationRangeRule.NOT_FINITE, RLObservationWriter.BAD_RANGE,
			RLObservationWriter.BAD_SCALED]


func how_to_fix(diagnostic: RLDiagnostic) -> String:
	match diagnostic.code:
		RLObservationRangeRule.OUT_OF_RANGE:
			return "Widen the observation's range where it is declared, or scale the value into it before adding it."
		RLObservationRangeRule.NOT_FINITE:
			return "Guard the computation behind the value (a division by zero or a missing node gives infinity or NaN)."
		RLObservationWriter.BAD_RANGE:
			return "Give the observation a low below its high."
		RLObservationWriter.BAD_SCALED:
			return "Declare the observation's range as a low below a high, with scaling on or off."
	return ""
