function steps(n) {
    let count = 0;
    while (n !== 1) {
        if (n % 2 === 0) {
            n = n / 2;
        } else {
            n = 3 * n + 1;
        }
        count = count + 1;
    }
    return count;
}

function run() {
    let t = 0;
    for (let i = 1; i < 3000; i++) {
        t = t + steps(i);
    }
    return t;
}

var result = run();
