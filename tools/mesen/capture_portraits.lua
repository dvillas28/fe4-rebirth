-- Keep the two opening scenes instead of skipping them with Start.
MAP_FRAME = OPENING_FRAMES
STORY_FRAMES = OPENING_FRAMES
onMapFrame(function()
  if frame == 2250 or frame == 2400 or frame == 2550 then
    local file = io.open(OUTPUT .. frame .. ".png", "wb")
    file:write(emu.takeScreenshot())
    file:close()
  end
  press({a = frame % 20 < 4})
  if frame == 2550 then finish() end
end)
