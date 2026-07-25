// LandCexBridge - 32-bit bridge for LANDCex.dll (蓝电 .cex reader)
// Compile: csc -nologo -platform:x86 -out:LandCexBridge.exe LandCexBridge.cs
// All DLL exports use stdcall (verified by ret-N disassembly).
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class LandCex
{
    const string Dll = "LANDCex.dll";

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetDllVersion();

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CheckDllVersion(int version);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    public static extern IntPtr LoadData(string path, int mode);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    public static extern IntPtr RegularLoadData(string path, int mode, ushort flag, int extra);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    public static extern IntPtr ReverseLoadData(string path, int mode, int extra);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern void FreeData(IntPtr handle);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetRows(IntPtr handle, int kind);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern double GetDataAsDouble(IntPtr handle, int row, int columnId);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetData(StringBuilder buf, IntPtr handle, int row, int columnId);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ColumnID_to_Str(int columnId, StringBuilder buf);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetDescriptionOfColumn(int columnId, StringBuilder buf, int bufSize);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetUnitNameOfColumn(int columnId, int unknown, StringBuilder buf);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetFirstRecOfCycle(IntPtr handle, int cycle);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetLastRecOfCycle(IntPtr handle, int cycle);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetFirstStepOfCycle(IntPtr handle, int cycle);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetLastStepOfCycle(IntPtr handle, int cycle);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetFirstRecOfStep(IntPtr handle, int step);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
    public static extern int GetLastRecOfStep(IntPtr handle, int step);

    [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Ansi)]
    public static extern ushort Str_to_ColumnID(string name);
}

internal static class Program
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length == 0)
        {
            Console.WriteLine("usage: LandCexBridge version | probe <file> | cols <start> <end> | rowskinds <file> | sample <file> <row>");
            return 2;
        }
        try
        {
            switch (args[0])
            {
                case "version": return CmdVersion();
                case "probe": return CmdProbe(args[1]);
                case "cols": return CmdCols(int.Parse(args[1]), int.Parse(args[2]), args.Length > 3 ? args[3] : null);
                case "rowskinds": return CmdRowsKinds(args[1]);
                case "sample": return CmdSample(args[1], int.Parse(args[2]));
                case "name2id": return CmdName2Id();
                case "try": return CmdTry(args[1]);
                case "dump": return CmdDump(args[1], args[2], args[3], args.Length > 4 ? args[4] : null);
                default:
                    Console.Error.WriteLine("unknown command: " + args[0]);
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("BRIDGE_ERROR: " + ex.GetType().Name + ": " + ex.Message);
            return 1;
        }
    }

    static int CmdVersion()
    {
        int v = LandCex.GetDllVersion();
        Console.WriteLine("GetDllVersion=0x{0:X} check={1}", v, LandCex.CheckDllVersion(v));
        return 0;
    }

    static IntPtr Load(string path)
    {
        IntPtr h = LandCex.LoadData(path, 0);
        if (h == IntPtr.Zero) throw new InvalidOperationException("LoadData returned NULL");
        return h;
    }

    static int CmdProbe(string path)
    {
        IntPtr h = Load(path);
        try
        {
            for (int cyc = 1; cyc <= 3; cyc++)
            {
                Console.WriteLine("cycle {0}: recs {1}..{2}  steps {3}..{4}", cyc,
                    LandCex.GetFirstRecOfCycle(h, cyc), LandCex.GetLastRecOfCycle(h, cyc),
                    LandCex.GetFirstStepOfCycle(h, cyc), LandCex.GetLastStepOfCycle(h, cyc));
            }
        }
        finally { LandCex.FreeData(h); }
        return 0;
    }

    static int CmdCols(int start, int end, string file)
    {
        IntPtr h = IntPtr.Zero;
        if (file != null) h = Load(file);
        try
        {
            var sb = new StringBuilder(512);
            var desc = new StringBuilder(512);
            for (int col = start; col <= end; col++)
            {
                sb.Length = 0;
                bool ok = false;
                try { ok = LandCex.ColumnID_to_Str(col, sb); } catch { }
                if (!ok || sb.Length == 0) continue;
                string d = "";
                try { desc.Length = 0; if (LandCex.GetDescriptionOfColumn(col, desc, desc.Capacity)) d = desc.ToString(); } catch { }
                Console.WriteLine("col {0}: {1}  | {2}", col, sb, d);
            }
        }
        finally { if (h != IntPtr.Zero) LandCex.FreeData(h); }
        return 0;
    }

    static int CmdRowsKinds(string path)
    {
        IntPtr h = Load(path);
        try
        {
            for (int kind = -5; kind <= 30; kind++)
            {
                int r;
                try { r = LandCex.GetRows(h, kind); } catch { continue; }
                if (r >= 0) Console.WriteLine("GetRows(h,{0})={1}", kind, r);
            }
        }
        finally { LandCex.FreeData(h); }
        return 0;
    }

    // Column maps extracted from LANDCex.dll internal tables (RVA 0xfc8d0/0xfcaf0/0xfcd10).
    static readonly int[] RecCols = { 0x4001, 0x4002, 0x4003, 0x4004, 0x4005, 0x4006, 0x4007, 0x4008, 0x4009, 0x400A, 0x400B, 0x400C, 0x400D, 0x400F, 0x4010, 0x4011, 0x4012 };
    static readonly string[] RecNames = { "Index", "TestTime_s", "StepTime_s", "Current", "Capacity", "SpeCap", "SocDod", "Voltage_V", "Energy", "SpeEnergy", "SysTime", "AuxTemp", "AuxVolt", "SysTimeAsLong", "IncubatorTemp", "Power", "SysTimeAsDouble" };
    static readonly int[] StepCols = { 0x2001, 0x2002, 0x2003, 0x2004, 0x2005, 0x2006, 0x2007, 0x2008, 0x2009, 0x200A, 0x200B, 0x200C, 0x200D, 0x200E, 0x200F, 0x2010, 0x2011, 0x2012 };
    static readonly string[] StepNames = { "Index", "Mode", "Period_s", "Capacity", "SpeCap", "Energy", "Capacitance", "SpeEnergy", "MedVolt_V", "StartVolt_V", "EndVolt_V", "ModeAsStr", "DCIR", "StartTime_s", "StartCurr", "EndCurr", "MainPara1", "MainPara2" };
    static readonly int[] CycleCols = { 0x1000, 0x1001, 0x1002, 0x1003, 0x1004, 0x1005, 0x1006, 0x1007, 0x1008, 0x1009, 0x100A, 0x100B, 0x100C, 0x100D, 0x100E, 0x100F, 0x1010, 0x1011, 0x1012, 0x1013, 0x1014, 0x1015, 0x1016, 0x1017, 0x1018, 0x1019, 0x101A, 0x101B };
    static readonly string[] CycleNames = { "Index", "CapC", "CapD", "SpeCapC", "SpeCapD", "Effi_pct", "EnergyC", "EnergyD", "MedVoltD_V", "CCCCap", "CCCPerc", "PlatCapD", "PlatSpeCapD", "PlatPercD", "PlatTimeD", "CaptnC", "CaptnD", "Resistance", "Resistance2", "SpeEnergyC", "SpeEnergyD", "EndVoltD_V", "RetentionD", "AveDCIR_C", "AveDCIR_D", "MedVoltC_V", "PeriodC_s", "PeriodD_s" };
    static readonly string[] RecNamesCn = { "序号", "测试时间", "工步时间", "电流", "容量", "比容量", "SOC/DOD", "电压", "能量", "比能量", "系统时间", "辅助温度", "辅助电压", "系统时间戳", "恒温箱温度", "功率", "系统时间戳" };
    static readonly string[] StepNamesCn = { "序号", "模式", "工步时长", "容量", "比容量", "能量", "电容", "比能量", "中值电压", "起始电压", "截止电压", "工步名称", "直流内阻", "开始时间", "起始电流", "结束电流", "主参数1", "主参数2" };
    static readonly string[] CycleNamesCn = { "循环序号", "充电容量", "放电容量", "充电比容量", "放电比容量", "库伦效率", "充电能量", "放电能量", "放电中值电压", "恒流充电容量", "恒流充电占比", "平台容量", "平台比容量", "平台占比", "平台时间", "电容C", "电容D", "内阻", "内阻2", "充电比能量", "放电比能量", "放电截止电压", "容量保持率", "充电平均直流内阻", "放电平均直流内阻", "充电中值电压", "充电时长", "放电时长" };

    static int CmdDump(string path, string outCsv, string level, string colSpec)
    {
        int[] cols; string[] names; string[] namesCn; int rowsCol;
        switch (level.ToLowerInvariant())
        {
            case "rec": cols = RecCols; names = RecNames; namesCn = RecNamesCn; rowsCol = 0x4000; break;
            case "step": cols = StepCols; names = StepNames; namesCn = StepNamesCn; rowsCol = 0x2000; break;
            case "cycle": cols = CycleCols; names = CycleNames; namesCn = CycleNamesCn; rowsCol = 0x1000; break;
            default: Console.Error.WriteLine("level must be rec|step|cycle"); return 2;
        }
        if (colSpec != null)
        {
            // debug: explicit hex column ids, e.g. "4008,4004"
            var parts = colSpec.Split(',');
            cols = new int[parts.Length];
            names = new string[parts.Length];
            namesCn = new string[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                cols[i] = int.Parse(parts[i].Trim(), System.Globalization.NumberStyles.HexNumber);
                names[i] = "c" + parts[i].Trim();
                namesCn[i] = names[i];
            }
        }
        IntPtr h = Load(path);
        try
        {
            int rows = LandCex.GetRows(h, rowsCol);
            if (rows < 0) throw new InvalidOperationException("GetRows failed");
            Console.Error.WriteLine("rows={0} starting dump...", rows);
            using (var w = new StreamWriter(outCsv, false, new UTF8Encoding(true)))
            {
                // bilingual header: English(中文)；BOM 让 Excel 正确识别 UTF-8 中文
                var header = new string[names.Length];
                for (int i = 0; i < names.Length; i++) header[i] = names[i] + "(" + namesCn[i] + ")";
                w.WriteLine(string.Join(",", header));
                var sb = new StringBuilder(256);
                var line = new StringBuilder(4096);
                // Probe each column on row 0: columns that fault inside the DLL are disabled for the whole dump
                bool[] disabled = new bool[cols.Length];
                if (rows > 0)
                {
                    for (int c = 0; c < cols.Length; c++)
                    {
                        try
                        {
                            if (names[c] == "ModeAsStr") { sb.Length = 0; LandCex.GetData(sb, h, cols[c], 0); }
                            else LandCex.GetDataAsDouble(h, cols[c], 0);
                        }
                        catch (Exception ex)
                        {
                            disabled[c] = true;
                            Console.Error.WriteLine("col 0x{0:X} ({1}) disabled: {2}", cols[c], names[c], ex.GetType().Name);
                        }
                    }
                }
                for (int r = 0; r < rows; r++)
                {
                    if (r % 20000 == 0) Console.Error.WriteLine("row {0}/{1}", r, rows);
                    line.Length = 0;
                    for (int c = 0; c < cols.Length; c++)
                    {
                        if (c > 0) line.Append(',');
                        if (disabled[c]) continue;
                        string name = names[c];
                        try
                        {
                            if (name == "ModeAsStr")
                            {
                                sb.Length = 0;
                                if (LandCex.GetData(sb, h, cols[c], r) && sb.Length > 0)
                                    line.Append(sb.ToString().Replace(',', ';'));
                            }
                            else
                            {
                                double v = LandCex.GetDataAsDouble(h, cols[c], r);
                                if (v != -999999.0) // LAND invalid-data sentinel -> empty cell
                                    line.Append(v.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                            }
                        }
                        catch (Exception ex)
                        {
                            disabled[c] = true;
                            Console.Error.WriteLine("col 0x{0:X} disabled at row {1}: {2}", cols[c], r, ex.GetType().Name);
                        }
                    }
                    w.WriteLine(line.ToString());
                }
            }
            Console.WriteLine("rows={0} cols={1} out={2}", rows, cols.Length, outCsv);
        }
        finally { LandCex.FreeData(h); }
        return 0;
    }

    static int CmdName2Id()
    {
        string[] names = {
            "@Rec.TestTime","@Rec.StepTime","@Rec.Current","@Rec.Capacity","@Rec.SpeCap",
            "@Rec.SocDod","@Rec.Voltage","@Rec.Energy","@Rec.SpeEnergy","@Rec.Power",
            "@Rec.dQdV","@Rec.SysTime","@Rec.AuxTemp","@Rec.AuxVolt","@Rec.IncubatorTemp",
            "@Rec.SysTimeAsLong","@Rec.SysTimeAsDouble",
            "Step.Index","Step.Mode","Step.Period","Step.Capacity","Step.StartVolt","Step.EndVolt",
            "Cycle.Index","Cycle.CapC","Cycle.CapD","Cycle.Effi"
        };
        foreach (var n in names)
        {
            ushort id = 0;
            try { id = LandCex.Str_to_ColumnID(n); } catch (Exception e) { Console.WriteLine("{0} ERR {1}", n, e.Message); continue; }
            Console.WriteLine("{0} -> {1}", n, id);
        }
        return 0;
    }

    static int CmdTry(string path)
    {
        // Read the handle-cookie global from the loaded DLL: VA 0x10118590 => RVA 0x118590
        IntPtr modBase = GetModuleHandle("LANDCex.dll");
        if (modBase == IntPtr.Zero) { IntPtr z = LandCex.LoadData(path, 0); if (z != IntPtr.Zero) LandCex.FreeData(z); modBase = GetModuleHandle("LANDCex.dll"); }
        int magic = Marshal.ReadInt32(modBase, 0x118590);
        Console.WriteLine("dllbase=0x{0:X} magic=0x{1:X}", modBase.ToInt64(), magic);

        int[] modes = { 0, 1, 2, 3, 0x80, 0x100, 0x180, 0x200, 0x400, 0x800, 0x1000, 0xFFFF };
        foreach (int mode in modes)
        {
            IntPtr h = IntPtr.Zero;
            try { h = LandCex.LoadData(path, mode); } catch { }
            if (h == IntPtr.Zero) { Console.WriteLine("mode 0x{0:X}: NULL", mode); continue; }
            try
            {
                int ctx = h.ToInt32() ^ magic;
                int c324 = Marshal.ReadInt32(new IntPtr(ctx + 0x324));
                int c328 = Marshal.ReadInt32(new IntPtr(ctx + 0x328));
                int c32c = Marshal.ReadInt32(new IntPtr(ctx + 0x32c));
                Console.WriteLine("mode 0x{0:X}: ctx=0x{1:X} [+324]={2} [+328]={3} [+32c]={4}",
                    mode, ctx, c324, c328, c32c);
                int rows = c32c > 0 ? c32c : (c328 > 0 ? c328 : c324);
                if (rows > 0 && rows < 10000000)
                {
                    foreach (int row in new[] { 0, rows / 2, rows - 1 })
                    {
                        var parts = new System.Collections.Generic.List<string>();
                        for (int col = 0; col < 25; col++)
                        {
                            double v;
                            try { v = LandCex.GetDataAsDouble(h, col, row); } catch { continue; }
                            if (v != 0.0 && v != -999999) parts.Add(string.Format("c{0}={1:G6}", col, v));
                        }
                        if (parts.Count > 0) Console.WriteLine("   row {0}: {1}", row, string.Join(" ", parts));
                    }
                }
            }
            finally { try { LandCex.FreeData(h); } catch { } }
        }
        return 0;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
    static extern IntPtr GetModuleHandle(string name);

    static int SafeInt(System.Func<int> f)
    {
        try { return f(); } catch { return -1; }
    }

    static int CmdSample(string path, int row)
    {
        IntPtr h = Load(path);
        try
        {
            // proper column IDs: Rec=0x4000.., Step=0x2000.., Cycle=0x1000..
            Console.WriteLine("GetRows: Rec(0x4000)={0} Step(0x2000)={1} Cycle(0x1000)={2}",
                LandCex.GetRows(h, 0x4000), LandCex.GetRows(h, 0x2000), LandCex.GetRows(h, 0x1000));
            string[] recNames = { "Index","TestTime","StepTime","Current","Capacity","SpeCap","SocDod",
                                  "Voltage","Energy","SpeEnergy","Power","","dQdV","SysTime","AuxTemp","AuxVolt",
                                  "IncubatorTemp","SysTimeAsLong","SysTimeAsDouble" };
            foreach (int r in new[] { 0, 1, row })
            {
                var parts = new System.Collections.Generic.List<string>();
                for (int i = 0; i < 19; i++)
                {
                    int col = 0x4000 + i;
                    double v;
                    try { v = LandCex.GetDataAsDouble(h, col, r); } catch { continue; }
                    if (v != 0.0 && v != -999999) parts.Add(string.Format("{0}={1:G6}", recNames[i], v));
                }
                Console.WriteLine("row {0}: {1}", r, string.Join(" ", parts));
            }
            // step-level sample
            for (int s = 0; s < 3; s++)
            {
                var parts = new System.Collections.Generic.List<string>();
                for (int i = 0; i < 19; i++)
                {
                    int col = 0x2000 + i;
                    double v;
                    try { v = LandCex.GetDataAsDouble(h, col, s); } catch { continue; }
                    if (v != 0.0 && v != -999999) parts.Add(string.Format("s{0}={1:G6}", col - 0x2000, v));
                }
                Console.WriteLine("step {0}: {1}", s, string.Join(" ", parts));
            }
            // cycle-level sample
            for (int c = 0; c < 3; c++)
            {
                var parts = new System.Collections.Generic.List<string>();
                for (int i = 0; i < 28; i++)
                {
                    int col = 0x1000 + i;
                    double v;
                    try { v = LandCex.GetDataAsDouble(h, col, c); } catch { continue; }
                    if (v != 0.0 && v != -999999) parts.Add(string.Format("c{0}={1:G6}", col - 0x1000, v));
                }
                Console.WriteLine("cycle {0}: {1}", c, string.Join(" ", parts));
            }
        }
        finally { LandCex.FreeData(h); }
        return 0;
    }
}
