import hashlib
import json
import os
import sys
import zipfile

pads, biz, out = sys.argv[1:4]
rom = open(os.environ.get("CONTRA_ROM", "rom/contra.nes"), "rb").read()
sha1 = hashlib.sha1(rom[16:]).hexdigest().upper()
a, b = [bytes.fromhex(x) for x in open(pads).read().split()[:2]]
note = "Default power-on RAM. Two players, 30-life code. Research file, not a submission."


def bk(p):
    return "".join(c if p >> i & 1 else "." for c, i in zip("UDLRSsBA", (4, 5, 6, 7, 3, 2, 1, 0)))


buttons = ["Up", "Down", "Left", "Right", "Start", "Select", "B", "A"]
keys = "".join("#" + "".join("P%d %s|" % (n, x) for x in buttons) for n in (1, 2))


def bk2(name, core, key, lines):
    sync = {"$type": "BizHawk.Emulation.Cores.Nintendo.NES.NES+NESSyncSettings, BizHawk.Emulation.Cores", "BoardProperties": {}, "RegionOverride": 0, "Controls": {"Famicom": False, "NesLeftPort": "ControllerNES", "NesRightPort": "ControllerNES", "FamicomExpPort": "UnpluggedFam"}, "VSDipswitches": {"Dip_Switch_%d" % i: False for i in range(1, 9)}, "InitialWRamStatePattern": []}
    head = ["MovieVersion BizHawk v2.0.0", "Author Cattn", "Core " + core, "Platform NES", "emuVersion Version 2.11.1", "OriginalEmuVersion Version 2.11.1", "GameName Contra (USA)", "SHA1 " + sha1, "BoardName UxROM", "rerecordCount 0"]
    with zipfile.ZipFile(name, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("BizState 1.0", "3\r\n")
        z.writestr("BizVersion.txt", "Version 2.11.1")
        z.writestr("Header.txt", "\r\n".join(head) + "\r\n")
        z.writestr("Comments.txt", note + "\r\n")
        z.writestr("Subtitles.txt", "\r\n")
        z.writestr("SyncSettings.json", json.dumps({"o": sync}))
        z.writestr("Input Log.txt", "[Input]\r\nLogKey:" + key + "\r\n" + "\r\n".join(lines) + "\r\n[/Input]\r\n")


tail = 600
sub = [x.strip() for x in open(biz) if x.startswith("|")]
bk2(out + "_subneshawk.bk2", "SubNESHawk", "#Reset Cycle|Power|Reset|" + keys, ["|    0,.." + x[3:] for x in sub] + ["|    0,..|........|........|"] * tail)
frames = list(zip(a, b)) + [(0, 0)] * tail
bk2(out + ".bk2", "NesHawk", "#Power|Reset|" + keys, ["|..|%s|%s|" % (bk(x), bk(y)) for x, y in frames])
print("frames", len(a), "records", len(sub))
