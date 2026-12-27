def run():
    total = 0
    y = 0
    while y < 40:
        x = 0
        while x < 40:
            cr = x / 20.0 - 1.5
            ci = y / 20.0 - 1.0
            zr = 0.0
            zi = 0.0
            n = 0
            while n < 50 and zr * zr + zi * zi <= 4.0:
                t = zr * zr - zi * zi + cr
                zi = 2.0 * zr * zi + ci
                zr = t
                n = n + 1
            total = total + n
            x = x + 1
        y = y + 1
    return total

result = run()
