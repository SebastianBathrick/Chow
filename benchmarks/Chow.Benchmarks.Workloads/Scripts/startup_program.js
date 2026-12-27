// Assigned to a var so the script can run more than once in the same globals:
// a class declaration can't be repeated.
var Inventory = class {
    constructor() {
        this.items = new Map();
        this.count = 0;
    }

    add(name, amount) {
        if (this.items.has(name)) {
            this.items.set(name, this.items.get(name) + amount);
        } else {
            this.items.set(name, amount);
            this.count = this.count + 1;
        }
        return this.items.get(name);
    }

    total() {
        let t = 0;
        for (const amount of this.items.values()) {
            t = t + amount;
        }
        return t;
    }
};

function clamp(value, low, high) {
    if (value < low) {
        return low;
    }
    if (value > high) {
        return high;
    }
    return value;
}

function average(values) {
    if (values.length === 0) {
        return 0;
    }
    let t = 0;
    for (const v of values) {
        t = t + v;
    }
    return Math.floor(t / values.length);
}

function makeScaler(factor) {
    return function (x) {
        return x * factor;
    };
}

function gcd(a, b) {
    while (b !== 0) {
        const r = a % b;
        a = b;
        b = r;
    }
    return a;
}

function describe(score) {
    if (score >= 90) {
        return "high";
    } else if (score >= 50) {
        return "middle";
    } else {
        return "low";
    }
}

function run() {
    const inventory = new Inventory();
    inventory.add("ore", 5);
    inventory.add("wood", 7);
    inventory.add("ore", 4);
    const double = makeScaler(2);
    const scores = [clamp(120, 0, 100), clamp(-5, 0, 100), 42];
    const label = describe(average(scores));
    return inventory.total() + double(inventory.count) + gcd(84, 36) + label.length;
}

var result = run();
