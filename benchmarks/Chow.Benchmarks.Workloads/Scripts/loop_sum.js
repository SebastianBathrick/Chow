function run() {
    let t = 0;
    for (let i = 0; i < 200000; i++) {
        t = (t + i * 3) % 1000003;
    }
    return t;
}

var result = run();
