-- Opens the sheet of units of the map. OUTPUT .. "sheets" has a line for each: its tile and whose portrait to load, or 0 for its own.
local memory, workRam = emu.memType.snesMemory, emu.memType.snesWorkRam
local function word(offset) return emu.readWord(0x7E0000 + offset, memory) end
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

-- Just before the sheet loads its portrait, it reads whose sheet it is from here.
local LOAD_PORTRAIT, CHARACTER = 0x89A138, 0x18195
local replacement, loaded = 0, 0
emu.addMemoryCallback(function()
  if replacement ~= 0 then emu.writeWord(CHARACTER, replacement, workRam) end
  loaded = emu.readWord(CHARACTER, workRam)
end, emu.callbackType.exec, LOAD_PORTRAIT)

local captures = coroutine.create(function()
  pause(60)
  local result = assert(io.open(OUTPUT .. "loaded", "w"))
  local number = 0
  for line in io.lines(OUTPUT .. "sheets") do
    local x, y, character = line:match("(%d+) (%d+) (%d+)")
    replacement, loaded = tonumber(character), 0
    move(tonumber(x), tonumber(y))
    tap("x", 90)
    assert(loaded ~= 0, "The sheet did not load a portrait for " .. line)
    result:write(loaded, "\n")
    local file = assert(io.open(OUTPUT .. number .. ".png", "wb"))
    file:write(emu.takeScreenshot())
    file:close()
    number = number + 1
    tap("b", 70)
  end
  result:close()
  finish()
end)
onMapFrame(function()
  local ok, message = coroutine.resume(captures)
  assert(ok, message)
end)
