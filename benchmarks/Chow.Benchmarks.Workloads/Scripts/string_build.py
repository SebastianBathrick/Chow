def run():
    t = 0
    for i in range(20000):
        s = "item" + str(i) + ":" + str(i % 7)
        t = t + len(s)
    return t

result = run()
