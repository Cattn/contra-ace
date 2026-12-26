using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using BizHawk.Emulation.Common;
using BizHawk.Emulation.Cores.Nintendo.NES;
using BizHawk.Emulation.Cores.Nintendo.SubNESHawk;

class Files : ICoreFileProvider
{
    public string GetRetroSaveRAMDirectory(string c) { return "."; }
    public string GetRetroSystemPath(string c) { return "."; }
    public string GetUserPath(string s, bool t) { return "."; }
    public byte[] GetFirmware(FirmwareID id, string msg) { return null; }
    public byte[] GetFirmwareOrThrow(FirmwareID id, string msg) { throw new Exception("fw"); }
    public ValueTuple<byte[], GameInfo> GetFirmwareWithGameInfoOrThrow(FirmwareID id, string msg) { throw new Exception("fw"); }
}

class Pad : IController
{
    public HashSet<string> Down = new HashSet<string>();
    public ControllerDefinition Def;
    public ControllerDefinition Definition { get { return Def; } }
    public IReadOnlyCollection<ValueTuple<string, int>> GetHapticsSnapshot() { return new ValueTuple<string, int>[0]; }
    public bool IsPressed(string b) { return Down.Contains(b); }
    public int AxisValue(string n) { return 0; }
    public void SetHapticChannelStrength(string n, int s) { }
}

class Trace : ITraceSink
{
    public StreamWriter W;
    public void Put(TraceInfo i) { W.WriteLine(i.Disassembly + " | " + i.RegisterInfo); }
}

static class Program
{
    static readonly string[] Names = { "Up", "Down", "Left", "Right", "Start", "Select", "B", "A" };
    static readonly string ThirdParty = Environment.GetEnvironmentVariable("CONTRA_THIRD_PARTY") ?? "third_party";

    static string Opt(string[] a, string n, string d)
    {
        int i = Array.IndexOf(a, n);
        return i >= 0 ? a[i + 1] : d;
    }

    static int Main(string[] a)
    {
        string dll = ThirdParty + "/bizhawk/dll";
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string p = Path.GetFullPath(Path.Combine(dll, new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Environment.SetEnvironmentVariable("PATH", Path.GetFullPath(dll) + ";" + Environment.GetEnvironmentVariable("PATH"));
        return Run(a);
    }

    static string Entry(ZipArchive z, string name)
    {
        using (var r = new StreamReader(z.GetEntry(name).Open())) return r.ReadToEnd();
    }

    static void Shot(IVideoProvider v, string path)
    {
        int w = v.BufferWidth, h = v.BufferHeight;
        int[] b = v.GetVideoBuffer();
        using (var bmp = new System.Drawing.Bitmap(w, h))
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    bmp.SetPixel(x, y, System.Drawing.Color.FromArgb(255, System.Drawing.Color.FromArgb(b[y * w + x])));
            bmp.Save(path);
        }
    }

    static int Run(string[] a)
    {
        typeof(NES).Assembly.GetType("BizHawk.Emulation.Cores.Nintendo.NES.BootGodDb").GetMethod("Initialize").Invoke(null, new object[] { Path.GetFullPath(ThirdParty + "/bizhawk/gamedb") });
        Database.InitializeDatabase(Path.GetFullPath(ThirdParty + "/bizhawk/gamedb"), Path.GetFullPath("work"), true);
        byte[] rom = File.ReadAllBytes(Environment.GetEnvironmentVariable("CONTRA_ROM") ?? "rom/contra.nes");
        string outDir = Opt(a, "--out", "work/out");
        Directory.CreateDirectory(outDir);
        int extra = int.Parse(Opt(a, "--extra", "0"));
        int every = int.Parse(Opt(a, "--every", "0"));
        int trace = int.Parse(Opt(a, "--trace", "-1"));

        string log, core, pattern;
        using (var z = ZipFile.OpenRead(a[0]))
        {
            log = Entry(z, "Input Log.txt");
            core = Regex.Match(Entry(z, "Header.txt"), @"Core (\w+)").Groups[1].Value;
            pattern = Regex.Match(Entry(z, "SyncSettings.json"), "\"InitialWRamStatePattern\": *\\[([^\\]]*)\\]").Groups[1].Value;
        }
        string ram = Opt(a, "--ram", "");
        var bytes = new List<byte>();
        if (ram != "") for (int i = 0; i + 1 < ram.Length; i += 2) bytes.Add(byte.Parse(ram.Substring(i, 2), NumberStyles.HexNumber));
        else foreach (var x in pattern.Split(',')) if (x.Trim() != "") bytes.Add(byte.Parse(x.Trim()));

        var ss = new NES.NESSyncSettings();
        typeof(NES.NESSyncSettings).GetProperty("InitialWRamStatePattern", BindingFlags.Public | BindingFlags.Instance).SetValue(ss, bytes.ToArray(), null);
        ss.Controls.NesRightPort = "ControllerNES";
        var gi = new GameInfo();
        gi.Name = "contra";
        gi.System = "NES";
        gi.Hash = "";
        var comm = new CoreComm(delegate(string m) { }, delegate(string m, int? d) { }, new Files(), CoreComm.CorePreferencesFlags.None, null);
        IEmulator emu = core == "SubNESHawk" ? (IEmulator)new SubNESHawk(comm, gi, rom, new NES.NESSettings(), ss) : new NES(comm, gi, rom, new NES.NESSettings(), ss);
        var pad = new Pad();
        pad.Def = emu.ControllerDefinition;
        var vid = emu.ServiceProvider.GetService<IVideoProvider>();
        var mem = emu.ServiceProvider.GetService<IMemoryDomains>()["RAM"];
        var tr = emu.ServiceProvider.GetService<ITraceable>();
        var sink = new Trace();
        Console.WriteLine("core {0}, power-on memory {1}", core, bytes.Count == 0 ? "default" : BitConverter.ToString(bytes.ToArray()));

        int frame = 0;
        string was = "";
        var lines = new List<string>();
        foreach (var l in log.Split('\n')) if (l.StartsWith("|")) lines.Add(l.Trim());
        for (int li = 0; li < lines.Count || frame < extra; li++)
        {
            pad.Down.Clear();
            if (li < lines.Count)
            {
                var f = lines[li].Split('|');
                for (int p = 0; p < 2; p++)
                    for (int i = 0; i < 8; i++)
                        if (f[2 + p][i] != '.') pad.Down.Add("P" + (p + 1) + " " + Names[i]);
            }
            if (frame == trace && sink.W == null) sink.W = new StreamWriter(Path.Combine(outDir, "trace.txt"));
            tr.Sink = frame == trace ? sink : null;
            bool v = emu.FrameAdvance(pad, true, false);
            if (core == "SubNESHawk" && !v) continue;
            string now = string.Format("mode {0} stage {1} lives {2} {3}", mem.PeekByte(0x18), mem.PeekByte(0x30) + 1, mem.PeekByte(0x32), mem.PeekByte(0x33));
            if (now != was) Console.WriteLine("frame {0} {1}", frame, now);
            was = now;
            frame++;
            if (every > 0 && frame % every == 0) Shot(vid, Path.Combine(outDir, frame.ToString("D6") + ".png"));
        }
        if (sink.W != null) sink.W.Close();
        Console.WriteLine("stopped after {0} frames", frame);
        return 0;
    }
}
