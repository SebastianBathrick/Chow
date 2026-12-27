local function run()
    local items = {}
    -- Appends by index. items[#items + 1] would measure the length operator instead, which
    -- MoonSharp recomputes on every append.
    for i = 0, 49999 do
        items[i + 1] = i * 2
    end
    local t = 0
    for i = 1, 50000 do
        t = t + items[i]
    end
    return t + #items
end

result = run()
