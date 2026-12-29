-- Two teams of units move along a line and fight. Everything is a whole number, and the random
-- numbers come from the script, so every language plays out the same battle.
--
-- The host runs this once and then calls step for each battle. Running the whole script every time
-- would define the class anew, and IronPython then has to work out every use of it again.
local Unit = {}
Unit.__index = Unit

function Unit.new(team, health, speed)
    return setmetatable({ team = team, health = health, speed = speed, position = 0 }, Unit)
end

function Unit:move(steps)
    self.position = (self.position + steps * self.speed) % 100
end

function Unit:take_hit(damage)
    self.health = self.health - damage
    return self.health <= 0
end

local function next_random(seed)
    return (seed * 171 + 11213) % 53125
end

local function distance(a, b)
    if a.position > b.position then
        return a.position - b.position
    end
    return b.position - a.position
end

local function find_target(unit, units)
    local best = nil
    local best_distance = 1000
    for _, other in ipairs(units) do
        if other.team ~= unit.team and other.health > 0 then
            local gap = distance(unit, other)
            if gap < best_distance then
                best = other
                best_distance = gap
            end
        end
    end
    return best
end

local function survivors(units)
    local kept = {}
    -- Counts what it appends, for the reason given in list_fill_sum.lua.
    local count = 0
    for _, unit in ipairs(units) do
        if unit.health > 0 then
            count = count + 1
            kept[count] = unit
        end
    end
    return kept
end

local function checksum(units, gold)
    local t = 0
    for _, unit in ipairs(units) do
        t = (t * 31 + unit.position * 7 + unit.health) % 1000003
    end
    for _, amount in pairs(gold) do
        t = t + amount
    end
    return t
end

function step(seed)
    local gold = { red = 100, blue = 100 }
    local alive = { red = 0, blue = 0 }
    local teams = { "red", "blue" }
    local units = {}
    for tick = 0, 39 do
        for _, team in ipairs(teams) do
            gold[team] = gold[team] + 10
            while gold[team] >= 10 and alive[team] < 12 do
                seed = next_random(seed)
                units[#units + 1] = Unit.new(team, 10 + seed % 10, 1 + seed % 3)
                gold[team] = gold[team] - 10
                alive[team] = alive[team] + 1
            end
        end
        for _, unit in ipairs(units) do
            if unit.health > 0 then
                seed = next_random(seed)
                unit:move(1 + seed % 5)
                local target = find_target(unit, units)
                if target ~= nil and distance(unit, target) <= 10 then
                    if target:take_hit(1 + math.floor(seed / 10000)) then
                        gold[unit.team] = gold[unit.team] + 5
                        alive[target.team] = alive[target.team] - 1
                    end
                end
            end
        end
        units = survivors(units)
    end
    return checksum(units, gold)
end
