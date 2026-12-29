# Two teams of units move along a line and fight. Everything is a whole number, and the random
# numbers come from the script, so every language plays out the same battle.
#
# The host runs this once and then calls step for each battle. Running the whole script every time
# would define the class anew, and IronPython then has to work out every use of it again.
class Unit:
    def __init__(self, team, health, speed):
        self.team = team
        self.health = health
        self.speed = speed
        self.position = 0

    def move(self, steps):
        self.position = (self.position + steps * self.speed) % 100

    def take_hit(self, damage):
        self.health = self.health - damage
        return self.health <= 0

def next_random(seed):
    return (seed * 171 + 11213) % 53125

def distance(a, b):
    if a.position > b.position:
        return a.position - b.position
    return b.position - a.position

def find_target(unit, units):
    best = None
    best_distance = 1000
    for other in units:
        if other.team != unit.team and other.health > 0:
            gap = distance(unit, other)
            if gap < best_distance:
                best = other
                best_distance = gap
    return best

def survivors(units):
    kept = []
    for unit in units:
        if unit.health > 0:
            kept.append(unit)
    return kept

def checksum(units, gold):
    t = 0
    for unit in units:
        t = (t * 31 + unit.position * 7 + unit.health) % 1000003
    for team in gold:
        t = t + gold[team]
    return t

def step(seed):
    gold = {"red": 100, "blue": 100}
    alive = {"red": 0, "blue": 0}
    teams = ["red", "blue"]
    units = []
    for tick in range(40):
        for team in teams:
            gold[team] = gold[team] + 10
            while gold[team] >= 10 and alive[team] < 12:
                seed = next_random(seed)
                units.append(Unit(team, 10 + seed % 10, 1 + seed % 3))
                gold[team] = gold[team] - 10
                alive[team] = alive[team] + 1
        for unit in units:
            if unit.health > 0:
                seed = next_random(seed)
                unit.move(1 + seed % 5)
                target = find_target(unit, units)
                if target is not None and distance(unit, target) <= 10:
                    if target.take_hit(1 + seed // 10000):
                        gold[unit.team] = gold[unit.team] + 5
                        alive[target.team] = alive[target.team] - 1
        units = survivors(units)
    return checksum(units, gold)
