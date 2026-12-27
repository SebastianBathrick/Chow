def run():
    d = {}
    for i in range(10000):
        d["k" + str(i)] = i
    t = 0
    for i in range(10000):
        key = "k" + str(i)
        if key in d:
            t = t + d[key]
    return t

result = run()
