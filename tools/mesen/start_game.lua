-- Starts a new game and skips the opening, up to the prologue's first turn.
-- The script that follows uses:
--   OUTPUT            the folder for its files, which emulator.py sets
--   onMapFrame(f)     f runs after every frame, once the player can move
--   press(buttons)    what to hold from the next frame on, such as {left = true}
--   finish()          closes the emulator and tells emulator.py that all went well

local OPENING_FRAMES = 1560 -- Start and A in turns: a new game in the first slot.
local STORY_FRAMES = 2900   -- Start skips the story.
local MAP_FRAME = 3200      -- B closes whatever Start opened on the map.

local frame = 0
local held = {}
local mapFrame

function onMapFrame(f) mapFrame = f end

function press(buttons) held = buttons end

function finish()
  local file = io.open(OUTPUT .. "finished", "w")
  file:close()
  emu.stop(0)
end

emu.addEventCallback(function()
  frame = frame + 1
  if frame < MAP_FRAME then return end
  local ok, message = pcall(mapFrame)
  if ok then return end
  -- Mesen does not print a script's errors.
  local file = io.open(OUTPUT .. "error.txt", "w")
  file:write(message)
  file:close()
  emu.stop(1)
end, emu.eventType.endFrame)

emu.addEventCallback(function()
  local tick = frame % 40
  local early = tick < 4
  if frame < OPENING_FRAMES then
    emu.setInput({ start = early, a = tick >= 20 and tick < 24 }, 0)
  elseif frame < STORY_FRAMES then
    emu.setInput({ start = early }, 0)
  elseif frame < MAP_FRAME then
    emu.setInput({ b = early }, 0)
  else
    emu.setInput(held, 0)
  end
end, emu.eventType.inputPolled)
