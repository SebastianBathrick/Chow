class Inventory:
    def __init__(self):
        self.items = {}
        self.count = 0

    def add(self, name, amount):
        if name in self.items:
            self.items[name] = self.items[name] + amount
        else:
            self.items[name] = amount
            self.count = self.count + 1
        return self.items[name]

    def total(self):
        t = 0
        for name in self.items:
            t = t + self.items[name]
        return t

def clamp(value, low, high):
    if value < low:
        return low
    if value > high:
        return high
    return value

def average(values):
    if len(values) == 0:
        return 0
    t = 0
    for v in values:
        t = t + v
    return t // len(values)

def make_scaler(factor):
    def scale(x):
        return x * factor
    return scale

def gcd(a, b):
    while b != 0:
        r = a % b
        a = b
        b = r
    return a

def describe(score):
    if score >= 90:
        return "high"
    elif score >= 50:
        return "middle"
    else:
        return "low"

def run():
    inventory = Inventory()
    inventory.add("ore", 5)
    inventory.add("wood", 7)
    inventory.add("ore", 4)
    double = make_scaler(2)
    scores = [clamp(120, 0, 100), clamp(-5, 0, 100), 42]
    label = describe(average(scores))
    return inventory.total() + double(inventory.count) + gcd(84, 36) + len(label)

result = run()
