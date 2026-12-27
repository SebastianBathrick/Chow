local function run()
    local t = 0
    for i = 0, 49999 do
        t = add(t, i) % 1000003
    end
    return t
end

result = run()
