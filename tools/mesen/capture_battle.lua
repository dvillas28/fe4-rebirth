-- Japanese 1.0. Addresses from include/wram/{LowRAM,Bank7E}.h and layouts
-- from Characters.h, Items.h and Deployment.h in the disassembly.
local memory = emu.memType.snesMemory
local function word(offset) return emu.readWord(0x7E0000 + offset, memory) end
local function byte(offset) return emu.read(0x7E0000 + offset, memory) end
local function pointer(offset) return word(offset) + 65536 * byte(offset + 2) end
local function turn() return word(0xD8F) end
local function army() return word(0xD91) end

local names = {}
-- rlDeleteUnit can release a pointer and a reinforcement of the same type
-- can reuse it before the next player order. Forget the selected unit then.
emu.addMemoryCallback(function()
  names[word(0x56F)] = nil
end, emu.callbackType.exec, 0x8483B8)
local log = assert(io.open(OUTPUT .. "original.txt", "w"))
local function record(step)
  local function write(unit, field, value)
    log:write(step, " ", unit, " ", field, " ", value, "\n")
  end
  write("game", "turn", turn())
  write("game", "army", army())
  write("game", "position", word(0x4A2))
  for i = 0, 54 do write("game", "rng-" .. i, byte(0x46B + i)) end

  local alive = {}
  for slot = 0, 142, 2 do
    if word(0x438B + slot) & 0x80 ~= 0 then
      local unit = word(0x46EB + slot)
      local x, y = word(0x441B + slot), word(0x44AB + slot)
      local enemy = byte(unit) == 3
      local id = emu.readWord(pointer(unit + (enemy and 10 or 7)), memory)
      -- Keep the first tile to distinguish multiple copies of a generic enemy.
      local previous = names[unit]
      local name = previous and previous.id == id and previous.name or string.format("%d@%d,%d", id, x, y)
      alive[unit] = {id = id, name = name}
      write(name, "x", x)
      write(name, "y", y)
      write(name, "army", word(0x477B + slot))
      write(name, "hp", byte(word(unit + 1) + 13))
      write(name, "exp", enemy and 0 or byte(word(unit + 4) + 13))
      if not enemy then
        local stats = word(unit + 4)
        local fields = {"max-hp", "strength", "magic", "skill", "speed", "defense", "resistance", "luck"}
        for index, field in ipairs(fields) do write(name, field, byte(stats + index - 1)) end
        write(name, "level", byte(stats + 9))
        write(name, "gold", word(stats + 11))
      end
      local inventory = word(unit + 13)
      for index = 0, byte(inventory + 1) - 1 do
        local item = byte(inventory + 5 + index)
        -- rsGetRAMStructOffset uses one-based indices. The four-byte header
        -- starts at 3D87. Durability is byte 1 of each six-byte entry.
        write(name, "uses-" .. index, enemy and -1 or byte(0x3D8C + 6 * (item - 1)))
      end
    end
  end
  names = alive
  log:flush()
end

local function ready()
  return army() == 0 and word(0x302) == 0x12 and word(0x304) == 7
      and word(0x171A) == 0 and word(0x522) == 0
end

local replay = coroutine.create(function()
  local function pause(frames)
    for i = 1, frames do coroutine.yield() end
  end
  local function tap(button, frames)
    press({[button] = true})
    pause(4)
    press({})
    pause((frames or 30) - 4)
  end
  local function cursor()
    return (word(0x768) + word(0x598)) // 16, (word(0x76a) + word(0x59a)) // 16
  end
  local function move(tx, ty)
    for attempt = 1, 110 do
      local x, y = cursor()
      if x == tx and y == ty then return end
      if x ~= tx then
        tap(tx > x and "right" or "left", 20)
      else
        tap(ty > y and "down" or "up", 20)
      end
    end
    local x, y = cursor()
    error(string.format("Cursor at %d,%d instead of %d,%d", x, y, tx, ty))
  end
  local pending
  local step = 0
  record(step)
  pause(20)
  for line in io.lines(OUTPUT .. "orders.txt") do
    step = step + 1
    local before = turn()
    if line == "end" then
      move(62, 13)
      tap("a", 60)
      tap("up", 40)
      tap("a", 60)
      for i = 1, 300 do
        if ready() and turn() == before + 1 then break end
        tap("start", 20)
        tap(army() == 0 and "b" or "a", 20)
      end
      assert(turn() == before + 1, "Turn did not advance")
      pause(180)
    else
      local action, sx, sy, tx, ty = line:match("^(%a+) (%d+) (%d+) (%d+) (%d+)")
      assert(sx, "Unsupported order: " .. line)
      if pending then
        assert(action == "wait" and sx == tx and sy == ty and pending == sx .. "," .. sy,
            "Expected wait at " .. pending)
        if word(0x522) == 0 then tap("a", 90) end
        -- Talk can precede Wait. The optional row is zero-based.
        if line:match("^wait %d+ %d+ %d+ %d+ 1$") then tap("down") end
        tap("a", 120)
        pending = nil
      else
        move(tonumber(sx), tonumber(sy))
        tap("a", 70)
        move(tonumber(tx), tonumber(ty))
        tap("a", 250)
        if action == "heal" or action == "attack" then
          -- First available weapon/staff, then the highlighted target.
          for i = 1, 3 do tap("a", action == "heal" and 80 or 65) end
          pause(action == "heal" and 1200 or 1700)
          pending = tx .. "," .. ty
        else
          tap("a", 120)
        end
      end
    end
    pause(50)
    assert(pending or ready(), "Check the menu after order " .. step .. ": " .. line)
    record(step)
  end
  log:close()
  finish()
end)

onMapFrame(function()
  local ok, message = coroutine.resume(replay)
  assert(ok, message)
end)
