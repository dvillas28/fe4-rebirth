-- Records the narration on the map of the continent before the prologue, frame by frame, until the screen is black.
-- A is only pressed when the text waits for it, so the rest lasts what it lasts by itself. When nothing has moved for a while, only one picture
-- of each eight is recorded.
--   frames.txt  a line for each frame: its number, the brightness, the place of the map, the status of the text, what ran since the line
--               before, and whether it has a picture. What ran is in order: each command with its values, and each time that the original
--               moves on something that changes by itself, with its counter of frames. It does not do it in every frame, because loading
--               something takes longer.
--   lines.bin   the lines of the picture that changed: number of the frame, of the line, and its colors of 15 bits
OPENING_FRAMES, STORY_FRAMES, MAP_FRAME = 1, 1, 1
local MEMORY = emu.memType.snesMemory
local ADDRESS = 0x30 -- Of the command that runs, and Y counts from it.
local COLUMNS = 256
-- Longer than any marker takes to appear with its shadow.
local MOVING, WAIT = 260, 12
local COMMANDS = {
  [0x91CC15] = {"fadeInWorldMap", 0}, [0x91CC31] = {"fadeOutWorldMap", 0}, [0x91CC64] = {"scrollWorldMap", 4},
  [0x91CC80] = {"showMarker", 4}, [0x91CCAD] = {"hideMarker", 1}, [0x91CCC0] = {"loadMapPortrait", 3},
  [0x91CCD8] = {"fadeInMapPortrait", 3}, [0x91CCFD] = {"fadeOutMapPortrait", 1}, [0x91CD35] = {"narrate", 0},
  [0x91CD85] = {"clearNarration", 0}, [0x91CD91] = {"highlight", 1}, [0x91CDA3] = {"endHighlight", 0},
}
local WAITS = 4 -- Of the status of the text.
local STATUS, BRIGHTNESS, COUNTER, SCROLL = 0x1882, 0x70, 0xDB, 0x598
-- What moves on by itself. The original keeps which portrait it is here, for each of the things that go on.
local STEPS = {
  [0x8B8000] = "sprites", [0x8B902D] = "region", [0x8B90E9] = "region", [0x8B8B69] = "shadowIn", [0x8B8C04] = "shadowOut",
  [0x8B8C98] = "portraitIn", [0x8B8E2E] = "portraitOut",
}
local SLOT = 0xFF7

local list = assert(io.open(OUTPUT .. "frames.txt", "w"))
local lines = assert(io.open(OUTPUT .. "lines.bin", "wb"))
local began, ended, waited, done = nil, nil, 0, false
local commands, before = {}, {}
local moved, place = 0, nil

for address, command in pairs(COMMANDS) do
  emu.addMemoryCallback(function()
    local name, length = command[1], command[2]
    local start = emu.readWord(ADDRESS, MEMORY) + emu.read(ADDRESS + 2, MEMORY) * 0x10000 + emu.getState()["cpu.y"]
    local parts = {name}
    for i = 0, length - 1 do parts[#parts + 1] = emu.read(start + i, MEMORY) end
    commands[#commands + 1] = table.concat(parts, " ")
    began = began or frame
    moved = frame
    if name == "fadeOutWorldMap" then ended = frame end
  end, emu.callbackType.exec, address)
end

for address, name in pairs(STEPS) do
  emu.addMemoryCallback(function()
    if not began then return end
    local step = name .. " " .. emu.readWord(COUNTER, MEMORY)
    if name:find("portrait") then step = step .. " " .. emu.readWord(SLOT + emu.getState()["cpu.x"], MEMORY) end
    commands[#commands + 1] = step
  end, emu.callbackType.exec, address)
end

local function shoot(number)
  local pixels, size = emu.getScreenBuffer(), emu.getScreenSize()
  if size.width ~= COLUMNS then error("the picture has " .. size.width .. " columns") end
  local char = string.char
  for y = 0, size.height - 1 do
    local line = {}
    for x = 1, COLUMNS do
      local color = pixels[y * COLUMNS + x]
      local small = color >> 19 & 31 | (color >> 11 & 31) << 5 | (color >> 3 & 31) << 10
      line[x] = char(small & 0xFF, small >> 8)
    end
    line = table.concat(line)
    if line ~= before[y] then
      before[y] = line
      lines:write(string.pack("<I2I2", number, y), line)
    end
  end
end

onMapFrame(function()
  if done then return end
  if not began then
    local tick = frame % 40
    press({start = tick < 4, a = tick >= 20 and tick < 24})
    return
  end
  local status, brightness = emu.readWord(STATUS, MEMORY), emu.read(BRIGHTNESS, MEMORY)
  local now = string.format("%d|%d %d", brightness, emu.readWord(SCROLL, MEMORY), emu.readWord(SCROLL + 2, MEMORY))
  if now ~= place then place, moved = now, frame end
  local isShot = frame - moved < MOVING or frame % 8 == 0
  list:write(string.format("%d|%s|%d|%s|%s\n", frame - began, now, status, table.concat(commands, ";"), isShot and "shot" or ""))
  commands = {}
  if isShot then shoot(frame - began) end
  waited = status & WAITS ~= 0 and waited + 1 or 0
  press({a = waited > 0 and waited % (2 * WAIT) >= WAIT})
  if ended and frame > ended + 80 then
    done = true
    list:close()
    lines:close()
    finish()
  end
end)
