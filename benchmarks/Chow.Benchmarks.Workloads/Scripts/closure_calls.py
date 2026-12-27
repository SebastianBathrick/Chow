def make_counter(step):
    count = 0
    def bump():
        nonlocal count
        count = count + step
        return count
    return bump

def run():
    a = make_counter(1)
    b = make_counter(3)
    t = 0
    for i in range(50000):
        t = (t + a() + b()) % 1000003
    return t

result = run()
