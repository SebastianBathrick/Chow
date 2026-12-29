// No function on purpose. `total` is a var, and so a global, because a top-level `let` can't be
// declared again when the script runs a second time in the same globals.
var total = 0;
for (let i = 0; i < 100000; i++) {
    if (i % 3 === 0) {
        total = (total + i * 2) % 1000003;
    } else {
        total = total + 1;
    }
}

var result = total;
