local function run()
    local total = 0
    local y = 0
    while y < 40 do
        local x = 0
        while x < 40 do
            local cr = x / 20.0 - 1.5
            local ci = y / 20.0 - 1.0
            local zr = 0.0
            local zi = 0.0
            local n = 0
            while n < 50 and zr * zr + zi * zi <= 4.0 do
                local t = zr * zr - zi * zi + cr
                zi = 2.0 * zr * zi + ci
                zr = t
                n = n + 1
            end
            total = total + n
            x = x + 1
        end
        y = y + 1
    end
    return total
end

result = run()
