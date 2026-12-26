local root = os.getenv("CONTRA_DIR")
local movie = root .. "/movie/" .. (os.getenv("CONTRA_MOVIE") or "stage1_ending_mesen.txt")
local path = root .. "/work"
local total = tonumber(os.getenv("CONTRA_FRAMES") or "11400")
local l = {}
for x in io.lines(movie) do l[#l + 1] = x end
local names = { "a", "b", "select", "start", "up", "down", "left", "right" }
local out = io.open(path .. "/mesen.txt", "w")
local cram = emu.memType.nesInternalRam
local function rd(a) return emu.read(a, cram) end
local function pad(s, i)
  local t = {}
  local h = s:sub(2 * i + 1, 2 * i + 2)
  local v = #h == 2 and tonumber(h, 16) or 0
  for k = 0, 7 do t[names[k + 1]] = (v >> k) & 1 == 1 end
  return t
end
local f = 0
local filled = false
emu.addMemoryCallback(function()
  if filled then return end
  filled = true
  for i = 0, 0x7FF do emu.write(i, i & 4 ~= 0 and 0xFF or 0, cram) end
end, emu.callbackType.exec, 0x8000, 0xFFFF)
emu.addEventCallback(function()
  emu.setInput(pad(l[1], f), 0)
  emu.setInput(pad(l[2], f), 0, 1)
end, emu.eventType.inputPolled)
emu.addMemoryCallback(function(a)
  out:write(string.format("frame %d runs $%04X %02X\n", f, a, rd(a & 0x7FF)))
end, emu.callbackType.exec, 0x0000, 0x1FFF)
local was = ""
emu.addEventCallback(function()
  local now = string.format("mode %d stage %d", rd(0x18), rd(0x30) + 1)
  if now ~= was then out:write(string.format("frame %d %s lives %d %d\n", f, now, rd(0x32), rd(0x33))) end
  was = now
  f = f + 1
  if f % 500 == 0 then
    local s = io.open(string.format("%s/mesen_%06d.png", path, f), "wb")
    s:write(emu.takeScreenshot())
    s:close()
  end
  if f >= total then out:close() emu.stop(0) end
end, emu.eventType.endFrame)
