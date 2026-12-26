"""Random int programs around the 64-bit edge, where a Chow int changes from one size to the other.

Chow keeps an int inline while it fits in 64 bits and holds it as an unbounded one when it doesn't,
so each operation has to give CPython's answer on both sides of that switch and across it. The
programs do arithmetic, comparison, conversion, hashing and indexing on ints near the edge and far
past it, and log what they see.

The generator runs every assignment itself as it writes it, so it always knows the variables'
values. It uses them to keep each int small enough to print (CPython refuses past 4300 digits) and
to stay off Chow's documented differences: a float that would print in exponent form is only ever
logged through int(), and a 64-bit int past 2**53 never meets a float in `==` or `/`.
"""

from __future__ import annotations

import math
import operator
import random

# CPython won't convert an int of more than 4300 digits to text, and a result is the log as text.
# 6000 bits is 1807 digits.
MAX_BITS = 6000
VARIABLE_BITS = 2500
# An int of up to 1000 bits converts to a float. From 1025 bits it is an OverflowError.
FLOAT_BITS = 1000
# CPython hashes an int modulo this, so ints that differ by a multiple of it collide in a set.
HASH_MODULUS = 2**61 - 1
# 2**52 as a float: multiplying by it is exact, and moves a quotient's fraction where int() keeps it.
SCALE = "4503599627370496.0"

EDGES = [2**31, 2**32, 2**53, HASH_MODULUS, 2**62, 2**63, 2**64, 3037000500, 10**18, 10**19, 2**127, 2**128, 2**200]
NAMES = ["a", "b", "c", "d"]
OPERATORS = {"+": operator.add, "-": operator.sub, "*": operator.mul, "//": operator.floordiv, "%": operator.mod,
             "&": operator.and_, "|": operator.or_, "^": operator.xor}

# (the statement in the loop, what it computes): x is the running value, f and a are fixed ints, i the counter.
LOOP_STEPS = [
    ("x = x * {f} + {a}", lambda x, f, a, i: x * f + a),
    ("x = x - {f}", lambda x, f, a, i: x - f),
    ("x = (x + {a}) // {f}", lambda x, f, a, i: (x + a) // f),
    ("x = -x * {f} + i", lambda x, f, a, i: -x * f + i),
    ("x = x * i - {a}", lambda x, f, a, i: x * i - a),
    ("x = x % {f} + x", lambda x, f, a, i: x % f + x),
]

# Statements that end a program with an error. {wide} is an int past 64 bits and {huge} one past the
# float range.
ENDERS = [
    "log.append([1, 2, 3][{wide}])",
    "L = [1, 2, 3]\nL[{wide}] = 0",
    "log.append('ab' * {wide})",
    "log.append({wide} * [1])",
    "log.append([1, 2, 3].pop({wide}))",
    "[1, 2, 3].insert({wide}, 0)",
    "log.append(float({huge}))",
    "log.append({huge} * 1.5)",
    "log.append(0.5 - {huge})",
    "log.append({huge} / 3)",
    "log.append({wide} / 0)",
    "log.append({wide} & 1.5)",
    "log.append({wide} + 'a')",
    "log.append(len({wide}))",
    "log.append(str(10 ** 4300))",
    "log.append(int('1' * 4301))",
    "log.append(int('{wide}x'))",
    "f = 10.0 ** 308 * 10.0\nlog.append(int(f))",
    "f = 10.0 ** 308 * 10.0\nlog.append(int(f - f))",
    "f = 10.0 ** 308 * 10.0\nlog.append(round(f))",
    "f = 10.0 ** 308 * 10.0\nlog.append(round(f - f))",
]


def is_wide(value: int) -> bool:
    """True for an int that doesn't fit in 64 bits."""
    return not -(2**63) <= value < 2**63


def is_float_safe(value: int) -> bool:
    """False for the ints Chow compares with a float inexactly: 64-bit ones past 2**53 (a listed bug)."""
    return is_wide(value) or abs(value) <= 2**53


def literal(value: int) -> str:
    # Brackets keep a negative literal whole beside ** and inside a subscript.
    return str(value) if value >= 0 else f"({value})"


def atom(rng: random.Random) -> int:
    roll = rng.random()
    if roll < 0.25:
        return rng.randrange(-6, 7)
    if roll < 0.6:
        return rng.choice([1, -1]) * (rng.choice(EDGES) + rng.randrange(-2, 3))
    bits = rng.choice([31, 32, 53, 62, 63, 64] if roll < 0.8 else [65, 96, 128, 130, 200])
    return rng.choice([1, -1]) * rng.getrandbits(bits)


class Writer:
    """Writes one program. Each statement method adds its lines, or nothing if the values don't suit it."""

    def __init__(self, rng: random.Random) -> None:
        self.rng = rng
        self.lines = ["log = []"]
        self.values: dict[str, int] = {}

    def log(self, expression: str) -> None:
        self.lines.append(f"log.append({expression})")

    def assign(self, name: str, expression: str, value: int) -> None:
        self.lines.append(f"{name} = {expression}")
        self.values[name] = value

    def operand(self) -> tuple[str, int]:
        if self.rng.random() < 0.55:
            name = self.rng.choice(sorted(self.values))
            return name, self.values[name]
        value = atom(self.rng)
        return literal(value), value

    def near(self, text: str, value: int) -> tuple[str, int]:
        delta = self.rng.randrange(-1, 2)
        return f"({text} {'-' if delta < 0 else '+'} {abs(delta)})", value + delta

    def hash_rival(self) -> tuple[str, int]:
        """An int that hashes like a small one."""
        value = self.rng.randrange(-3, 9) + self.rng.choice([0, 1, 2, 3, 8, 2**10, 2**61, 2**70]) * HASH_MODULUS
        value *= self.rng.choice([1, 1, -1])
        return literal(value), value

    def constant(self) -> str:
        """A constant expression. CPython's compiler folds one when its result is small enough."""
        roll = self.rng.random()
        if roll < 0.4:
            return literal(atom(self.rng))
        if roll < 0.6:
            return f"{literal(self.rng.choice([2, 3, 5, 10, -2]))} ** {self.rng.randrange(0, 140)}"
        symbol = self.rng.choice(["+", "-", "*", "//", "%"])
        # A constant division by zero isn't folded and would end the program.
        right = atom(self.rng) or 7
        return f"{literal(atom(self.rng))} {symbol} {literal(right)}"

    # Statements

    def update(self) -> None:
        name = self.rng.choice(NAMES)
        x, xv = (name, self.values[name]) if self.rng.random() < 0.7 else self.operand()
        y, yv = self.operand()
        symbol = self.rng.choice(sorted(OPERATORS))
        if (symbol in ("//", "%") and yv == 0) or xv.bit_length() + yv.bit_length() > VARIABLE_BITS:
            return
        self.assign(name, f"{x} {symbol} {y}", OPERATORS[symbol](xv, yv))

    def arithmetic(self) -> None:
        (x, xv), (y, yv) = self.operand(), self.operand()
        if xv.bit_length() + yv.bit_length() <= MAX_BITS:
            self.log(f"[{x} + {y}, {x} - {y}, {x} * {y}]")

    def division(self) -> None:
        (x, _), (y, yv) = self.operand(), self.operand()
        # ZeroDivisionError is worded differently for // and % (a listed difference).
        if yv != 0:
            self.log(f"[{x} // {y}, {x} % {y}]")

    def power(self) -> None:
        x, xv = self.operand()
        exponent = self.rng.randrange(0, 41)
        if xv.bit_length() * exponent <= MAX_BITS:
            self.log(f"{x} ** {exponent}")

    def negation(self) -> None:
        x, _ = self.operand()
        self.log(f"[-{x}, abs({x}), -(-{x}), 0 - {x}]")

    def comparison(self) -> None:
        x, xv = self.operand()
        y, _ = self.near(x, xv) if self.rng.random() < 0.4 else self.operand()
        z, _ = self.operand()
        self.log(f"[{x} < {y}, {x} <= {y}, {x} == {y}, {x} != {y}, {x} > {y}, {x} >= {y}, {x} < {y} <= {z}]")

    def bitwise(self) -> None:
        (x, _), (y, _) = self.operand(), self.operand()
        self.log(f"[{x} & {y}, {x} | {y}, {x} ^ {y}]")

    def truth(self) -> None:
        (x, _), (y, _), (z, _) = self.operand(), self.operand(), self.operand()
        self.log(f"[bool({x}), not {x}, {x} and {y}, {x} or {y}, min({x}, {y}), max({x}, {y}, {z}), {x} in [{y}, {z}]]")

    def text(self) -> None:
        x, _ = self.operand()
        self.log(f"[str({x}), int(str({x})) == {x}, len(str({x})), f'{{{x}}}!', str({x}) + '.']")

    def parse(self) -> None:
        value = atom(self.rng)
        padding = self.rng.choice(["", "", " ", "  ", "\t"])
        sign = "+" if value >= 0 and self.rng.random() < 0.2 else ""
        self.log(f"int({padding + sign + str(value) + padding!r})")

    def float_conversion(self) -> None:
        x, xv = self.operand()
        if xv.bit_length() <= FLOAT_BITS:
            self.log(f"[int(float({x})), round(float({x}))]")

    def float_comparison(self) -> None:
        y, yv = self.operand()
        x, xv = self.near(y, yv)
        if yv.bit_length() <= FLOAT_BITS and is_float_safe(xv):
            self.lines.append(f"f = float({y})")
            self.log(f"[{x} < f, {x} <= f, {x} == f, {x} != f, {x} > f, {x} >= f, f < {x}, f == {x}]")

    def float_arithmetic(self) -> None:
        x, xv = self.operand()
        if xv.bit_length() <= FLOAT_BITS:
            self.log(f"[int({x} * 0.5), int({x} + 0.5), int(0.25 - {x}), int({x} * 1.5), int({x} / 0.75), "
                     f"round({x} * 0.5), round({x} + 0.5), round(0.25 - {x}), round({x} / 0.75)]")

    def true_division(self) -> None:
        (x, xv), (y, yv) = self.operand(), self.operand()
        # Chow divides two 64-bit ints as floats, which is inexact past 2**53 (a listed bug).
        exact = is_wide(xv) or is_wide(yv) or (abs(xv) <= 2**53 and abs(yv) <= 2**53)
        if yv != 0 and exact and abs(xv.bit_length() - yv.bit_length()) <= 800:
            self.lines.append(f"q = {x} / {y}")
            self.log(f"[int(q), int(q * {SCALE}), int(q * {SCALE} * {SCALE})]")

    def dict_keys(self) -> None:
        (x, xv), (y, yv) = self.operand(), self.operand()
        self.lines += [f"k = {{{x}: 1}}", f"k[{y}] = 2"]
        probes = [f"len(k)", f"k[{x}]", f"{x} in k", f"({y} + 1) in k"]
        if is_float_safe(xv) and is_float_safe(yv) and xv.bit_length() <= FLOAT_BITS:
            # The float is the same key as the int exactly when the int converts without rounding.
            self.lines.append(f"k[float({x})] = 3")
            probes += ["len(k)", f"k[{x}]", f"float({x}) in k"]
        self.log("[" + ", ".join(probes) + "]")

    def set_order(self) -> None:
        members = [self.hash_rival() if self.rng.random() < 0.5 else self.operand()
                   for _ in range(self.rng.randrange(3, 11))]
        held = {value for _, value in members}
        self.lines.append("s = set([" + ", ".join(text for text, _ in members) + "])")
        self.log("list(s)")
        for _ in range(self.rng.randrange(0, 4)):
            text, value = self.rng.choice(members) if self.rng.random() < 0.5 else self.hash_rival()
            if self.rng.random() < 0.6:
                self.lines.append(f"s.add({text})")
                held.add(value)
            else:
                self.lines.append(f"s.discard({text})")
                held.discard(value)
        self.log(f"[str(s), len(s), {self.hash_rival()[0]} in s]")
        if held and self.rng.random() < 0.5:
            self.log("s.pop()")

    def set_display(self) -> None:
        elements = [self.constant() for _ in range(self.rng.randrange(1, 9))]
        if self.rng.random() < 0.15:
            # One name stops the display being a constant, so it is built as the program runs.
            elements.insert(self.rng.randrange(len(elements) + 1), self.rng.choice(NAMES))
        self.log("list({" + ", ".join(elements) + "})")

    def sequence(self) -> None:
        x, xv = self.operand()
        # A 64-bit int past 2**31 is cut to 32 bits as an index or a slice bound (a listed bug).
        if not is_wide(xv) and abs(xv) > 1000:
            return
        parts = [f"L[{x}:]", f"L[:{x}]", f"L[{x}:{x}]"]
        if xv != 0:
            parts.append(f"L[::{x}]")
        if -5 <= xv <= 4:
            parts.append(f"L[{x}]")
        if -3 <= xv <= 6:
            parts += [f"'ab' * {x}", f"[0] * {x}", f"{x} * 'ab'"]
        self.lines.append("L = [1, 2, 3, 4, 5]")
        self.log("[" + ", ".join(parts) + "]")

    def rounding(self) -> None:
        x, _ = self.operand()
        places = self.rng.randrange(0, 26)
        self.log(f"[round({x}), round({x}, {places}), round({x}, -{places})]")

    def accumulate(self) -> None:
        start, factor, addend = atom(self.rng), atom(self.rng) or 3, atom(self.rng)
        count = self.rng.randrange(1, 13)
        step, compute = self.rng.choice(LOOP_STEPS)
        value = start
        for i in range(count):
            value = compute(value, factor, addend, i)
            if value.bit_length() > VARIABLE_BITS:
                return
        self.lines += [f"x = {start}", f"for i in range({count}):",
                       "    " + step.format(f=literal(factor), a=literal(addend))]
        if self.rng.random() < 0.5:
            self.lines.append("    log.append(x)")
        self.log("x")
        self.values["x"] = value

    def digits(self) -> None:
        x, _ = self.operand()
        base = self.rng.choice([2, 10, 1000, 2**32, 2**64, 10**19])
        self.lines += [f"r = abs({x})", "n = 0", "t = 0", "while r > 0:", f"    t = t + r % {base}",
                       f"    r = r // {base}", "    n = n + 1"]
        self.log("[n, t]")

    def factorial(self) -> None:
        if "def f(n):" not in self.lines:
            self.lines += ["def f(n):", "    if n < 2:", "        return 1", "    return n * f(n - 1)"]
        argument = self.rng.randrange(15, 60)
        if self.rng.random() < 0.5:
            self.assign(self.rng.choice(NAMES), f"f({argument})", math.factorial(argument))
        else:
            self.log(f"f({argument})")

    def ender(self) -> None:
        wide = self.rng.choice([1, -1]) * (2**64 + self.rng.getrandbits(self.rng.choice([8, 70])))
        # Past the float range even after the division by 3 in one of the statements.
        huge = self.rng.choice([1, -1]) * (2**1030 + self.rng.getrandbits(40))
        self.lines.append(self.rng.choice(ENDERS).format(wide=literal(wide), huge=literal(huge)))


STATEMENTS = [
    (Writer.update, 5), (Writer.arithmetic, 4), (Writer.division, 3), (Writer.power, 2), (Writer.negation, 1),
    (Writer.comparison, 3), (Writer.bitwise, 2), (Writer.truth, 1), (Writer.text, 1), (Writer.parse, 1),
    (Writer.float_conversion, 2), (Writer.float_comparison, 2), (Writer.float_arithmetic, 1),
    (Writer.true_division, 2), (Writer.dict_keys, 1), (Writer.set_order, 2), (Writer.set_display, 2),
    (Writer.sequence, 1), (Writer.rounding, 2), (Writer.accumulate, 2), (Writer.digits, 1), (Writer.factorial, 1),
]


def program(rng: random.Random) -> str:
    writer = Writer(rng)
    for name in NAMES:
        value = atom(rng)
        writer.assign(name, str(value), value)
    statements = rng.choices([s for s, _ in STATEMENTS], [w for _, w in STATEMENTS], k=rng.randrange(4, 22))
    for statement in statements:
        statement(writer)
    if rng.random() < 0.12:
        writer.ender()
    return "\n".join(writer.lines) + "\n"


def programs(count: int, seed: int) -> list[str]:
    rng = random.Random(seed)
    return [program(rng) for _ in range(count)]
