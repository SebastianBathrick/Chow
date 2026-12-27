"""Random programs about floats, and about ints where a machine-sized number is wanted.

Chow works out three things about a float itself, where it could have asked the runtime: its text,
the float a piece of text spells, and round() to a number of digits. The runtimes Chow runs on
don't agree with CPython on any of the three, or with each other. So the first half of each program
prints floats, reads them back from text and rounds them, and logs what it sees. A logged float is
compared through its text, which is the shortest that reads back as that float: any difference in
a float's value shows up as a difference in the log.

The second half is about the places an int has to fit an index or a count: list indexes, slice
bounds, insert and pop positions, and ranges. Each takes 64-bit ints past 32 bits, where a cast
to a 32-bit int would keep the low bits, and bools, which are ints.

The generator works out every value it writes. It uses them to keep a program on defined ground:
it doesn't divide by zero, doesn't put a NaN in a set or a dict (CPython hashes one by its
address), and ends a program with an error only on purpose. It stays off `**`, `%` and `//` between
floats, where Chow has listed differences, and off float text with digit separators or digits
outside ASCII, which Chow doesn't read.
"""

from __future__ import annotations

import math
import random
import struct
from fractions import Fraction

FLOAT_NAMES = ["u", "v", "w"]
# The last one is two short of the largest 64-bit int, so that a step either way stays in 64 bits.
INT_EDGES = [2**31, 2**32, 2**53, 2**62, 2**63 - 3]
# A float with this many digits or fewer before the point prints without an exponent.
PLAIN_LIMIT = 1e16

SPECIAL_TEXTS = ["inf", "-inf", "Infinity", "-INFINITY", "nan", "-nan", "NaN", "+inf", "iNf"]
BAD_TEXTS = ["", " ", "abc", "1e", "1e+", ".", "e5", "--1", "+-1", "1..2", "1 2", "1e5.0", "infinit", "nan1",
             "0x10", "1,5", "- 1", "1e 5", "1f", "infinityy"]

# Statements that end a program with an error. {mid} is a 64-bit int past 32 bits.
ENDERS = [
    "log.append(float('{bad}'))",
    "log.append([1, 2, 3][{mid}])",
    "L = [1, 2, 3]\nL[{mid}] = 0",
    "L = [1, 2, 3]\nL[3] = 0",
    "log.append([1, 2, 3].pop({mid}))",
    "log.append([].pop('a'))",
    "log.append([].pop({mid}))",
    "log.append([].pop(True))",
    "log.append([1, 2, 3]['a'])",
    "log.append([1, 2, 3][1.5])",
    "log.append([1, 2, 3][1.5:])",
    "log.append([1, 2, 3][::False])",
    "[1, 2, 3].insert(1.5, 0)",
    "log.append(range(0, 5, False))",
    "log.append(range(1.5))",
    "log.append(len(range(-9223372036854775807 - 1, {mid})))",
    "log.append(round('1.5'))",
    "log.append(round([]))",
    "log.append(round(1.5, 2.0))",
    "log.append(round(1.5, 'a'))",
    "log.append(round(float('1.7976931348623157e308'), -308))",
    "log.append(round(float('inf')))",
    "log.append(round(float('nan')))",
    "log.append(int(float('-inf')))",
]


def random_double(rng: random.Random) -> float:
    """A float with every exponent as likely as any other, subnormals included."""
    while True:
        value = struct.unpack("<d", struct.pack("<Q", rng.getrandbits(64)))[0]
        if math.isfinite(value):
            return value


def everyday(rng: random.Random) -> float:
    return round(rng.uniform(-10 ** rng.randrange(0, 8), 10 ** rng.randrange(0, 8)), rng.randrange(0, 7))


def edge_double(rng: random.Random) -> float:
    roll = rng.random()
    if roll < 0.3:
        # A power of two: the float below it is half as far away as the one above.
        return math.ldexp(1.0, rng.randrange(-1074, 1024)) * rng.choice([1, -1])
    if roll < 0.5:
        # Where the text changes between plain digits and an exponent.
        return rng.choice([1e15, 1e16, 1e17, 1e22, 1e23, 0.001, 0.0001, 0.00001, 123456789012345678.0])
    if roll < 0.7:
        return float(rng.choice([2**53, 2**63, 2**64]) + rng.randrange(-3, 4) * 2)
    return rng.choice([0.0, -0.0, 5e-324, 2.2250738585072014e-308, 1.7976931348623157e308, 0.1, 0.5, 2.675, 1.005])


def number(rng: random.Random) -> float:
    roll = rng.random()
    if roll < 0.4:
        return everyday(rng)
    if roll < 0.75:
        return random_double(rng)
    return edge_double(rng)


def source(value: float, rng: random.Random) -> str:
    """Chow source for a float: a literal where it has one, float() of its text where it doesn't."""
    text = repr(value)
    # A literal has no exponent or sign in Chow, and none spells infinity or NaN.
    if math.isfinite(value) and "e" not in text and not text.startswith("-") and rng.random() < 0.6:
        return text
    return f"float('{text}')"


def decimal_text(rng: random.Random) -> str:
    """A decimal number as someone might type it: any number of digits, a point anywhere, an exponent."""
    count = rng.choice([1, 2, 5, 15, 16, 17, 18, 19, 20, 25, 40]) if rng.random() < 0.97 else rng.randrange(700, 900)
    digits = "".join(rng.choice("0123456789") for _ in range(count))
    point = rng.randrange(-1, count + 1)
    if 0 <= point <= count:
        digits = digits[:point] + "." + digits[point:]
    if digits == ".":
        digits = "0."
    if rng.random() < 0.5:
        exponent = rng.randrange(-30, 31) if rng.random() < 0.6 else rng.randrange(-345, 320)
        digits += rng.choice("eE") + ("-" if exponent < 0 else rng.choice(["", "+"])) + str(abs(exponent))
    return rng.choice(["", "", "-", "+"]) + digits


def halfway_text(rng: random.Random) -> str:
    """The number exactly halfway between two neighbouring floats, or one a hair to either side of it."""
    below = abs(random_double(rng))
    above = math.nextafter(below, math.inf)
    if math.isinf(above):
        return "1.5"
    middle = (Fraction(below) + Fraction(above)) / 2
    # The denominator is a power of two: dividing by 2**k is multiplying by 5**k and moving the point.
    places = middle.denominator.bit_length() - 1
    digits = middle.numerator * 5**places
    roll = rng.random()
    if roll < 0.4:
        return f"{digits}e-{places}"
    if roll < 0.7:
        return f"{digits}1e-{places + 1}"
    return f"{digits * 10 - 1}e-{places + 1}"


def padded(text: str, rng: random.Random) -> str:
    return rng.choice(["", "", " ", "  ", "\\t", "\\n"]) + text + rng.choice(["", "", " ", "\\n", " \\t "])


def index_atom(rng: random.Random) -> int:
    """A 64-bit int: small, beside a power of two, either end of the 64-bit range, or anywhere."""
    roll = rng.random()
    if roll < 0.05:
        return rng.choice([-(2**63), 2**63 - 1])
    if roll < 0.35:
        return rng.randrange(-7, 8)
    if roll < 0.75:
        return rng.choice([1, -1]) * (rng.choice(INT_EDGES) + rng.randrange(-2, 3))
    return rng.choice([1, -1]) * rng.getrandbits(rng.choice([31, 32, 33, 40, 62, 63]))


def literal(value: int) -> str:
    return str(value) if value >= 0 else f"({value})"


def bound(rng: random.Random) -> tuple[str, int | None]:
    """A slice bound or step as source and value: an int of any 64-bit size, a bool, or nothing."""
    roll = rng.random()
    if roll < 0.2:
        return "", None
    if roll < 0.35:
        flag = rng.random() < 0.5
        return str(flag), int(flag)
    value = index_atom(rng)
    return literal(value), value


class Writer:
    """Writes one program. Each statement method adds its lines, or nothing if the values don't suit it."""

    def __init__(self, rng: random.Random) -> None:
        self.rng = rng
        self.lines = ["log = []"]
        self.values: dict[str, float] = {}

    def log(self, expression: str) -> None:
        self.lines.append(f"log.append({expression})")

    def operand(self) -> tuple[str, float]:
        if self.rng.random() < 0.6:
            name = self.rng.choice(FLOAT_NAMES)
            return name, self.values[name]
        value = number(self.rng)
        return source(value, self.rng), value

    def assign(self) -> None:
        name = self.rng.choice(FLOAT_NAMES)
        if self.rng.random() < 0.5:
            value = number(self.rng)
            self.lines.append(f"{name} = {source(value, self.rng)}")
            self.values[name] = value
            return
        (x, xv), (y, yv) = self.operand(), self.operand()
        symbol = self.rng.choice("+-*/")
        if symbol == "/" and yv == 0:
            return
        # Float arithmetic never raises in CPython: a result past the range is an infinity.
        value = {"+": xv + yv, "-": xv - yv, "*": xv * yv}[symbol] if symbol != "/" else xv / yv
        self.lines.append(f"{name} = {x} {symbol} {y}")
        self.values[name] = value

    def text(self) -> None:
        (x, _), (y, _) = self.operand(), self.operand()
        # An f-string holds names only: a quoted float('...') inside one would end the string.
        (p, q) = self.rng.sample(FLOAT_NAMES, 2)
        self.log(self.rng.choice([x, f"str({x})", f"[{x}, {y}]", f"f'{{{p}}}|{{{q}}}'", f"'<' + str({x}) + '>'",
                                  f"str([{x}, [{y}]])", f"-{x}", f"abs({x})"]))

    def read_back(self) -> None:
        x, _ = self.operand()
        # A NaN is the one float that isn't equal to itself, so the comparison is logged, not assumed.
        self.log(f"[float(str({x})) == {x}, float(str({x}))]")

    def parse(self) -> None:
        roll = self.rng.random()
        if roll < 0.55:
            text = decimal_text(self.rng)
        elif roll < 0.8:
            text = halfway_text(self.rng)
        elif roll < 0.9:
            text = self.rng.choice(SPECIAL_TEXTS)
        else:
            text = repr(random_double(self.rng)).replace("e", self.rng.choice("eE"))
        self.log(f"float('{padded(text, self.rng)}')")

    def rounding(self) -> None:
        x, xv = self.operand()
        digits = self.rng.randrange(-4, 18) if self.rng.random() < 0.8 else self.rng.randrange(-330, 331)
        try:
            round(xv, digits)
        except OverflowError:
            return
        # A bool is a digit count too: True is 1 and False is 0.
        count = str(bool(digits)) if digits in (0, 1) and self.rng.random() < 0.3 else str(digits)
        self.log(f"round({x}, {count})")
        if math.isfinite(xv):
            self.log(self.rng.choice([f"round({x})", f"round({x}, None)", f"int({x})"]))

    def tie(self) -> None:
        # A decimal that is a float exactly, on a tie at some digit: round() sends it to the even side.
        places = self.rng.randrange(0, 4)
        value = (self.rng.randrange(-4000, 4000) * 2 + 1) / 2 ** (places + 1) * self.rng.choice([1, 10, 100])
        self.log(f"[round({source(value, self.rng)}, {places}), round({source(value, self.rng)}, {places - 2})]")

    def beside_int(self) -> None:
        x, xv = self.operand()
        if not math.isfinite(xv) or abs(xv) >= 2.0**70:
            return
        whole = int(xv) + self.rng.randrange(-2, 3)
        n = literal(whole)
        self.log(f"[{n} < {x}, {n} <= {x}, {n} == {x}, {n} != {x}, {n} > {x}, {n} >= {x}, {x} < {n}, {x} == {n}]")
        self.log(f"[max({n}, {x}), min({x}, {n}), [{n}] == [{x}], {x} in [{n}]]")

    def int_division(self) -> None:
        top = self.rng.choice([1, -1]) * (self.rng.choice(INT_EDGES) + self.rng.randrange(-3, 4))
        bottom = self.rng.choice([1, -1]) * self.rng.choice([1, 2, 3, 7, 10, 2**53 + 1, 2**62 + 1, 2**63 - 1])
        self.log(f"[{literal(top)} / {literal(bottom)}, {literal(bottom)} / {literal(top)}, "
                 f"{literal(top)} + 0.5, {literal(top)} * 1.5, float({literal(top)})]")

    def members(self) -> None:
        values = [self.operand() for _ in range(self.rng.randrange(2, 6))]
        if any(math.isnan(value) for _, value in values):
            return
        texts = [text for text, _ in values]
        self.log(self.rng.choice([f"list(set([{', '.join(texts)}]))",
                                  "str({" + ", ".join(f"{text}: {i}" for i, text in enumerate(texts)) + "})",
                                  f"{texts[0]} in [{', '.join(texts[1:])}]"]))

    def slices(self) -> None:
        size = self.rng.randrange(0, 7)
        parts = []
        for _ in range(self.rng.randrange(1, 5)):
            (start, _), (stop, _), (step, step_value) = bound(self.rng), bound(self.rng), bound(self.rng)
            if step_value == 0:
                continue
            parts.append(f"L[{start}:{stop}:{step}]" if step else f"L[{start}:{stop}]")
        flag = self.rng.random() < 0.5
        if size > int(flag):
            parts.append(f"L[{flag}]")
        if parts:
            self.lines.append(f"L = {list(range(1, size + 1))}")
            self.log("[" + ", ".join(parts) + "]")

    def insert_and_pop(self) -> None:
        held = list(range(1, self.rng.randrange(0, 5) + 1))
        self.lines.append(f"L = {held}")
        for step in range(self.rng.randrange(1, 6)):
            position = index_atom(self.rng)
            text = literal(position)
            if self.rng.random() < 0.2:
                flag = self.rng.random() < 0.5
                position, text = int(flag), str(flag)
            if self.rng.random() < 0.55:
                held.insert(position, 10 + step)
                self.lines.append(f"L.insert({text}, {10 + step})")
            elif -len(held) <= position < len(held):
                held.pop(position)
                self.log(f"L.pop({text})")
        self.log("L")

    def ranges(self) -> None:
        def argument() -> tuple[str, int]:
            if self.rng.random() < 0.1:
                flag = self.rng.random() < 0.5
                return str(flag), int(flag)
            value = index_atom(self.rng)
            return literal(value), value

        (start, start_value), (stop, stop_value), (step, step_value) = argument(), argument(), argument()
        if step_value == 0:
            return
        shape = self.rng.randrange(3)
        if shape == 0:
            arguments, values = stop, range(stop_value)
        elif shape == 1:
            arguments, values = f"{start}, {stop}", range(start_value, stop_value)
        else:
            arguments, values = f"{start}, {stop}, {step}", range(start_value, stop_value, step_value)
        self.lines.append(f"r = range({arguments})")
        # CPython can't report a length past 2**63 - 1, though the range itself is fine.
        count = (values.stop - values.start + values.step - (1 if values.step > 0 else -1)) // values.step
        probes = ["str(r)", "bool(r)"] + (["len(r)"] if count < 2**63 else [])
        self.log("[" + ", ".join(probes) + "]")
        take = self.rng.randrange(1, 5)
        walk = self.rng.choice(["iter(r)", "reversed(r)"])
        if self.rng.random() < 0.6:
            self.lines.append(f"t = {walk}")
            self.log("[" + ", ".join(["next(t, 'end')"] * take) + "]")
        else:
            self.lines += ["n = 0", f"for i in {walk if walk != 'iter(r)' else 'r'}:", "    log.append(i)",
                           "    n = n + 1", f"    if n == {take}:", "        break"]

    def ender(self) -> None:
        mid = self.rng.choice([1, -1]) * (2**32 + self.rng.getrandbits(self.rng.choice([8, 30, 62])))
        self.lines.append(self.rng.choice(ENDERS).format(mid=literal(mid), bad=self.rng.choice(BAD_TEXTS)))


STATEMENTS = [
    (Writer.assign, 5), (Writer.text, 5), (Writer.read_back, 2), (Writer.parse, 5), (Writer.rounding, 4),
    (Writer.tie, 1), (Writer.beside_int, 2), (Writer.int_division, 1), (Writer.members, 1),
    (Writer.slices, 2), (Writer.insert_and_pop, 1), (Writer.ranges, 3),
]


def program(rng: random.Random) -> str:
    writer = Writer(rng)
    for name in FLOAT_NAMES:
        value = number(rng)
        writer.lines.append(f"{name} = {source(value, rng)}")
        writer.values[name] = value
    statements = rng.choices([s for s, _ in STATEMENTS], [w for _, w in STATEMENTS], k=rng.randrange(4, 20))
    for statement in statements:
        statement(writer)
    if rng.random() < 0.15:
        writer.ender()
    return "\n".join(writer.lines) + "\n"


def programs(count: int, seed: int) -> list[str]:
    rng = random.Random(seed)
    return [program(rng) for _ in range(count)]
