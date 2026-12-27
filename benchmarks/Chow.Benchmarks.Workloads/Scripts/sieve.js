function run() {
    const n = 30000;
    const flags = [];
    for (let i = 0; i <= n; i++) {
        flags.push(true);
    }
    let count = 0;
    let p = 2;
    while (p <= n) {
        if (flags[p]) {
            count = count + 1;
            let m = p * p;
            while (m <= n) {
                flags[m] = false;
                m = m + p;
            }
        }
        p = p + 1;
    }
    return count;
}

var result = run();
