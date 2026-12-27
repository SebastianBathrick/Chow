function makeCounter(step) {
    let count = 0;
    return function () {
        count = count + step;
        return count;
    };
}

function run() {
    const a = makeCounter(1);
    const b = makeCounter(3);
    let t = 0;
    for (let i = 0; i < 50000; i++) {
        t = (t + a() + b()) % 1000003;
    }
    return t;
}

var result = run();
