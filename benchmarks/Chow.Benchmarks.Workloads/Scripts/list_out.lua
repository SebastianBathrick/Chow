function make(start)
    local values = {}
    -- Appends by index, for the reason given in list_fill_sum.lua.
    for i = 0, 99 do
        values[i + 1] = start + i
    end
    return values
end
