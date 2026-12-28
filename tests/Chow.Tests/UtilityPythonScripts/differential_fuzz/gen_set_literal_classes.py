"""Random programs with classes and set literals: which strings CPython 3.11 has interned.

CPython rebuilds a frozenset constant once more when one of its strings was already interned as
another object, which can change the set's order. Two kinds of name make that depend on where things
are written:

- A private name. `__ax` in class `Kd3` stands for `_Kd3__ax`, which no source text holds. CPython
  interns it when it finishes the first piece of code (a function, a class body or the module) that
  uses it: names the code refers to by name first, then its string constants, then its variables.
  So the string `'_Kd3__ax'` is the interned object itself when a constant comes first.
- A name that is also a constant: a class's name, and a name a `from` statement imports. A string
  literal of the same text written after it is that same object, and is never swapped.

Each program mixes classes, functions, private names in every position, strings of those names in
every kind of constant, and set displays whose order shows whether the constant was rebuilt.

Left out on purpose, because they are listed in CPYTHON_DIFFERENCES.md: code that can never run
(CPython drops its constants), a name an enclosing function declares `global`, a name in an f-string
under a `global` declaration, and set displays inside an imported module.
"""

from __future__ import annotations

import json
import random
import subprocess
import sys

from runners import cpython_env

CLASSES = ["Kd3", "Qv7", "_Rm5"]
MEMBERS = ["__ax", "__b9"]
MODULE = "mq1"
IMPORTED = ["nv4", "pw5"]
# In no program as a name.
WORDS = ["zq1", "kx_9"]
HOLDER = "Hd0"

# For each string, pairs of ints that make `{i, string, j}` change order when the constant is rebuilt.
_pairs: dict[str, list[list[int]]] = {}

FIND_PAIRS = """\
import sys, json
r = {}
for t in json.loads(sys.argv[1]):
    f = []
    for i in range(1, 300):
        for j in range(i + 1, 300):
            a = frozenset(tuple(frozenset([i, t, j])))
            if list(a) != list(frozenset(tuple(a))):
                f.append([i, j])
        if len(f) >= 6:
            break
    r[t] = f
print(json.dumps(r))
"""


def mangle(cls: str, member: str) -> str:
    return "_" + cls.lstrip("_") + member


def texts() -> list[str]:
    private = [mangle(c, m) for c in CLASSES for m in MEMBERS]
    return private + CLASSES + MEMBERS + IMPORTED + WORDS + [HOLDER, MODULE]


def find_pairs() -> None:
    out = subprocess.run([sys.executable, "-s", "-c", FIND_PAIRS, json.dumps(texts())],
                         capture_output=True, text=True, env=cpython_env(), check=True).stdout
    _pairs.update(json.loads(out))


class Program:
    def __init__(self, rng: random.Random, has_module: bool):
        self.rng = rng
        self.has_module = has_module
        self.count = 0

    def number(self) -> int:
        self.count += 1
        return self.count

    def text(self, cls: str | None) -> str:
        # Mostly the private names of the class the code is in, which are the ones its code can intern.
        if cls is not None and self.rng.random() < 0.5:
            return mangle(cls, self.rng.choice(MEMBERS))
        return self.rng.choice(texts())

    def display(self, cls: str | None) -> str:
        text = self.text(cls)
        if _pairs.get(text) and self.rng.random() < 0.75:
            i, j = self.rng.choice(_pairs[text])
            return "{%d, %r, %d}" % (i, text, j)
        elements = [repr(self.text(cls)) for _ in range(self.rng.randrange(1, 4))]
        elements += [str(self.rng.randrange(1, 300)) for _ in range(self.rng.randrange(2, 5))]
        self.rng.shuffle(elements)
        return "{" + ", ".join(elements) + "}"

    def constant(self, cls: str | None) -> str:
        """An expression that holds a string, in one of the ways CPython's code can."""
        text = self.text(cls)
        cut = self.rng.randrange(1, len(text))
        return self.rng.choice([
            repr(text), repr(text), f"f{text!r}", f"f'{{1}}{text}'", f"{text[:cut]!r} + {text[cut:]!r}",
            f"{{{text!r}: 1, 'zz8': 2}}", f"[{text!r}, 'zz8', 'yy7']", f"{{{text!r}, 'zz8'}}",
            f"{text!r} == 'q'", f"1 in [{text!r}, 'zz8']", f"not {text!r}", f"[{text!r}]",
        ])

    def left_out(self, cls: str | None) -> str:
        """A statement that is only a constant, which CPython leaves out of the code."""
        text = self.text(cls)
        cut = self.rng.randrange(1, len(text))
        return self.rng.choice([repr(text), f"{text[:cut]!r} + {text[cut:]!r}", f"f{text!r}"])

    def results(self, ind: str, out: str, cls: str | None) -> list[str]:
        """Statements that show the order of a constant set."""
        display = self.display(cls)
        r = self.rng.random()
        if r < 0.7:
            return [f"{ind}{out}.append(list({display}))"]
        if r < 0.9:
            return [f"{ind}for v in {display}:", f"{ind}    {out}.append(v)"]
        return [f"{ind}{out}.append(3 in {display})"]

    def attribute_use(self, ind: str, member: str, target: str | None) -> list[str]:
        value = self.rng.randrange(9)
        if target is None:
            return [f"{ind}{HOLDER}().{member} = {value}"]
        lines = [f"{ind}{target}.{member} = {value}"]
        if self.rng.random() < 0.3:
            lines.append(f"{ind}{target}.{member} += 1")
        if self.rng.random() < 0.3:
            lines.append(f"{ind}v = f'{{{target}.{member}}}'")
        return lines

    def function(self, ind: str, name: str, cls: str | None, depth: int, is_method: bool,
                 outer: set[str]) -> tuple[list[str], str]:
        """A function that returns what it logged. Gives its lines and the arguments to call it with."""
        rng = self.rng
        inner = ind + "    "
        params, args, head, own = (["self"] if is_method else []), [], [], set()
        declared_global = set()

        for member in MEMBERS if cls is not None else []:
            mangled = mangle(cls, member)
            role = rng.choice(["none", "none", "local", "param", "global", "outer", "outer"])
            if role == "outer" and mangled not in outer:
                role = "none"
            if role == "param":
                params.append(member)
                args.append(str(rng.randrange(9)))
                own.add(mangled)
            elif role == "local":
                head.append(f"{inner}{member} = {rng.randrange(9)}")
                own.add(mangled)
            elif role == "global":
                head = [f"{inner}global {member}"] + head + [f"{inner}{member} = {rng.randrange(9)}"]
                declared_global.add(mangled)
            elif role == "outer":
                if rng.random() < 0.5:
                    head = [f"{inner}nonlocal {member}"] + head
                    if rng.random() < 0.5:
                        head.append(f"{inner}{member} = {rng.randrange(9)}")
                else:
                    head.append(f"{inner}r.append({member})")

        lines = [f"{ind}def {name}({', '.join(params)}):"]
        if rng.random() < 0.15:
            lines.append(f"{inner}{self.text(cls)!r}")
        lines += [line for line in head if "global " in line or "nonlocal " in line]
        lines.append(f"{inner}r = []")
        lines += [line for line in head if "global " not in line and "nonlocal " not in line]

        # What an inner function may read: this function's own, and those around it that it doesn't
        # declare global.
        visible = (outer - declared_global) | own

        for _ in range(rng.randrange(1, 5)):
            kind = rng.choice(["display", "display", "constant", "attribute", "left out", "function", "class",
                               "import"])
            if kind == "display":
                lines += self.results(inner, "r", cls)
            elif kind == "import" and self.has_module:
                lines.append(f"{inner}from {MODULE} import {rng.choice(IMPORTED)}")
            elif kind == "constant":
                lines.append(f"{inner}v = {self.constant(cls)}")
            elif kind == "attribute" and cls is not None:
                target = "self" if is_method and rng.random() < 0.7 else None
                lines += self.attribute_use(inner, rng.choice(MEMBERS), target)
            elif kind == "left out":
                lines.append(f"{inner}{self.left_out(cls)}")
            elif kind == "function" and depth < 2:
                inner_name = f"f{self.number()}"
                inner_lines, inner_args = self.function(inner, inner_name, cls, depth + 1, False, visible)
                lines += inner_lines + [f"{inner}r.append({inner_name}({inner_args}))"]
            elif kind == "class" and depth < 2:
                lines += self.klass(inner, rng.choice(CLASSES), depth + 1, visible, "r")

        lines.append(f"{inner}return r")
        return lines, ", ".join(args)

    def klass(self, ind: str, name: str, depth: int, outer: set[str], out: str) -> list[str]:
        """A class, then the statements that call its methods and read what its body logged."""
        rng = self.rng
        inner = ind + "    "
        lines = [f"{ind}class {name}:"]
        after = []

        if rng.random() < 0.15:
            lines.append(f"{inner}{self.text(name)!r}")

        # A global declaration comes before any use of the name, and after a docstring.
        first = len(lines)

        for member in MEMBERS:
            mangled = mangle(name, member)
            role = rng.choice(["none", "none", "variable", "global", "outer", "method", "loop", "class", "import"])
            if role == "outer" and mangled not in outer:
                role = "none"
            if role == "import" and not self.has_module:
                role = "variable"
            if role == "variable":
                lines.append(f"{inner}{member} = {rng.randrange(9)}")
            elif role == "global":
                lines[first:first] = [f"{inner}global {member}"]
                lines.append(f"{inner}{member} = {rng.randrange(9)}")
            elif role == "outer":
                lines.append(f"{inner}x{self.number()} = {member}")
            elif role == "method":
                lines += [f"{inner}def {member}(self):", f"{inner}    return {self.constant(name)}"]
            elif role == "loop":
                lines += [f"{inner}for {member} in [{rng.randrange(9)}]:", f"{inner}    pass"]
            elif role == "class":
                lines += [f"{inner}class {member}:", f"{inner}    pass"]
            elif role == "import":
                lines.append(rng.choice([f"{inner}from {MODULE} import {member}", f"{inner}import {member}"]))

        for _ in range(rng.randrange(1, 5)):
            kind = rng.choice(["display", "constant", "attribute", "left out", "method", "method", "class"])
            if kind == "display":
                variable = f"x{self.number()}"
                lines.append(f"{inner}{variable} = list({self.display(name)})")
                after.append(f"{ind}{out}.append({name}.{variable})")
            elif kind == "constant":
                lines.append(f"{inner}y{self.number()} = {self.constant(name)}")
            elif kind == "attribute":
                lines += self.attribute_use(inner, rng.choice(MEMBERS), None)
            elif kind == "left out":
                lines.append(f"{inner}{self.left_out(name)}")
            elif kind == "method":
                method = f"m{self.number()}"
                method_lines, method_args = self.function(inner, method, name, depth + 1, True, outer)
                lines += method_lines
                after.append(f"{ind}{out}.append({name}().{method}({method_args}))")
            elif kind == "class" and depth < 2:
                nested = rng.choice(CLASSES)
                lines += self.klass(inner, nested, depth + 1, outer, f"z{self.number()}")
                # The nested class is an attribute of this one, so what its body logged is not read.
                lines = [line for line in lines if not line.startswith(f"{inner}z")]

        if len(lines) == 1:
            lines.append(f"{inner}pass")

        return lines + after

    def module_level(self) -> list[str]:
        rng = self.rng
        lines = ["log = []", f"class {HOLDER}:", "    pass"]

        for _ in range(rng.randrange(3, 7)):
            kind = rng.choice(["function", "class", "class", "display", "constant", "left out", "import"])
            if kind == "function":
                name = f"f{self.number()}"
                function_lines, args = self.function("", name, None, 0, False, set())
                lines += function_lines + [f"log.append({name}({args}))"]
            elif kind == "class":
                lines += self.klass("", rng.choice(CLASSES), 0, set(), "log")
            elif kind == "display":
                lines += self.results("", "log", None)
            elif kind == "constant":
                lines.append(f"v = {self.constant(None)}")
            elif kind == "left out":
                lines.append(self.left_out(None))
            elif kind == "import" and self.has_module:
                imported = rng.choice(IMPORTED)
                lines.append(rng.choice([f"from {MODULE} import {imported}", f"from {MODULE} import {imported} as w{self.number()}",
                                         f"import {MODULE}"]))

        return lines


def program(rng: random.Random) -> str:
    has_module = rng.random() < 0.35
    source = "\n".join(Program(rng, has_module).module_level()) + "\n"

    if not has_module:
        return source

    private = [mangle(c, m) for c in CLASSES for m in MEMBERS]
    module = "".join(f"{name} = {i}\n" for i, name in enumerate(IMPORTED + private))
    others = "".join(f"#### module {name}\nu = 1\n" for name in private)
    return f"#### module {MODULE}\n{module}{others}#### script\n{source}"


def programs(count: int, seed: int) -> list[str]:
    if not _pairs:
        find_pairs()

    rng = random.Random(seed)
    return [program(rng) for _ in range(count)]
