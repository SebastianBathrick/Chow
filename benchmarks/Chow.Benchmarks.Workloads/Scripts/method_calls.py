class Account:
    def __init__(self, balance):
        self.balance = balance

    def deposit(self, amount):
        self.balance = self.balance + amount
        return self.balance

def run():
    account = Account(10)
    t = 0
    for i in range(50000):
        t = (t + account.deposit(i % 5)) % 1000003
    return t

result = run()
