@tool
extends RefCounted
## A number of any size as a short text for a table or a chart ("0.0123", "1235", "1.5e-07", "∞"), and exact enough to
## read back for a copy ("0.1" also when the value crossed as a 32-bit float). Preloaded, no class_name.

const NOT_A_NUMBER := "NaN"
const INFINITE := "∞"
const SHORT_DIGITS := 4
const FLOAT32_DIGITS := 7
const FLOAT32_EXACT_DIGITS := 9
const FLOAT64_DIGITS := 15
const FLOAT64_EXACT_DIGITS := 17
## A value this near to a 32-bit float (as a share of its size) was one.
const FLOAT32_NOISE := 1e-12
## The powers of ten written without an exponent.
const LOWEST_PLAIN_POWER := -4
const HIGHEST_PLAIN_POWER := 8


## Four digits, more only for the whole part: 0.01234, 12.34, 1234567.
static func short(value: float) -> String:
	return significant(value, SHORT_DIGITS)


## As few digits as give the same number again.
static func exact(value: float) -> String:
	if not is_finite(value):
		return "nan" if is_nan(value) else ("inf" if value > 0.0 else "-inf")
	var near := _as_float32(value)
	if absf(near - value) > absf(value) * FLOAT32_NOISE:
		var long := significant(value, FLOAT64_DIGITS)
		return long if long.to_float() == value else significant(value, FLOAT64_EXACT_DIGITS)
	var text := significant(value, FLOAT32_DIGITS)
	return text if _as_float32(text.to_float()) == near else significant(value, FLOAT32_EXACT_DIGITS)


## `value` with `digits` significant digits, no trailing zeros, and an exponent when it is very large or very small.
static func significant(value: float, digits: int) -> String:
	if is_nan(value):
		return NOT_A_NUMBER
	if is_inf(value):
		return INFINITE if value > 0.0 else "-" + INFINITE
	if value == 0.0:
		return "0"
	var power := power_of_ten(value)
	if power < LOWEST_PLAIN_POWER or power > HIGHEST_PLAIN_POWER:
		return _with_exponent(value, power, digits)
	return _trimmed("%.*f" % [maxi(digits - 1 - power, 0), value])


## The power of ten of the first digit: 0 for 1 to 10, -1 for 0.1 to 1.
static func power_of_ten(value: float) -> int:
	return floori(log(absf(value)) / log(10.0) + 1e-12)


static func _with_exponent(value: float, power: int, digits: int) -> String:
	var mantissa := value / pow(10.0, power)
	if not is_finite(mantissa):
		mantissa = 0.0
	if absf(snappedf(mantissa, pow(10.0, 1 - digits))) >= 10.0:
		mantissa /= 10.0
		power += 1
	return "%se%d" % [_trimmed("%.*f" % [digits - 1, mantissa]), power]


static func _trimmed(text: String) -> String:
	return text.rstrip("0").trim_suffix(".") if text.contains(".") else text


static func _as_float32(value: float) -> float:
	return PackedFloat32Array([value])[0]
