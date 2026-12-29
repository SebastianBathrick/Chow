function total(values)
    local t = 0
    for _, v in ipairs(values) do
        t = t + v
    end
    return t
end
