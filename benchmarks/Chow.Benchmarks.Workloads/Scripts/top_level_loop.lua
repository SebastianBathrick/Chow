-- No function on purpose. `local` is how a Lua script ordinarily declares a variable at the top
-- level too, so unlike the Python version only `result` is a global.
local total = 0
for i = 0, 99999 do
    if i % 3 == 0 then
        total = (total + i * 2) % 1000003
    else
        total = total + 1
    end
end

result = total
