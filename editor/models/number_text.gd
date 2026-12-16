@tool
extends RefCounted
## Numbers as the Models page writes them. Preloaded, no class_name.


## 960000 -> "960,000".
static func grouped(value: int) -> String:
	var digits := str(absi(value))
	var text := ""
	for i in digits.length():
		if i > 0 and (digits.length() - i) % 3 == 0:
			text += ","
		text += digits[i]
	return "-" + text if value < 0 else text


## A reward with two decimals; "not recorded" for null.
static func reward(value: Variant) -> String:
	return String.num(float(value), 2) if value != null else "not recorded"


## 15.0 -> "15", 7.5 -> "7.5": one decimal at most.
static func compact(value: float) -> String:
	var rounded := snappedf(value, 0.1)
	return str(int(rounded)) if is_equal_approx(rounded, round(rounded)) else String.num(rounded, 1)
