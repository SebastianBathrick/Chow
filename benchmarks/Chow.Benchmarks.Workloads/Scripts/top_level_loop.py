# No function on purpose: every variable here is a global.
total = 0
for i in range(100000):
    if i % 3 == 0:
        total = (total + i * 2) % 1000003
    else:
        total = total + 1

result = total
