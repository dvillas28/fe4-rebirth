-- Captures what the original shows around the narration of a new game. It runs without start_game.lua. OUTPUT .. "part" says what:
--   history  Start is pressed before the paper moves, and then every other button, one by one, until the narration starts
--   card     Start skips the history and the narration, and then every button is pressed while the card shows, one by one and several at once
-- Each capture is named after the frame of the emulator. times.txt has, for each frame, the step of the original, the brightness, how far
-- down the clouds, the paper and the text are, the song that is asked for, and how far across the clouds are. wave.txt has the rows of the texture of the card that the
-- console is told to show.
local memory = emu.memType.snesMemory
local STATE, STEP, BRIGHTNESS, SONG = 0x7E0302, 0x7E0304, 0x7E0070, 0x7E04BA
local CLOUDS, PAPER, TEXT, ACROSS = 0x7E0081, 0x7E0085, 0x7E0089, 0x7E007F
local WAVE = 0x7F828F
-- The state of the screen of saving, which also has these screens, and its steps.
local SAVING = 6
local HISTORY, SCROLL, HOLD, HISTORY_END, CARD, CARD_LAST = 0x1C, 0x20, 0x21, 0x2A, 0x24, 0x27
-- The history lasts for half a minute, so only some of its frames are kept: all of the first and the last ones, and one of each few.
local FIRST_FRAMES, EACH, LAST_LINE = 40, 7, 0x37F - 8
local file = assert(io.open(OUTPUT .. "part", "r"))
local part = file:read("a")
file:close()
local times = assert(io.open(OUTPUT .. "times.txt", "w"))

local function finish()
  times:close()
  io.open(OUTPUT .. "finished", "w"):close()
  emu.stop(0)
end

-- takeScreenshot() skips frames when the emulator goes fast, and this does not.
local function shoot(frame)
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
  local picture = assert(io.open(string.format("%s%s-%05d.ppm", OUTPUT, part, frame), "wb"))
  picture:write(string.format("P6 %d %d 255\n", size.width, size.height), table.concat(lines))
  picture:close()
end

local function saveWave()
  local wave = assert(io.open(OUTPUT .. "wave.txt", "w"))
  local place = WAVE
  while emu.read(place, memory) > 0 do
    wave:write(string.format("%d %d\n", emu.read(place, memory), emu.readWord(place + 1, memory)))
    place = place + 3
  end
  wave:close()
end

local BUTTONS = { "a", "b", "x", "y", "l", "r", "select", "up", "down", "left", "right" }
-- Each one for three frames, and three more without any. One more place is for Start.
local function oneByOne(number, withStart)
  if number % 6 >= 3 then return {} end
  local turn = number // 6 % (#BUTTONS + (withStart and 2 or 0)) + 1
  if turn == #BUTTONS + 1 then return { start = true } end
  -- Not all: with L, R and Select, Start turns the console off and on.
  if turn == #BUTTONS + 2 then return { start = true, a = true, b = true, x = true, y = true } end
  return { [BUTTONS[turn]] = true }
end

local frame, buttons = 0, {}
local since, began, after, pressed

local function step()
  frame = frame + 1
  local isSaving = emu.readWord(STATE, memory) == SAVING
  local now = isSaving and emu.readWord(STEP, memory) or -1
  times:write(string.format(
    "%d %d %d %d %d %d %d %d\n", frame, now, emu.read(BRIGHTNESS, memory), emu.readWord(CLOUDS, memory), emu.readWord(PAPER, memory),
    emu.readWord(TEXT, memory), emu.readWord(SONG, memory), emu.readWord(ACROSS, memory)))
  if not began then
    local tick = frame % 40
    buttons = { start = tick < 4, a = tick >= 20 and tick < 24 }
    began = now >= HISTORY and now <= HOLD
    return
  end
  if part == "history" then
    pressed = (pressed or 0) + 1
    if pressed < 12 then buttons = { start = pressed % 4 < 2 } else buttons = oneByOne(pressed) end
    if now == -1 then buttons = {} end
    if now == SCROLL and not since then since = frame end
    local paper = emu.readWord(PAPER, memory)
    if since and now ~= -1 and (frame < since + FIRST_FRAMES or frame % EACH == 0 or paper > LAST_LINE and frame % 2 == 0 or now == HISTORY_END) then
      shoot(frame)
    end
    -- The world map has started.
    if now == -1 and emu.read(BRIGHTNESS, memory) == 15 then finish() end
    return
  end
  if now >= CARD and now <= CARD_LAST then
    if not since then
      since = frame
      saveWave()
    end
    buttons = oneByOne(frame - since, true)
    shoot(frame)
  elseif since then
    -- The map of the chapter comes next. The last frames of the card take a moment to show.
    after = (after or 0) + 1
    if after <= 3 then shoot(frame) end
    if emu.read(BRIGHTNESS, memory) == 15 then finish() end
  else
    -- Start only works alone.
    buttons = { start = frame % 30 < 3 }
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
