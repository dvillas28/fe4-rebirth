-- Puts the cursor of the original on every kind of terrain and every castle. OUTPUT .. "part" says what to capture.
local memory = emu.memType.snesMemory
local wram, rom = emu.memType.snesWorkRam, emu.memType.snesPrgRom
local function word(offset) return emu.readWord(0x7E0000 + offset, memory) end
local function byte(offset) return emu.read(0x7E0000 + offset, memory) end
local function shoot(name)
  local file = assert(io.open(OUTPUT .. name .. ".png", "wb"))
  file:write(emu.takeScreenshot())
  file:close()
end

local FLAGS, OWNERS, TURN = 0x788, 0x4E45, 0xD8F
local TERRAINS, MAP = 0x12000, 0x12400
local WINDOWS = 0xA800
-- The first castle of the prologue: its record in the file, and where the game keeps who owns each one.
local CASTLE_X, CASTLE_Y = 60, 10

local function pause(frames) for _ = 1, frames do coroutine.yield() end end
local function tap(button, frames)
  press({[button] = true})
  pause(4)
  press({})
  pause((frames or 30) - 4)
end
local function place() return (word(0x768) + word(0x598)) // 16, (word(0x76A) + word(0x59A)) // 16 end
local function move(tx, ty)
  for _ = 1, 150 do
    local x, y = place()
    if x == tx and y == ty then return end
    if x ~= tx then tap(tx > x and "right" or "left", 20) else tap(ty > y and "down" or "up", 20) end
  end
  error(string.format("The cursor does not reach %d,%d", tx, ty))
end
-- The original writes the window again when the cursor comes to rest, and this makes it believe so.
local function refresh()
  emu.write(FLAGS + 1, byte(FLAGS + 1) | 0x80, wram)
  pause(6)
end
local function hasWindow()
  for _, column in ipairs({2, 21}) do
    if emu.readWord(WINDOWS + (32 + column) * 2, emu.memType.snesVideoRam) & 0x3FF == 0x368 then return true end
  end
  return false
end

local lines = {}
local function note(name, value) lines[#lines + 1] = name .. " " .. tostring(value) end

local parts = {}

-- Every terrain, every castle, and what the window says in each tile around the first castle.
function parts.letters()
  pause(60)
  move(62, 13)
  local tile = word(MAP + (13 * 64 + 62) * 2) & 0x3FF
  local before = byte(TERRAINS + tile)
  for terrain = 0, 25 do
    emu.write(TERRAINS + tile, terrain, wram)
    refresh()
    shoot("terrain-" .. terrain)
  end
  emu.write(TERRAINS + tile, before, wram)
  move(61, 10)
  pause(30)
  local entry = word(0x590)
  local address = emu.convertAddress(0x900000 | entry, memory).address
  assert(emu.read(address + 3, rom) == CASTLE_X and emu.read(address + 4, rom) == CASTLE_Y, "The cursor is not on the first castle.")
  local kept = emu.read(address + 1, rom)
  for name = 0, 45 do
    emu.write(address + 1, name, rom)
    refresh()
    shoot("castle-" .. name)
  end
  emu.write(address + 1, kept, rom)
  for y = 8, 14 do
    for x = 58, 62 do
      move(x, y)
      pause(30)
      shoot(string.format("tile-%d-%d", x, y))
    end
  end
end

function parts.owners()
  pause(60)
  move(62, 13)
  pause(30)
  shoot("owner-none")
  move(61, 10)
  local id = 0
  local kept = byte(OWNERS + id)
  -- An army that is not in the chapter is neutral.
  for name, army in pairs({own = 0, enemy = 1, allied = 2, neutral = 4}) do
    emu.write(OWNERS + id, (kept & 0xF8) | army, wram)
    refresh()
    shoot("owner-" .. name)
  end
end

function parts.hiding()
  pause(60)
  move(62, 13)
  pause(60)
  note("free", hasWindow())
  -- How long it takes to say what is under the cursor, and whether it goes away meanwhile.
  local seen = true
  press({left = true})
  for _ = 1, 60 do
    pause(1)
    seen = seen and hasWindow()
  end
  press({})
  pause(30)
  note("moving", seen)
  move(62, 13)
  pause(30)
  press({y = true})
  pause(20)
  note("holding-y", hasWindow())
  press({})
  pause(30)
  tap("a", 60)
  note("map-menu", hasWindow())
  tap("b", 60)
  note("after-menu", hasWindow())
  tap("start", 90)
  note("minimap", hasWindow())
  tap("start", 90)
  move(60, 13)
  pause(30)
  note("on-unit", hasWindow())
  tap("a", 60)
  note("selected", hasWindow())
  move(57, 13)
  pause(30)
  note("choosing-tile", hasWindow())
  tap("a", 200)
  note("unit-menu", hasWindow())
  tap("b", 120)
  tap("b", 120)
  note("after-unit", hasWindow())
  move(51, 14)
  tap("a", 60)
  note("looking-at-enemy", hasWindow())
  tap("b", 60)
  move(54, 13)
  pause(30)
  note("before-phase", hasWindow())
  tap("a", 60)
  tap("up", 40)
  tap("a", 40)
  -- It goes through what they say, until the turn changes.
  local turn, shown = word(TURN), false
  while word(TURN) == turn do
    press({a = frame % 40 < 4})
    pause(1)
    shown = shown or hasWindow()
  end
  note("in-enemy-phase", shown)
  -- The new turn begins with a conversation.
  for i = 1, 5000 do
    if hasWindow() then break end
    press({a = i % 40 < 4})
    pause(1)
  end
  press({})
  note("in-next-turn", hasWindow())
end

local file = assert(io.open(OUTPUT .. "part", "r"))
local part = file:read("a")
file:close()

local captures = coroutine.create(function()
  parts[part]()
  local notes = assert(io.open(OUTPUT .. "notes", "w"))
  notes:write(table.concat(lines, "\n"))
  notes:close()
  finish()
end)
onMapFrame(function()
  local ok, message = coroutine.resume(captures)
  assert(ok, message)
end)
