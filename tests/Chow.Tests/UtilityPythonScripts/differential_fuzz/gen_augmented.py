"""Programs for augmented assignment, and for reading a variable that hasn't been assigned.

Every operator is applied to variables, items and attributes, at module level and in functions, with
a second name on the same object so that a change in place shows. Left out are pairs whose result or
message is a listed difference: float `//`, `%` and `**`, division by zero, `%` on a string, and
adding or multiplying a sequence by the wrong type.
"""

from __future__ import annotations

import random

KINDS = ["int", "float", "bool", "str", "list", "set", "frozenset", "dict"]
OPERATORS = ["+=", "-=", "*=", "/=", "//=", "%=", "**=", "|=", "&=", "^="]
SETUP = """\
log = []
class Thing:
    shared = [0]
def at(key):
    log.append(key)
    return key
"""


def small_values(rng: random.Random) -> str:
    return ", ".join(rng.choice([str(rng.randrange(-3, 12)), repr(rng.choice("abcxyz"))])
                     for _ in range(rng.randrange(5)))


def value(rng: random.Random, kind: str) -> str:
    if kind == "int":
        return str(rng.choice([rng.randrange(-20, 21), rng.randrange(-2**63, 2**63), 2**63 - 1, 2**70]))
    if kind == "float":
        return str(rng.randrange(-40, 41) / 4)
    if kind == "bool":
        return rng.choice(["True", "False"])
    if kind == "str":
        return repr("".join(rng.choice("abc") for _ in range(rng.randrange(4))))
    if kind == "list":
        return f"[{small_values(rng)}]"
    if kind in ("set", "frozenset"):
        return f"{kind}([{small_values(rng)}])"
    return "{" + ", ".join(f"{rng.randrange(6)}: {rng.randrange(9)}" for _ in range(rng.randrange(4))) + "}"


def iterable(rng: random.Random) -> str:
    return rng.choice([value(rng, rng.choice(["str", "list", "set", "frozenset", "dict"])),
                       f"range({rng.randrange(4)})", f"iter({value(rng, 'list')})",
                       f"{value(rng, 'dict')}.keys()", f"{value(rng, 'dict')}.values()"])


def pairs(rng: random.Random) -> str:
    """What a dict can be updated from, now and then with an entry that isn't a pair."""
    entries = [rng.choice([f"[{rng.randrange(6)}, 'v']", "'kv'", f"iter([{rng.randrange(6)}, 1])"])
               for _ in range(rng.randrange(4))]
    if rng.random() < .1:
        entries.insert(rng.randrange(len(entries) + 1), rng.choice(["5", "[1]", "'abc'", "[[], 1]", "None"]))
    return f"[{', '.join(entries)}]"


def operation(rng: random.Random, kind: str, target: str) -> tuple[str, str, str]:
    """An operator and right side that `kind` supports, and the kind of the result."""
    if kind in ("int", "bool"):
        op = rng.choice(OPERATORS)
        if op == "/=":
            return op, str(rng.choice([-4, -3, 2, 7, 10])), "float"
        if op in ("//=", "%="):
            return op, str(rng.choice([-7, -2, 3, 5, 2**40, -2**65])), "int"
        if op == "**=":
            return op, str(rng.randrange(4)), "int"
        if op in ("|=", "&=", "^=") and kind == "bool" and rng.random() < .5:
            return op, value(rng, "bool"), "bool"
        return op, value(rng, "int"), "int"
    if kind == "float":
        return rng.choice([("+=", value(rng, "float")), ("-=", value(rng, "int")), ("*=", "0.5"),
                           ("/=", str(rng.choice([-4, 3, 0.25])))]) + ("float",)
    if kind == "str":
        return rng.choice([("+=", value(rng, "str")), ("*=", rng.choice(["-1", "0", "1", "2", "True"]))]) + ("str",)
    if kind == "list":
        return rng.choice([("+=", iterable(rng)), ("+=", target),
                           ("*=", rng.choice(["-1", "0", "1", "2", "True", "False"]))]) + ("list",)
    if kind == "dict":
        return "|=", rng.choice([value(rng, "dict"), pairs(rng), target]), "dict"

    right = rng.choice([value(rng, "set"), value(rng, "frozenset"), target])
    if rng.random() < .15:
        # A keys view makes a new set, whatever is on the left.
        return rng.choice(["|=", "&=", "-=", "^="]), f"{value(rng, 'dict')}.keys()", "set"
    return rng.choice(["|=", "&=", "-=", "^="]), right, kind


def unsupported(rng: random.Random) -> str:
    """A statement that raises, whose message Chow words as CPython does."""
    op = rng.choice(OPERATORS)
    left = rng.choice(["int", "float", "bool", "set", "frozenset", "dict", "list"])
    right = rng.choice(["None", "Thing", "at", "Thing()"])
    if left == "list" and op == "*=":
        op = "-="
    return f"broken = {value(rng, left)}\nbroken {op} {right}"


class Writer:
    def __init__(self, rng: random.Random) -> None:
        self.rng = rng
        self.lines: list[str] = []
        self.count = 0

    def add(self, text: str, depth: int = 0) -> None:
        self.lines += ["    " * depth + line for line in text.split("\n")]

    def name(self, prefix: str) -> str:
        self.count += 1
        return f"{prefix}{self.count}"

    def apply(self, target: str, plain: str, kind: str, depth: int) -> str:
        """Changes `target`, reading it back through `plain`, which has no side effects."""
        op, right, kind_after = operation(self.rng, kind, plain)
        self.add(f"{target} {op} {right}", depth)
        self.add(f"log.append(str({plain}))", depth)
        return kind_after

    def changes(self, target: str, plain: str, kind: str, depth: int) -> None:
        alias = self.name("alias")
        self.add(f"{alias} = {plain}", depth)
        for _ in range(self.rng.randrange(1, 4)):
            kind = self.apply(target, plain, kind, depth)
        self.add(f"log.append(str({alias}))", depth)
        if kind not in ("int", "float", "bool", "str"):
            self.add(f"log.append({alias} is {plain})", depth)

    def variable(self, depth: int = 0) -> None:
        name, kind = self.name("v"), self.rng.choice(KINDS)
        self.add(f"{name} = {value(self.rng, kind)}", depth)
        self.changes(name, name, kind, depth)

    def item(self, depth: int = 0) -> None:
        name, kind = self.name("box"), self.rng.choice(KINDS)
        key = self.rng.choice(["0", "-1", "True"])
        opening, closing = self.rng.choice([("[7, ", "]"), ("{0: 7, -1: 7, 1: ", "}")])
        self.add(f"{name} = {opening}{value(self.rng, kind)}{closing}", depth)
        self.add(f"{name}[{key}] = {value(self.rng, kind)}", depth)
        self.changes(f"{name}[at({key})]", f"{name}[{key}]", kind, depth)

    def attribute(self, depth: int = 0) -> None:
        name, kind = self.name("thing"), self.rng.choice(KINDS)
        self.add(f"{name} = Thing()", depth)
        if self.rng.random() < .3:
            # The first change reads the class's attribute and binds the instance's.
            self.changes(f"{name}.shared", f"{name}.shared", "list", depth)
            self.add("log.append(str(Thing.shared))", depth)
            return
        self.add(f"{name}.own = {value(self.rng, kind)}", depth)
        self.changes(f"{name}.own", f"{name}.own", kind, depth)

    def function(self) -> None:
        """A function that changes its own variable, or one from outside it."""
        rng, name, outer, kind = self.rng, self.name("f"), self.name("g"), self.rng.choice(KINDS)
        self.add(f"{outer} = {value(rng, kind)}")
        self.add(f"def {name}(param):")
        if rng.random() < .15:
            # Too many locals for numbered slots, so the function keeps them by name.
            for i in range(65):
                self.add(f"pad{i} = {i}", 1)

        form = rng.choice(["param", "global", "nonlocal", "local"])
        if form == "param":
            self.changes("param", "param", kind, 1)
        elif form == "global":
            self.add(f"global {outer}", 1)
            self.changes(outer, outer, kind, 1)
        elif form == "nonlocal":
            self.add("def inner():", 1)
            self.add("nonlocal param", 2)
            self.changes("param", "param", kind, 2)
            self.add("inner()", 1)
            self.add("inner()" if kind in ("list", "dict", "str") else "pass", 1)
        else:
            rng.choice([self.variable, self.item, self.attribute])(1)
        self.add("return param", 1)
        self.add(f"log.append(str({name}({rng.choice([outer, value(rng, kind)])})))")
        self.add(f"log.append(str({outer}))")

    def unassigned(self) -> None:
        """A function that may read a variable before it has a value."""
        rng, name = self.rng, self.name("u")
        shared = rng.choice(["found", "len", name + "x"])
        if rng.random() < .7:
            self.add(f"{shared} = 'module'" if shared != "len" else "pass")
        self.add(f"def {name}(assign):")
        if rng.random() < .3:
            for i in range(65):
                self.add(f"pad{i} = {i}", 1)

        read = rng.choice([f"log.append(str({shared}))", f"log.append(f'{{{shared}}}')", f"{shared} += 'x'"])
        assign = f"if assign:\n    {shared} = 'local'"
        form = rng.choice(["own", "own", "enclosing", "enclosing", "method", "nonlocal"])
        if form == "own":
            self.add(assign, 1)
            self.add(read, 1)
        elif form == "enclosing":
            self.add(f"def inner():\n    {read}\n{assign}\ninner()", 1)
        elif form == "method":
            self.add(f"class Reader:\n    def read(self):\n        {read}\n{assign}\nr = Reader()\nr.read()", 1)
        else:
            self.add(f"def inner():\n    nonlocal {shared}\n    {read}\n{assign}\ninner()\nlog.append(str({shared}))", 1)
        self.add(f"{shared} = 'end'" if rng.random() < .8 or form == "nonlocal" else "pass", 1)
        self.add(f"{name}(True)")
        self.add(f"{name}({rng.choice(['True', 'False'])})")


def program(rng: random.Random) -> str:
    writer = Writer(rng)
    writer.add(SETUP.rstrip("\n"))
    for _ in range(rng.randrange(2, 7)):
        rng.choice([writer.variable, writer.item, writer.attribute, writer.function])()
    if rng.random() < .5:
        writer.unassigned()
    elif rng.random() < .5:
        writer.add(unsupported(rng))
    return "\n".join(writer.lines) + "\n"


def programs(count: int, seed: int) -> list[str]:
    rng = random.Random(seed)
    return [program(rng) for _ in range(count)]
