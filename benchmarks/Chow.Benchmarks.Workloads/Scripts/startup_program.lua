local Inventory = {}
Inventory.__index = Inventory

function Inventory.new()
    return setmetatable({ items = {}, count = 0 }, Inventory)
end

function Inventory:add(name, amount)
    if self.items[name] ~= nil then
        self.items[name] = self.items[name] + amount
    else
        self.items[name] = amount
        self.count = self.count + 1
    end
    return self.items[name]
end

function Inventory:total()
    local t = 0
    for _, amount in pairs(self.items) do
        t = t + amount
    end
    return t
end

local function clamp(value, low, high)
    if value < low then
        return low
    end
    if value > high then
        return high
    end
    return value
end

local function average(values)
    if #values == 0 then
        return 0
    end
    local t = 0
    for _, v in ipairs(values) do
        t = t + v
    end
    return math.floor(t / #values)
end

local function make_scaler(factor)
    return function(x)
        return x * factor
    end
end

local function gcd(a, b)
    while b ~= 0 do
        local r = a % b
        a = b
        b = r
    end
    return a
end

local function describe(score)
    if score >= 90 then
        return "high"
    elseif score >= 50 then
        return "middle"
    else
        return "low"
    end
end

local function run()
    local inventory = Inventory.new()
    inventory:add("ore", 5)
    inventory:add("wood", 7)
    inventory:add("ore", 4)
    local double = make_scaler(2)
    local scores = { clamp(120, 0, 100), clamp(-5, 0, 100), 42 }
    local label = describe(average(scores))
    return inventory:total() + double(inventory.count) + gcd(84, 36) + #label
end

result = run()
