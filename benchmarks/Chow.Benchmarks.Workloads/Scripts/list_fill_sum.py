def run():
    items = []
    for i in range(50000):
        items.append(i * 2)
    t = 0
    for i in range(50000):
        t = t + items[i]
    return t + len(items)

result = run()
