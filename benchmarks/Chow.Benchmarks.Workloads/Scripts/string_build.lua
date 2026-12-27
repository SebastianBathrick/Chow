local function run()
    local t = 0
    for i = 0, 19999 do
        local s = "item" .. i .. ":" .. (i % 7)
        t = t + #s
    end
    return t
end

result = run()
