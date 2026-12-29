-- Opens the full screens of the original, one after the other. OUTPUT .. "part" says which ones.
local memory, workRam = emu.memType.snesMemory, emu.memType.snesWorkRam
local function word(offset) return emu.readWord(0x7E0000 + offset, memory) end
local function save(name, bytes)
  local file = assert(io.open(OUTPUT .. name, "wb"))
  file:write(bytes)
  file:close()
end
local function shoot(name) save(name .. ".png", emu.takeScreenshot()) end
local function pause(frames) for _ = 1, frames do coroutine.yield() end end
local function tap(button, frames)
  press({[button] = true})
  pause(4)
  press({})
  pause((frames or 30) - 4)
end
local function move(tx, ty)
  for _ = 1, 150 do
    local x, y = (word(0x768) + word(0x598)) // 16, (word(0x76A) + word(0x59A)) // 16
    if x == tx and y == ty then return end
    if x ~= tx then tap(tx > x and "right" or "left", 20) else tap(ty > y and "down" or "up", 20) end
  end
  error(string.format("The cursor does not reach %d,%d", tx, ty))
end
local function unitAt(x, y)
  for slot = 0, 142, 2 do
    if word(0x438B + slot) & 0x80 ~= 0 and word(0x441B + slot) == x and word(0x44AB + slot) == y then
      return word(0x46EB + slot)
    end
  end
  error(string.format("There is no unit at %d,%d", x, y))
end
-- Several captures in a row, for what blinks or moves.
local function shootMany(name, count, frames)
  for i = 0, count - 1 do
    shoot(name .. "-" .. i)
    pause(frames)
  end
end
-- From a tile without units, with the row of the menu from 0.
local function openMenu(row, frames)
  move(62, 13)
  tap("a", 60)
  for _ = 1, row do tap("down", 20) end
  tap("a", frames or 150)
end

-- The sheet of Sigurd, at the two ends, and his page of holy blood.
local function sheet(many)
  move(60, 13)
  tap("x", 120)
  shootMany("sheet", many, 8)
  tap("down", 90)
  shootMany("sheet-down", many, 8)
  tap("a", 150)
  shootMany("blood", many == 1 and 1 or 40, 3)
  tap("b", 120)
  tap("b", 120)
end

local parts = {}

function parts.sheet()
  pause(60)
  sheet(1)
end

function parts.lists()
  pause(60)
  openMenu(0)
  shoot("units")
  tap("b", 150)
  openMenu(1)
  shoot("items")
  tap("y", 60)
  shoot("items-order")
  tap("b", 60)
  tap("b", 150)
  openMenu(2)
  shoot("armies")
  tap("x", 90)
  shoot("army")
  tap("b", 90)
  tap("b", 150)
  openMenu(3)
  shoot("skills")
end

-- Sigurd goes into his castle. He can still act, so that the castle offers all that he can do there.
local function enterCastle()
  local states = word(unitAt(60, 13) + 1)
  move(60, 13)
  tap("a", 70)
  move(60, 12)
  tap("a", 250)
  tap("a", 300)
  for _ = 1, 40 do
    if word(0x302) == 0x12 and word(0x304) == 7 and word(0x171A) == 0 and word(0x522) == 0 then break end
    tap("start", 40)
  end
  local moved = 0x4000
  emu.writeWord(states, word(states) & ~moved & 0xFFFF, workRam)
  move(60, 12)
  tap("a", 200)
end

function parts.castle()
  pause(60)
  enterCastle()
  shoot("courtyard")
  tap("a", 60)
  shoot("courtyard-commands")
  tap("a", 120)
  shoot("town")
  local shops = {{"repair"}, {"secondhand", "right"}, {"depot", "right"}, {"augury", "down", "left"}}
  for _, shop in ipairs(shops) do
    for i = 2, #shop do tap(shop[i], 20) end
    tap("a", 130)
    shoot(shop[1])
    -- The keeper says goodbye first.
    local town = false
    for _ = 1, 8 do
      tap("b", 60)
      -- wCastleCursorState is the one of the town, and its step is not one of a shop.
      if word(0x304) == 1 then town = true break end
    end
    assert(town, "The town does not come back from " .. shop[1])
    pause(60)
  end
  -- Back in the courtyard, the fourth command.
  tap("b", 200)
  tap("a", 60)
  for _ = 1, 3 do tap("right", 20) end
  tap("a", 150)
  shoot("class-change")
end

parts["castle-marks"] = function()
  pause(60)
  enterCastle()
  -- wCastleCursorState, as when choosing who gets the gold. Sigurd is alone, so the original does not offer it.
  emu.writeWord(0x891, 5, workRam)
  pause(2)
  shootMany("target", 4, 8)
  emu.writeWord(0x891, 0, workRam)
  pause(10)
  tap("a", 60)
  tap("a", 120)
  tap("a", 130)
  shoot("shop")
  tap("b", 130)
  shootMany("goodbye", 12, 4)
end

function parts.saving()
  pause(60)
  openMenu(5, 200)
  shoot("save")
  -- rsSetupGameOverScreen, as when Sigurd falls.
  emu.writeWord(0xD7, 0xB1E1, workRam)
  -- It takes that long to be bright, and the shadow starts to move soon after.
  pause(134)
  shootMany("game-over", 50, 1)
end

parts["sheet-marks"] = function()
  pause(60)
  sheet(5)
end

parts["list-marks"] = function()
  pause(60)
  openMenu(0)
  shoot("units")
  tap("right", 120)
  shootMany("units-page", 5, 8)
  tap("b", 150)
  openMenu(1)
  shoot("items")
  tap("b", 150)
  openMenu(2)
  shoot("armies")
end

parts["save-marks"] = function()
  pause(60)
  -- The original saves by itself in the first place.
  openMenu(4)
  for _ = 1, 6 do tap("down", 20) end
  tap("right", 30)
  tap("b", 200)
  openMenu(5, 200)
  shootMany("save", 20, 4)
  tap("a", 90)
  shoot("save-confirm")
end

local file = assert(io.open(OUTPUT .. "part", "r"))
local part = file:read("a")
file:close()
local captures = coroutine.create(function()
  parts[part]()
  finish()
end)
onMapFrame(function()
  local ok, message = coroutine.resume(captures)
  assert(ok, message)
end)
