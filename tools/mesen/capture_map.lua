-- Takes the camera over the whole map, and at each stop follows the animation for a whole cycle.
-- pictures.txt has a line for each picture: its file, the number of its stop, the camera's place
-- in pixels and the console's frame.

-- Close enough for the pictures to overlap.
local LEFTS = { 0, 192, 384, 576, 768 }
local TOPS = { 0, 144, 288 }
local STILL_FRAMES = 12  -- How long the camera must rest before the pictures.
local LOST_FRAMES = 1500 -- Any stop is closer than this.
local CYCLE = 33         -- Pictures of each stop: one more than the animation has.

-- The game changes half of the animated tiles when its counter is a multiple of 8 and the rest a frame
-- later, so in between the screen mixes two pictures. These are taken far from the change.
local COUNTER = 0x7E07E4
local TICKS = 8
local GOOD_TICK = 5

local stops = {}
for row, top in ipairs(TOPS) do
  for column = 1, #LEFTS do
    -- Every other row is seen backwards, to save the way back.
    stops[#stops + 1] = { left = LEFTS[row % 2 == 1 and column or #LEFTS + 1 - column], top = top }
  end
end

local list = io.open(OUTPUT .. "pictures.txt", "w")
local frames, count, stop, waited, still = 0, 0, 1, 0, 0
local lastLeft, lastTop
local way -- Which way the camera still has to go, on each axis.
local taken = 0 -- Pictures of this stop.

local function sign(number) return number > 0 and 1 or number < 0 and -1 or 0 end

local function camera()
  local state = emu.getState()
  local left, top = state["ppu.layers[0].hscroll"], state["ppu.layers[0].vscroll"]
  -- The screen shows from the line after the scroll, which goes around at 1024.
  return left, (top + 1) % 1024
end

local function save(left, top)
  count = count + 1
  local name = string.format("%04d.png", count)
  local file = io.open(OUTPUT .. name, "wb")
  file:write(emu.takeScreenshot())
  file:close()
  list:write(string.format("%s %d %d %d %d\n", name, stop, left, top, frames))
end

onMapFrame(function()
  frames = frames + 1
  local left, top = camera()
  still = left == lastLeft and top == lastTop and still + 1 or 0
  lastLeft, lastTop = left, top

  local target = stops[stop]
  if not way then
    way = { x = sign(target.left - left), y = sign(target.top - top) }
  end
  -- The camera does not stop right away, so going past the target is fine: each picture has its own place.
  if sign(target.left - left) ~= way.x then way.x = 0 end
  if sign(target.top - top) ~= way.y then way.y = 0 end

  waited = waited + 1
  if waited > LOST_FRAMES then
    error(string.format("The camera is at %d, %d and cannot get to %d, %d.", left, top, target.left, target.top))
  end
  if way.x ~= 0 or way.y ~= 0 then
    still = 0
    -- With Y the cursor goes faster. The camera moves when the cursor gets near the edge.
    press({ y = true, left = way.x < 0, right = way.x > 0, up = way.y < 0, down = way.y > 0 })
    return
  end

  press({})
  local tick = emu.readWord(COUNTER, emu.memType.snesMemory) % TICKS
  if still < STILL_FRAMES or tick ~= GOOD_TICK then return end
  save(left, top)
  taken, waited = taken + 1, 0
  if taken < CYCLE then return end
  stop, taken, way = stop + 1, 0, nil
  if stop > #stops then
    list:close()
    finish()
  end
end)
