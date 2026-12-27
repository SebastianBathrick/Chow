def steps(n):
    count = 0
    while n != 1:
        if n % 2 == 0:
            n = n // 2
        else:
            n = 3 * n + 1
        count = count + 1
    return count

def run():
    t = 0
    for i in range(1, 3000):
        t = t + steps(i)
    return t

result = run()
