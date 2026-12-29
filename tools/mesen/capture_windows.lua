-- Opens the windows of the original, one after the other. OUTPUT .. "part" says which ones.
local memory = emu.memType.snesMemory
local function word(offset) return emu.readWord(0x7E0000 + offset, memory) end
local function byte(offset) return emu.read(0x7E0000 + offset, memory) end
local function poke(offset, value) emu.write(offset, value, emu.memType.snesWorkRam) end
local function save(name, bytes)
  local file = assert(io.open(OUTPUT .. name, "wb"))
  file:write(bytes)
  file:close()
end

-- Where the map has the windows, and the options theirs.
local MAP_WINDOWS, OPTIONS, SCENE_WINDOWS = 0xA800, 0x4000, 0xD000
local function shoot(name, tiles)
  save(name .. ".png", emu.takeScreenshot())
  if tiles then
    -- Only tells where each window is: the comparison looks at the screen.
    local bytes = {}
    for i = 0, 2047 do bytes[i + 1] = string.char(emu.read(tiles + i, emu.memType.snesVideoRam)) end
    save(name .. ".tiles", table.concat(bytes))
  end
end
local function tile(column, row)
  return emu.readWord(MAP_WINDOWS + (row * 32 + column) * 2, emu.memType.snesVideoRam) & 0x3FF
end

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
local function waitFor(what, button, condition)
  for i = 1, 6000 do
    if condition() then return end
    press({[button] = i % 40 < 4})
    pause(1)
  end
  error("There is no " .. what)
end
local function unitAt(x, y)
  for slot = 0, 142, 2 do
    if word(0x438B + slot) & 0x80 ~= 0 and word(0x441B + slot) == x and word(0x44AB + slot) == y then
      return word(0x46EB + slot)
    end
  end
  error(string.format("There is no unit at %d,%d", x, y))
end
-- The first fight, with enough experience to go up a level.
local function goToFight()
  local unit = unitAt(60, 13)
  poke(word(unit + 4) + 13, 95)
  move(60, 13)
  tap("a", 70)
  move(51, 13)
  tap("a", 250)
end

-- From a tile without units.
local function endTurn()
  tap("a", 60)
  tap("up", 40)
  press({a = true})
  pause(4)
  press({})
end
-- The first one with two windows on the map, in the enemy phase.
local function waitForDialogue()
  waitFor("dialogue", "a", function() return tile(1, 1) == 0x304 and tile(1, 19) == 0x304 and tile(10, 8) == 0x32A and tile(18, 18) == 0x328 end)
  press({})
end
-- It blinks between its two pictures, once all the text is there. The English one is longer.
local function shootArrow()
  press({})
  pause(900)
  for i = 0, 15 do
    shoot("arrow-" .. i)
    pause(4)
  end
end

local parts = {}

function parts.map()
  pause(60)
  move(62, 13)
  pause(60)
  shoot("terrain", MAP_WINDOWS)
  tap("a", 60)
  shoot("map-menu", MAP_WINDOWS)
  tap("b", 60)
  move(59, 12)
  pause(60)
  shoot("own-castle", MAP_WINDOWS)
  move(51, 14)
  pause(60)
  shoot("enemy-unit", MAP_WINDOWS)
  goToFight()
  -- The weapon breaks in the fight. Its number in the list of the army is from 1.
  local weapon = byte(word(unitAt(51, 13) + 13) + 5)
  poke(0x3D8C + 6 * (weapon - 1), 1)
  shoot("unit-menu", MAP_WINDOWS)
  tap("a", 65)
  shoot("weapons", MAP_WINDOWS)
  tap("a", 80)
  shoot("forecast", MAP_WINDOWS)
  poke(0xD70, byte(0xD70) | 0x20) -- The fight is on the map.
  tap("a", 240)
  shoot("fight", MAP_WINDOWS)
  waitFor("experience", "select", function() return tile(5, 13) == 0x340 and tile(26, 15) == 0x342 end)
  pause(20)
  shoot("experience", MAP_WINDOWS)
  waitFor("notice", "select", function()
    -- Its width depends on the text.
    for column = 0, 15 do
      if tile(column, 13) == 0x340 and tile(column, 16) == 0x340 then return true end
    end
  end)
  pause(60)
  shoot("fight-notice", MAP_WINDOWS)
  pause(300)
  tap("a", 120)
  tap("a", 120)
  move(54, 13)
  shoot("before-phase")
  endTurn()
  waitFor("banner", "select", function() return tile(1, 0) == 0x308 end)
  pause(40)
  shoot("enemy-phase")
  -- The fight of Midir fills the screen, and starts with what they say.
  waitFor("message", "a", function() return emu.readWord(SCENE_WINDOWS + (16 * 32 + 9) * 2, emu.memType.snesVideoRam) & 0x3FF == 0xE3 end)
  pause(60)
  shoot("scene-message")
  waitForDialogue()
  pause(30)
  shoot("dialogue", MAP_WINDOWS)
end

function parts.castles()
  pause(60)
  move(33, 25)
  pause(60)
  shoot("allied-castle", MAP_WINDOWS)
  move(62, 13)
  tap("a", 60)
  for _ = 1, 4 do tap("down", 20) end
  tap("a", 120)
  shoot("options", OPTIONS)
end

function parts.scene()
  pause(60)
  goToFight()
  tap("a", 65)
  tap("a", 80)
  tap("a", 400)
  shoot("scene-status")
  pause(240)
  shoot("scene-experience")
  pause(280)
  shoot("scene-level")
end

function parts.opening()
  -- The conversations are not skipped.
  waitFor("conversation", "a", function() return frame > 2215 end)
  shoot("conversation")
  waitFor("castle name", "a", function() return tile(16, 7) == 0x369 or tile(16, 8) == 0x36C end)
  pause(20)
  shoot("castle-name", MAP_WINDOWS)
end

function parts.icons()
  pause(60)
  move(62, 13)
  tap("a", 60)
  shoot("hand")
  for _ = 1, 3 do tap("down", 20) end
  tap("a", 150)
  for i = 0, 17 do
    shoot("skill-" .. i)
    tap("down", 40)
  end
  tap("b", 200)
  move(62, 13)
  tap("a", 60)
  for _ = 1, 4 do tap("down", 20) end
  tap("a", 120)
  shoot("option-icons")
  tap("b", 200)
  move(59, 12)
  pause(60)
  shoot("avoid")
  goToFight()
  tap("a", 65)
  shoot("weapon-icons")
end

parts["conversation-arrow"] = function()
  waitFor("conversation", "a", function() return frame > 2215 end)
  shootArrow()
end

parts["map-arrow"] = function()
  pause(60)
  move(54, 13)
  endTurn()
  waitForDialogue()
  shootArrow()
end

local file = assert(io.open(OUTPUT .. "part", "r"))
local part = file:read("a")
file:close()
if part == "opening" or part == "conversation-arrow" then
  MAP_FRAME = OPENING_FRAMES
  STORY_FRAMES = OPENING_FRAMES
end

local captures = coroutine.create(function()
  parts[part]()
  finish()
end)
onMapFrame(function()
  local ok, message = coroutine.resume(captures)
  assert(ok, message)
end)
