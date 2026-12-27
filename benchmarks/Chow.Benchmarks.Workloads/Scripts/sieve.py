def run():
    n = 30000
    flags = []
    for i in range(n + 1):
        flags.append(True)
    count = 0
    p = 2
    while p <= n:
        if flags[p]:
            count = count + 1
            m = p * p
            while m <= n:
                flags[m] = False
                m = m + p
        p = p + 1
    return count

result = run()
