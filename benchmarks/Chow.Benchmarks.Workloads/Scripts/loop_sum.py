def run():
    t = 0
    for i in range(200000):
        t = (t + i * 3) % 1000003
    return t

result = run()
