@tool
extends RefCounted
## How a run's name is shown in a list. The Academy names a run after the time it started ("20261216_231843"); a list that
## cuts such names short shows rows that look alike, so a timestamp name is shown by its day and minute ("12-16 23:18").
## A name the user gave is shown as it is. Preloaded, no class_name.

const DATE_DIGITS := 8
const TIME_DIGITS := 6
const MONTH_AT := 4
const DAY_AT := 6
const MINUTE_AT := 2
const PART_DIGITS := 2


## "20261216_231843" -> "12-16 23:18"; any other name as it is.
static func short(run_name: String) -> String:
	var parts := run_name.split("_")
	if parts.size() != 2 or parts[0].length() != DATE_DIGITS or parts[1].length() != TIME_DIGITS \
			or not parts[0].is_valid_int() or not parts[1].is_valid_int():
		return run_name
	return "%s-%s %s:%s" % [parts[0].substr(MONTH_AT, PART_DIGITS), parts[0].substr(DAY_AT, PART_DIGITS),
			parts[1].substr(0, PART_DIGITS), parts[1].substr(MINUTE_AT, PART_DIGITS)]
