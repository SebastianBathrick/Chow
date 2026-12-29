function score(unit)
    if unit.health < unit.armor then
        return unit.speed
    end
    return (unit.health - unit.armor) * unit.speed + unit.x + unit.y
end
