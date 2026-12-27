local function run()
    local d = {}
    for i = 0, 9999 do
        d["k" .. i] = i
    end
    local t = 0
    for i = 0, 9999 do
        local key = "k" .. i
        if d[key] ~= nil then
            t = t + d[key]
        end
    end
    return t
end

result = run()
