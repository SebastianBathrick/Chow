def score(unit):
    if unit["health"] < unit["armor"]:
        return unit["speed"]
    return (unit["health"] - unit["armor"]) * unit["speed"] + unit["x"] + unit["y"]
