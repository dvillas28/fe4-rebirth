-- Writes what the original does on the map of the continent before the prologue, and takes a picture of each portrait.
-- Start would skip the narration, so only A is pressed once it begins.
OPENING_FRAMES, STORY_FRAMES, MAP_FRAME = 1, 1, 1
local MEMORY = emu.memType.snesMemory
local ADDRESS = 0x30 -- Of the command that runs, and Y counts from it.
local FADE_FRAMES = 100
-- The routine of each command, and how many bytes follow it. The texts use the same ones as the events.
local COMMANDS = {
  [0x91CC15] = {"fadeInWorldMap", 0}, [0x91CC31] = {"fadeOutWorldMap", 0}, [0x91CC64] = {"scrollWorldMap", 4},
  [0x91CC80] = {"showMarker", 4}, [0x91CCAD] = {"hideMarker", 1}, [0x91CCC0] = {"loadMapPortrait", 3},
  [0x91CCD8] = {"fadeInMapPortrait", 3}, [0x91CCFD] = {"fadeOutMapPortrait", 1}, [0x91CD10] = {"moveMapPortrait", 3},
  [0x91CD35] = {"narrate", 3}, [0x91CD85] = {"clearNarration", 0}, [0x91CD91] = {"highlight", 1},
  [0x91CDA3] = {"endHighlight", 0},
}

local log = assert(io.open(OUTPUT .. "commands.txt", "w"))
local began, ended = false, nil
local count = 0
local pictures = {} -- By the frame in which to take them.

for address, command in pairs(COMMANDS) do
  emu.addMemoryCallback(function()
    local name, length = command[1], command[2]
    local start = emu.readWord(ADDRESS, MEMORY) + emu.read(ADDRESS + 2, MEMORY) * 0x10000 + emu.getState()["cpu.y"]
    local line = name
    for i = 0, length - 1 do line = line .. " " .. emu.read(start + i, MEMORY) end
    log:write(line .. "\n")
    began = true
    if name == "fadeInMapPortrait" then
      count = count + 1
      pictures[frame + FADE_FRAMES] = count
    elseif name == "fadeOutWorldMap" then
      ended = frame
    end
  end, emu.callbackType.exec, address)
end

onMapFrame(function()
  local tick = frame % 40
  if not began then
    press({start = tick < 4, a = tick >= 20 and tick < 24})
    return
  end
  -- A waits for the pictures, because the next line can take a portrait away.
  press({a = next(pictures) == nil and frame % 90 < 4})
  if pictures[frame] then
    local file = assert(io.open(OUTPUT .. "portrait" .. pictures[frame] .. ".png", "wb"))
    file:write(emu.takeScreenshot())
    file:close()
    pictures[frame] = nil
  end
  if ended and frame > ended + 10 then
    log:close()
    finish()
  end
end)
