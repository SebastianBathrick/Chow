local Account = {}
Account.__index = Account

function Account.new(balance)
    return setmetatable({ balance = balance }, Account)
end

function Account:deposit(amount)
    self.balance = self.balance + amount
    return self.balance
end

local function run()
    local account = Account.new(10)
    local t = 0
    for i = 0, 49999 do
        t = (t + account:deposit(i % 5)) % 1000003
    end
    return t
end

result = run()
