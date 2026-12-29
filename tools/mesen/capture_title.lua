-- Captures the title screen, frame by frame. It runs without start_game.lua. OUTPUT .. "part" says what:
--   intro    the intro plays to its end, and then nobody presses anything until the demonstration starts
--   at-once  Start skips the intro, and later leaves the title
--   music    Start skips the intro, and the title stays until its song has gone twice over the part that repeats.
--            times.txt has the frame in which the song goes to each of its parts, and the address of what follows.
-- Each capture is named after what wTitleScreenFrame had. times.txt has the frame of the emulator
-- in which each one starts.
local memory = emu.memType.snesMemory
local PHASE, FRAME, STATE = 0x7FD000, 0x7FD001, 0x7E0302
local TITLE_STATE = 0x1B
-- From the last scene of the intro, and from the title at once.
local FIRST, LAST = 0x1719, 0x18B0
local LEAVE = 0x90
-- Where the driver of the sound keeps which part of the song comes next.
local PART = 0x24
local MUSIC_FRAMES = 7600
local file = assert(io.open(OUTPUT .. "part", "r"))
local part = file:read("a")
file:close()
local times = assert(io.open(OUTPUT .. "times.txt", "w"))

function finish()
  times:close()
  io.open(OUTPUT .. "finished", "w"):close()
  emu.stop(0)
end

-- takeScreenshot() skips frames when the emulator goes fast, and this does not.
local function shoot(name)
  local pixels, size = emu.getScreenBuffer(), emu.getScreenSize()
  local lines = {}
  for y = 0, size.height - 1 do
    local line = {}
    for x = 1, size.width do
      local color = pixels[y * size.width + x]
      line[x] = string.char(color >> 16 & 0xFF, color >> 8 & 0xFF, color & 0xFF)
    end
    lines[#lines + 1] = table.concat(line)
  end
  local picture = assert(io.open(OUTPUT .. name .. ".ppm", "wb"))
  picture:write(string.format("P6 %d %d 255\n", size.width, size.height), table.concat(lines))
  picture:close()
end

local frame, buttons = 0, {}
local last, song
local phase, left = nil, 0

local function step()
  frame = frame + 1
  local isTitle = emu.readWord(STATE, memory) == TITLE_STATE
  local now = isTitle and emu.read(PHASE, memory) or -1
  local title = emu.readWord(FRAME, memory)
  if now ~= phase then
    phase, last, left = now, nil, 0
  end
  if part == "music" then
    buttons = { start = now == 0 }
    if now == 1 and title == 0x100 then emu.writeWord(FRAME & 0x1FFFF, 0xFF, emu.memType.snesWorkRam) end
    local next = emu.readWord(PART, emu.memType.spcRam)
    if now == 1 and next ~= song then
      times:write(string.format("%d %X\n", frame, next))
      song = next
    end
    if frame == MUSIC_FRAMES then finish() end
    return
  end
  if isTitle and title ~= last then
    times:write(string.format("%d %d %d\n", frame, now, title))
    last = title
  end
  if part == "intro" then
    if now == 0 and title >= FIRST or now == 1 and (title <= LAST or title >= 0x1BF0 or title % 60 == 0) then shoot(string.format("intro-%04d", title)) end
    -- The demonstration has started.
    if frame > 7000 and now == -1 then finish() end
    return
  end
  -- Start is held while the intro starts.
  buttons = { start = now == 0 or now == 1 and title >= LEAVE }
  if now == 1 then shoot(string.format("title-%04d", title)) end
  if now == 2 then shoot(string.format("exit-%04d", title)) end
  if now == -1 and frame > 400 then
    left = left + 1
    if left == 40 then finish() end
  end
end

emu.addEventCallback(function()
  local ok, message = pcall(step)
  if ok then return end
  local problem = io.open(OUTPUT .. "error.txt", "w")
  problem:write(message)
  problem:close()
  emu.stop(1)
end, emu.eventType.endFrame)

emu.addEventCallback(function() emu.setInput(buttons, 0) end, emu.eventType.inputPolled)
