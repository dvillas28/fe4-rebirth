-- Shows the first conversation of the opening in front of the backdrop number OUTPUT asks for.
MAP_FRAME = OPENING_FRAMES
STORY_FRAMES = OPENING_FRAMES

local BACKDROP = 0x08B6 -- Which backdrop the next conversation loads.
local wanted = io.open(OUTPUT .. "backdrop", "r")
local number = tonumber(wanted:read("a"))
wanted:close()

onMapFrame(function()
  -- The event has already chosen the throne room, and the map is still fading out.
  if frame > 1990 and frame < 2090 then emu.write(BACKDROP, number, emu.memType.snesWorkRam) end
  if frame >= 2200 and frame < 2230 then
    local file = io.open(OUTPUT .. number .. "-" .. frame .. ".png", "wb")
    file:write(emu.takeScreenshot())
    file:close()
  end
  press({a = frame % 20 < 4})
  if frame == 2230 then finish() end
end)
