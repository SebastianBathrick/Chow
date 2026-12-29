// Two teams of units move along a line and fight. Everything is a whole number, and the random
// numbers come from the script, so every language plays out the same battle.
//
// The host runs this once and then calls step for each battle. Running the whole script every time
// would define the class anew, and IronPython then has to work out every use of it again.
class Unit {
    constructor(team, health, speed) {
        this.team = team;
        this.health = health;
        this.speed = speed;
        this.position = 0;
    }

    move(steps) {
        this.position = (this.position + steps * this.speed) % 100;
    }

    takeHit(damage) {
        this.health = this.health - damage;
        return this.health <= 0;
    }
}

function nextRandom(seed) {
    return (seed * 171 + 11213) % 53125;
}

function distance(a, b) {
    if (a.position > b.position) {
        return a.position - b.position;
    }
    return b.position - a.position;
}

function findTarget(unit, units) {
    let best = null;
    let bestDistance = 1000;
    for (const other of units) {
        if (other.team !== unit.team && other.health > 0) {
            const gap = distance(unit, other);
            if (gap < bestDistance) {
                best = other;
                bestDistance = gap;
            }
        }
    }
    return best;
}

function survivors(units) {
    const kept = [];
    for (const unit of units) {
        if (unit.health > 0) {
            kept.push(unit);
        }
    }
    return kept;
}

function checksum(units, gold) {
    let t = 0;
    for (const unit of units) {
        t = (t * 31 + unit.position * 7 + unit.health) % 1000003;
    }
    for (const amount of gold.values()) {
        t = t + amount;
    }
    return t;
}

function step(seed) {
    const gold = new Map([["red", 100], ["blue", 100]]);
    const alive = new Map([["red", 0], ["blue", 0]]);
    const teams = ["red", "blue"];
    let units = [];
    for (let tick = 0; tick < 40; tick++) {
        for (const team of teams) {
            gold.set(team, gold.get(team) + 10);
            while (gold.get(team) >= 10 && alive.get(team) < 12) {
                seed = nextRandom(seed);
                units.push(new Unit(team, 10 + seed % 10, 1 + seed % 3));
                gold.set(team, gold.get(team) - 10);
                alive.set(team, alive.get(team) + 1);
            }
        }
        for (const unit of units) {
            if (unit.health > 0) {
                seed = nextRandom(seed);
                unit.move(1 + seed % 5);
                const target = findTarget(unit, units);
                if (target !== null && distance(unit, target) <= 10) {
                    if (target.takeHit(1 + Math.floor(seed / 10000))) {
                        gold.set(unit.team, gold.get(unit.team) + 5);
                        alive.set(target.team, alive.get(target.team) - 1);
                    }
                }
            }
        }
        units = survivors(units);
    }
    return checksum(units, gold);
}
