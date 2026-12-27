function run() {
    let t = 0;
    for (let i = 0; i < 50000; i++) {
        t = add(t, i) % 1000003;
    }
    return t;
}

var result = run();
