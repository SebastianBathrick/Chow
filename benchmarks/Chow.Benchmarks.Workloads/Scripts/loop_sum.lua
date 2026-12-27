local function run()
    local t = 0
    for i = 0, 199999 do
        t = (t + i * 3) % 1000003
    end
    return t
end

result = run()
