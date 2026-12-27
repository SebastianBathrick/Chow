function run() {
    const items = [];
    for (let i = 0; i < 50000; i++) {
        items.push(i * 2);
    }
    let t = 0;
    for (let i = 0; i < 50000; i++) {
        t = t + items[i];
    }
    return t + items.length;
}

var result = run();
