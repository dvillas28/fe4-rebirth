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

local orders = {}
for line in io.lines(OUTPUT .. "orders.txt") do
  assert(line == "end", "Unsupported order: " .. line)
  orders[#orders + 1] = line
end
-- Move off the lord, open the map menu, wrap to the last entry and confirm.
local actions = { [20] = "right", [60] = "a", [120] = "up", [160] = "a" }
local elapsed, step, idle = 0, 0, 0
onMapFrame(function()
  if elapsed == 0 then record(step) end
  local button = actions[elapsed]
  if elapsed > 200 then
    -- Map step 7 accepts player orders after the events and healing.
    if army() == 0 and turn() == step + 2 and word(0x302) == 0x12
        and word(0x304) == 7 and word(0x171A) == 0 and word(0x522) == 0 then
      idle = idle + 1
      if idle == 50 then
        step = step + 1
        if step == #orders then
          record(step)
          log:close()
          finish()
          return
        end
        elapsed, idle = -1, 0
      end
    else
      idle = 0
      if elapsed % 40 == 0 then button = "start" end
      if elapsed % 40 == 20 then button = army() == 0 and "b" or "a" end
    end
  end
  if button then press({[button] = true}) elseif elapsed % 10 == 4 then press({}) end
  assert(elapsed < 12000, "Turn did not finish. Check the menu inputs for turn " .. turn())
  elapsed = elapsed + 1
end)
