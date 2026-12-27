def run():
    d = {}
    for i in range(20000):
        d[i * 7] = i + 1
    t = 0
    for i in range(20000):
        t = t + d[i * 7]
    return t

result = run()
