function run() {
    const d = new Map();
    for (let i = 0; i < 20000; i++) {
        d.set(i * 7, i + 1);
    }
    let t = 0;
    for (let i = 0; i < 20000; i++) {
        t = t + d.get(i * 7);
    }
    return t;
}

var result = run();
