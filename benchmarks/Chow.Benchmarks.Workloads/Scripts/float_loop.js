function run() {
    let total = 0;
    let y = 0;
    while (y < 40) {
        let x = 0;
        while (x < 40) {
            const cr = x / 20.0 - 1.5;
            const ci = y / 20.0 - 1.0;
            let zr = 0.0;
            let zi = 0.0;
            let n = 0;
            while (n < 50 && zr * zr + zi * zi <= 4.0) {
                const t = zr * zr - zi * zi + cr;
                zi = 2.0 * zr * zi + ci;
                zr = t;
                n = n + 1;
            }
            total = total + n;
            x = x + 1;
        }
        y = y + 1;
    }
    return total;
}

var result = run();
