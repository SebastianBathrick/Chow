local function run()
    local n = 30000
    local flags = {}
    for i = 0, n do
        flags[i] = true
    end
    local count = 0
    local p = 2
    while p <= n do
        if flags[p] then
            count = count + 1
            local m = p * p
            while m <= n do
                flags[m] = false
                m = m + p
            end
        end
        p = p + 1
    end
    return count
end

result = run()
