def run():
    t = 0
    for i in range(50000):
        t = add(t, i) % 1000003
    return t

result = run()
