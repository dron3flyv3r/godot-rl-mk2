@tool
extends RefCounted
## How a run's name is shown in a list. The Academy names a run after the time it started ("20261216_231843"); a list that
## cuts such names short shows rows that look alike, so a timestamp name is shown by its day and minute ("12-16 23:18"),
## with its seconds when another run started in the same minute ("12-16 23:18:43"), and whole when even that is shared. A
## name the user gave is shown as it is. Preloaded, no class_name.

const DATE_DIGITS := 8
const TIME_DIGITS := 6
const MONTH_AT := 4
const DAY_AT := 6
const MINUTE_AT := 2
const SECOND_AT := 4
const PART_DIGITS := 2

## How much of a timestamp name is shown, from the shortest.
enum RLDetail { MINUTE, SECOND, WHOLE }


## "20261216_231843" -> "12-16 23:18"; any other name as it is.
static func short(run_name: String) -> String:
	return shown(run_name, RLDetail.MINUTE)


## The name at `detail`: "12-16 23:18", "12-16 23:18:43" or "20261216_231843"; a name that is no timestamp as it is.
static func shown(run_name: String, detail: RLDetail) -> String:
	if detail == RLDetail.WHOLE or not _is_timestamp(run_name):
		return run_name
	var parts := run_name.split("_")
	var text := "%s-%s %s:%s" % [parts[0].substr(MONTH_AT, PART_DIGITS), parts[0].substr(DAY_AT, PART_DIGITS),
			parts[1].substr(0, PART_DIGITS), parts[1].substr(MINUTE_AT, PART_DIGITS)]
	return text if detail == RLDetail.MINUTE else "%s:%s" % [text, parts[1].substr(SECOND_AT, PART_DIGITS)]


## Every name of `run_names` as a list of them shows it: each as short as it can be while no two different names look
## alike. The same name given twice (two behaviors of one run) is shown the same.
static func shorten_all(run_names: PackedStringArray) -> Dictionary[String, String]:
	var details: Dictionary[String, RLDetail] = {}
	for run_name in run_names:
		details[run_name] = RLDetail.MINUTE
	var clashing := true
	while clashing:
		clashing = false
		var names_by_text := {}
		for run_name in details:
			(names_by_text.get_or_add(shown(run_name, details[run_name]), []) as Array).append(run_name)
		for alike: Array in names_by_text.values():
			if alike.size() < 2:
				continue
			for run_name: String in alike:
				if details[run_name] != RLDetail.WHOLE:
					details[run_name] = (details[run_name] + 1) as RLDetail
					clashing = true
	var texts: Dictionary[String, String] = {}
	for run_name in details:
		texts[run_name] = shown(run_name, details[run_name])
	return texts


static func _is_timestamp(run_name: String) -> bool:
	var parts := run_name.split("_")
	return parts.size() == 2 and parts[0].length() == DATE_DIGITS and parts[1].length() == TIME_DIGITS \
			and parts[0].is_valid_int() and parts[1].is_valid_int()
