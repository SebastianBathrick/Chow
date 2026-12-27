local function make_counter(step)
    local count = 0
    return function()
        count = count + step
        return count
    end
end

local function run()
    local a = make_counter(1)
    local b = make_counter(3)
    local t = 0
    for i = 1, 50000 do
        t = (t + a() + b()) % 1000003
    end
    return t
end

result = run()
