-- Japanese 1.0. Addresses from include/wram/{LowRAM,Bank7E}.h and layouts
-- from Characters.h, Items.h and Deployment.h in the disassembly.
local memory = emu.memType.snesMemory
local function word(offset) return emu.readWord(0x7E0000 + offset, memory) end
local function byte(offset) return emu.read(0x7E0000 + offset, memory) end
local function pointer(offset) return word(offset) + 65536 * byte(offset + 2) end
local function turn() return word(0xD8F) end
local function army() return word(0xD91) end

local names = {}
-- rlDeleteUnit can release a pointer and a reinforcement of the same type
-- can reuse it before the next player order. Forget the selected unit then.
emu.addMemoryCallback(function()
  names[word(0x56F)] = nil
end, emu.callbackType.exec, 0x8483B8)
local log = assert(io.open(OUTPUT .. "original.txt", "w"))
local step = 0
local won = false
local current = "start"
local function record()
  local function write(unit, field, value)
    log:write(step, " ", unit, " ", field, " ", value, "\n")
  end
  write("game", "turn", turn())
  write("game", "army", army())
  write("game", "won", won and 1 or 0)
  for id = 0, 2 do write("game", "owner-" .. id, byte(0x4E45 + id) & 7) end
  write("game", "position", word(0x4A2))
  for i = 0, 54 do write("game", "rng-" .. i, byte(0x46B + i)) end

  local alive = {}
  local function observe(unit, slot, x, y)
    local kind = byte(unit)
    local enemy = kind == 3
    local fixed = kind == 2 or enemy
    local id = emu.readWord(pointer(unit + (enemy and 10 or 7)), memory)
    -- Keep the first tile to distinguish multiple copies of a generic enemy.
    local previous = names[unit]
    local name = previous and previous.id == id and previous.name or string.format("%d@%d,%d", id, x, y)
    alive[unit] = {id = id, name = name}
    if slot then
      write(name, "x", x)
      write(name, "y", y)
      write(name, "army", word(0x477B + slot))
    else
      write(name, "castle", byte(word(unit + 1) + 5))
      write(name, "army", byte(word(unit + 1) + 6))
    end
    write(name, "hp", byte(word(unit + 1) + 13))
    write(name, "exp", fixed and 0 or byte(word(unit + 4) + 13))
    if not enemy then
      -- Type 2 has immutable stats in ROM. Its constant data starts at +13.
      local stats = fixed and pointer(unit + 7) - 12 or pointer(unit + 4)
      local fields = {"max-hp", "strength", "magic", "skill", "speed", "defense", "resistance", "luck"}
      for index, field in ipairs(fields) do write(name, field, emu.read(stats + index - 1, memory)) end
      write(name, "level", emu.read(stats + 9, memory))
      write(name, "gold", fixed and byte(word(unit + 1) + 14) * 100 or emu.readWord(stats + 11, memory))
    end
    local inventory = word(unit + 13)
    write(name, "equipped", byte(inventory))
    for index = 0, byte(inventory + 1) - 1 do
      local item = byte(inventory + 5 + index)
      -- rsGetRAMStructOffset uses one-based indices. The four-byte header
      -- starts at 3D87. Durability is byte 1 of each six-byte entry.
      write(name, "item-" .. index, fixed and item or byte(0x3D8B + 6 * (item - 1)))
      write(name, "uses-" .. index, fixed and -1 or byte(0x3D8C + 6 * (item - 1)))
    end
  end
  for slot = 0, 142, 2 do
    -- rlDeleteUnit clears the pointer at once, but the state only after the event.
    if word(0x438B + slot) & 0x80 ~= 0 and word(0x46EB + slot) ~= 0 then
      observe(word(0x46EB + slot), slot, word(0x441B + slot), word(0x44AB + slot))
    end
  end
  for unit in pairs(names) do
    if not alive[unit] and byte(unit) < 2 and word(word(unit + 1)) & 0x8200 == 0 then
      observe(unit)
    end
  end
  names = alive
  log:flush()
end

-- rlSaveChapterTurncount is the last thing that the chapter does. It is only
-- called when the player wins, after the gold for the castles and before the
-- turn is erased and the original asks to save.
emu.addMemoryCallback(function()
  won = true
  record()
end, emu.callbackType.exec, 0x81B2AA)

local function ready()
  return army() == 0 and word(0x302) == 0x12 and word(0x304) == 7
      and word(0x171A) == 0 and word(0x522) == 0
end

local replay = coroutine.create(function()
  local function pause(frames)
    for i = 1, frames do coroutine.yield() end
  end
  local function tap(button, frames)
    press({[button] = true})
    pause(4)
    press({})
    pause((frames or 30) - 4)
  end
  local function cursor()
    return (word(0x768) + word(0x598)) // 16, (word(0x76a) + word(0x59a)) // 16
  end
  local function move(tx, ty)
    for attempt = 1, 110 do
      local x, y = cursor()
      if x == tx and y == ty then return end
      if x ~= tx then
        tap(tx > x and "right" or "left", 20)
      else
        tap(ty > y and "down" or "up", 20)
      end
    end
    local x, y = cursor()
    error(string.format("Cursor at %d,%d instead of %d,%d", x, y, tx, ty))
  end
  local function unitAt(x, y)
    for slot = 0, 142, 2 do
      if word(0x438B + slot) & 0x80 ~= 0 and word(0x441B + slot) == x and word(0x44AB + slot) == y then
        return word(0x46EB + slot)
      end
    end
  end
  -- The menu of a unit has built these lists: how many inventory slots there are, and the slots, from 1.
  local attackSlots, assaultSlots, equipSlots = 0x2000, 0x2010, 0x2020
  local function rowOf(list, slot)
    for row = 0, byte(list) - 1 do
      if byte(list + 1 + row) == slot + 1 then return row end
    end
    error(string.format("The menu does not offer the weapon in slot %d", slot))
  end
  -- Only the animation comes after it, and going back into the castle for who guards it. The menu goes around.
  local function equip(slot, isGuarding)
    assert(byte(equipSlots) > 1, "The unit has no other weapon to equip")
    for i = 1, isGuarding and 3 or 2 do tap("up") end
    tap("a", 90)
    for i = 1, rowOf(equipSlots, slot) do tap("down") end
    tap("a", 120)
    assert(word(0x57E) == slot + 1, string.format("Slot %d chosen instead of %d", word(0x57E) - 1, slot))
    assert(word(0x522) ~= 0, "The menu did not open again")
  end
  local pending
  record()
  pause(20)
  for line in io.lines(OUTPUT .. "orders.txt") do
    step = step + 1
    current = line
    local before = turn()
    if line == "store 2 0" then
      move(60, 12)
      tap("a", 200)
      for i, key in ipairs({"down","a","a","right","right","a","a","a","a","b","b","b","b","b","b"}) do tap(key, 120) end
      assert(ready(), "Return to map after storage")
    elseif line == "end" then
      -- The map menu only opens on a tile without units.
      local row = 13
      while unitAt(62, row) do row = row - 1 end
      move(62, row)
      tap("a", 60)
      tap("up", 40)
      tap("a", 60)
      for i = 1, 300 do
        if ready() and turn() == before + 1 then break end
        tap("start", 20)
        tap(army() == 0 and "b" or "a", 20)
      end
      assert(turn() == before + 1, "Turn did not advance")
      pause(180)
    else
      local action, sx, sy, tx, ty = line:match("^(%a+) (%d+) (%d+) (%d+) (%d+)")
      assert(sx, "Unsupported order")
      if action == "equip" then
        -- It ends by undoing the move, so the record tells whether the weapon stays.
        assert(not pending or pending == sx .. "," .. sy, "Expected an order from " .. (pending or ""))
        if not pending then
          move(tonumber(sx), tonumber(sy))
          tap("a", 120)
        end
        -- Who guards a castle gets the menu at once.
        local isGuarding = word(0x522) ~= 0
        if not isGuarding then
          move(tonumber(tx), tonumber(ty))
          tap("a", 250)
        end
        equip(tonumber(line:match("(%d)$")), isGuarding)
        tap("b", 200)
        assert(word(0x522) == 0, "The menu did not close")
      elseif pending then
        assert(action == "wait" and pending == sx .. "," .. sy, "Expected wait from " .. pending)
        -- lMapMenuListHead is empty while the original waits for the second move.
        if word(0x522) == 0 then
          move(tonumber(tx), tonumber(ty))
          tap("a", sx == tx and sy == ty and 90 or 250)
        else
          assert(sx == tx and sy == ty, "No movement left at " .. pending)
        end
        -- Talk can precede Wait. The optional row is zero-based.
        if line:match("^wait %d+ %d+ %d+ %d+ 1$") then tap("down") end
        tap("a", 120)
        pending = nil
      else
        move(tonumber(sx), tonumber(sy))
        tap("a", 70)
        if action == "sortie" then tap("a", 200) end
        move(tonumber(tx), tonumber(ty))
        tap("a", 250)
        if action == "guard" then
          -- Going in comes first, and it guards when it waits in its place.
          tap("down")
          tap("a", 250)
          equip(tonumber(line:match("(%d)$")), false)
          tap("a", 120)
        elseif action == "enter" then
          tap("a", 300)
        elseif action == "visit" or action == "seize" or action == "talk" then
          if action == "seize" then
            -- The attack and the assault come first, if there is anyone to attack.
            for _, list in ipairs({attackSlots, assaultSlots}) do
              if byte(list) ~= 0 then tap("down") end
            end
          end
          tap("a", 100)
          if action == "talk" then tap("a", 70) end
          for i = 1, 400 do
            if won or ready() then break end
            tap("start", 40)
          end
        elseif action == "heal" or action == "attack" or action == "assault" then
          -- The weapon or staff, and then the target. wSelectedInventorySlot counts from 1.
          local slot, targetX, targetY = line:match(" (%d) (%d+) (%d+)$")
          tap("a", action == "heal" and 80 or 65)
          if action ~= "heal" then
            for i = 1, rowOf(action == "attack" and attackSlots or assaultSlots, tonumber(slot)) do tap("down") end
          end
          tap("a", action == "heal" and 80 or 65)
          assert(action == "heal" or word(0x57E) == slot + 1,
              string.format("Slot %d chosen instead of %d", word(0x57E) - 1, slot))
          local cx, cy = cursor()
          for i = 1, 12 do
            if cx == tonumber(targetX) and cy == tonumber(targetY) then break end
            tap("right")
            cx, cy = cursor()
          end
          assert(cx == tonumber(targetX) and cy == tonumber(targetY),
              string.format("Target at %d,%d. Check the target tile", cx, cy))
          tap("a", action == "heal" and 80 or 65)
          if action == "assault" then
            pause(210)
            tap("start", 120)
            tap("a", 80)
            pause(1800)
          else
            pause(action == "heal" and 1200 or 1700)
          end
          pending = tx .. "," .. ty
        else
          tap("a", 120)
        end
      end
    end
    -- The victory was recorded when it happened.
    if won then break end
    pause(50)
    assert(pending or ready(), "The map did not come back. Check the menu")
    record()
  end
  log:close()
  finish()
end)

onMapFrame(function()
  local ok, message = coroutine.resume(replay)
  assert(ok, string.format("Order %d, '%s', cannot be played in Mesen. %s", step, current, message))
end)
