function run() {
    const d = new Map();
    for (let i = 0; i < 10000; i++) {
        d.set("k" + i, i);
    }
    let t = 0;
    for (let i = 0; i < 10000; i++) {
        const key = "k" + i;
        if (d.has(key)) {
            t = t + d.get(key);
        }
    }
    return t;
}

var result = run();
