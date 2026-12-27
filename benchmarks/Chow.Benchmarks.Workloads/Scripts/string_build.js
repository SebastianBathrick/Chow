function run() {
    let t = 0;
    for (let i = 0; i < 20000; i++) {
        const s = "item" + i + ":" + (i % 7);
        t = t + s.length;
    }
    return t;
}

var result = run();
