local function run()
    local d = {}
    for i = 0, 19999 do
        d[i * 7] = i + 1
    end
    local t = 0
    for i = 0, 19999 do
        t = t + d[i * 7]
    end
    return t
end

result = run()
