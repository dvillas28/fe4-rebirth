-- Request each script through wMusicID after starting a normal game.
-- The last three are those of the title, which start by themselves once they are loaded.
-- 0x43 does not set the echo and keeps that of the song before it, so it goes after one that a battle has.
local songs = {0x11, 0x43, 0x21, 0x1d, 0x20, 0x5e, 0x68, 0x6a, 0x6b, 0x6c, 0x73, 0x74, 0x76, 0x6d, 0x88, 0x72, 4, 1, 2, 3}
local registers = {12, 28, 44, 60, 13, 77, 125, 109, 108, 15, 31, 47, 63, 79, 95, 111, 127}
local file = io.open(OUTPUT .. "audio.txt", "w")
local frame = 0
onMapFrame(function()
  local id = songs[1 + frame // 240]
  if not id then
    file:close()
    finish()
    return
  end
  if frame % 240 == 0 and frame > 0 then
    emu.write(0x4ba, id, emu.memType.snesWorkRam)
  end
  if frame % 240 == 239 then
    file:write(string.format("%02X", id))
    for _, address in ipairs(registers) do
      file:write(string.format(" %02X", emu.read(address, emu.memType.spcDspRegisters)))
    end
    file:write("\n")
  end
  frame = frame + 1
end)
