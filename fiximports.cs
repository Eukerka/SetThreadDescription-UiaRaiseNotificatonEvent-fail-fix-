using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;

static class Program
{
    static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "SetThreadDescription", "GetLastError" },
        { "GetThreadDescription", "GetLastError" },
        { "UiaRaiseNotificationEvent", "UiaClientsAreListening" },
    };

    static int Main()
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }

        if (!IsAdmin())
        {
            Banner();
            Warn("Нужны права администратора (Program Files / запись в DLL).");
            Info("Запрашиваю UAC...");
            if (!RelaunchAsAdmin())
            {
                Fail("Не удалось получить права админа. Запусти от имени администратора.");
                Pause();
                return 1;
            }
            return 0;
        }

        Banner();

        string selfPath = Path.GetFullPath(System.Reflection.Assembly.GetExecutingAssembly().Location);
        string root = Path.GetDirectoryName(selfPath);
        var targets = new List<string>();
        CollectPeFiles(root, selfPath, targets);

        Key("Папка игры", root);
        Key("Права", "Администратор");
        Console.WriteLine();

        if (targets.Count == 0)
        {
            Fail("DLL/EXE не найдены.");
            Pause();
            return 1;
        }

        Info("Сканирую " + targets.Count + " файл(ов)...");
        Console.WriteLine();

        var found = new List<Change>();
        var replaced = new List<Change>();
        int errors = 0;

        foreach (string path in targets)
        {
            try
            {
                List<Change> hits;
                bool wrote = ProcessFile(path, out hits);
                foreach (Change c in hits)
                {
                    found.Add(c);
                    if (wrote) replaced.Add(c);
                }

                if (hits.Count > 0)
                {
                    ColorWrite(ConsoleColor.Cyan, "  [" + Path.GetFileName(path) + "] ");
                    Console.WriteLine(RelPath(root, path));
                    foreach (Change c in hits)
                    {
                        Console.Write("      ");
                        ColorWrite(ConsoleColor.Yellow, c.OldName);
                        ColorWrite(ConsoleColor.DarkGray, "  ->  ");
                        ColorWrite(ConsoleColor.Green, c.NewName);
                        ColorWrite(ConsoleColor.DarkGray, "  (" + c.Dll + ")");
                        Console.WriteLine();
                    }
                }
            }
            catch (Exception ex)
            {
                errors++;
                ColorWrite(ConsoleColor.Red, "  FAIL ");
                Console.WriteLine(RelPath(root, path) + " — " + ex.Message);
            }
        }

        Console.WriteLine();
        Rule();
        Stat("Найдено", found.Count.ToString(), ConsoleColor.Yellow);
        Stat("Заменено", replaced.Count.ToString(),
            replaced.Count > 0 ? ConsoleColor.Green : ConsoleColor.DarkGray);
        Stat("Файлов с правками", CountUniqueFiles(found).ToString(), ConsoleColor.Cyan);
        Stat("Ошибки", errors.ToString(), errors > 0 ? ConsoleColor.Red : ConsoleColor.DarkGray);
        Rule();

        if (found.Count > 0)
        {
            Console.WriteLine();
            ColorWrite(ConsoleColor.White, "  Замены:");
            Console.WriteLine();
            var byPair = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Change c in found)
            {
                string key = c.OldName + " -> " + c.NewName;
                int n;
                byPair.TryGetValue(key, out n);
                byPair[key] = n + 1;
            }
            foreach (var kv in byPair)
            {
                string[] parts = kv.Key.Split(new[] { " -> " }, StringSplitOptions.None);
                Console.Write("    ");
                ColorWrite(ConsoleColor.Yellow, parts[0]);
                ColorWrite(ConsoleColor.DarkGray, "  ->  ");
                ColorWrite(ConsoleColor.Green, parts.Length > 1 ? parts[1] : "?");
                ColorWrite(ConsoleColor.DarkGray, "  x" + kv.Value);
                Console.WriteLine();
            }
        }

        Console.WriteLine();
        if (errors > 0)
            BigFail("НЕУСПЕХ — были ошибки");
        else if (found.Count == 0)
            BigOk("УСПЕХ — чинить нечего (уже пропатчено или импортов нет)");
        else
            BigOk("УСПЕХ — заменено " + replaced.Count + " импорт(ов)");

        Pause();
        return errors > 0 ? 2 : 0;
    }

    static void Banner()
    {
        Console.WriteLine();
        ColorWrite(ConsoleColor.Magenta, "  ╔══════════════════════════════════════╗");
        Console.WriteLine();
        ColorWrite(ConsoleColor.Magenta, "  ║");
        ColorWrite(ConsoleColor.White, "   fiximports  ");
        ColorWrite(ConsoleColor.DarkGray, "· PE import patcher");
        ColorWrite(ConsoleColor.Magenta, "   ║");
        Console.WriteLine();
        ColorWrite(ConsoleColor.Magenta, "  ╚══════════════════════════════════════╝");
        Console.WriteLine();
        Console.WriteLine();
    }

    static void Rule()
    {
        ColorWrite(ConsoleColor.DarkGray, "  ────────────────────────────────────────");
        Console.WriteLine();
    }

    static void Key(string k, string v)
    {
        ColorWrite(ConsoleColor.DarkGray, "  " + k + ": ");
        ColorWrite(ConsoleColor.White, v ?? "");
        Console.WriteLine();
    }

    static void Stat(string label, string value, ConsoleColor vc)
    {
        ColorWrite(ConsoleColor.DarkGray, "  " + label.PadRight(20));
        ColorWrite(vc, value);
        Console.WriteLine();
    }

    static void Info(string msg) { ColorWrite(ConsoleColor.Cyan, "  * "); Console.WriteLine(msg); }
    static void Warn(string msg) { ColorWrite(ConsoleColor.Yellow, "  ! "); Console.WriteLine(msg); }
    static void Fail(string msg) { ColorWrite(ConsoleColor.Red, "  x "); Console.WriteLine(msg); }

    static void BigOk(string msg)
    {
        ColorWrite(ConsoleColor.Green, "  >>> ");
        ColorWrite(ConsoleColor.Green, msg);
        Console.WriteLine();
    }

    static void BigFail(string msg)
    {
        ColorWrite(ConsoleColor.Red, "  >>> ");
        ColorWrite(ConsoleColor.Red, msg);
        Console.WriteLine();
    }

    static void ColorWrite(ConsoleColor c, string s)
    {
        ConsoleColor old = Console.ForegroundColor;
        try { Console.ForegroundColor = c; Console.Write(s); }
        finally { Console.ForegroundColor = old; }
    }

    static void Pause()
    {
        Console.WriteLine();
        ColorWrite(ConsoleColor.DarkGray, "  Enter — выход...");
        try { Console.ReadLine(); } catch { }
    }

    static string RelPath(string root, string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(root) && path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                string r = path.Substring(root.Length).TrimStart('\\', '/');
                return string.IsNullOrEmpty(r) ? Path.GetFileName(path) : r;
            }
        }
        catch { }
        return path;
    }

    static int CountUniqueFiles(List<Change> list)
    {
        var set = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (Change c in list) set[c.File] = true;
        return set.Count;
    }

    static bool IsAdmin()
    {
        try
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    static bool RelaunchAsAdmin()
    {
        try
        {
            string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(exe),
            });
            return true;
        }
        catch { return false; }
    }

    static void CollectPeFiles(string dir, string selfPath, List<string> targets)
    {
        string[] dlls;
        string[] exes;
        try
        {
            dlls = Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories);
            exes = Directory.GetFiles(dir, "*.exe", SearchOption.AllDirectories);
        }
        catch (Exception ex)
        {
            Fail("Ошибка скана " + dir + ": " + ex.Message);
            return;
        }

        foreach (string f in dlls)
            targets.Add(Path.GetFullPath(f));
        foreach (string f in exes)
        {
            string full = Path.GetFullPath(f);
            if (string.Equals(full, selfPath, StringComparison.OrdinalIgnoreCase)) continue;
            targets.Add(full);
        }
    }

    class Change
    {
        public string File;
        public string Dll;
        public string OldName;
        public string NewName;
    }

    static bool ProcessFile(string path, out List<Change> hits)
    {
        hits = new List<Change>();
        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 64 || data[0] != (byte)'M' || data[1] != (byte)'Z')
            return false;

        int e_lfanew = BitConverter.ToInt32(data, 0x3C);
        if (e_lfanew < 0 || e_lfanew + 24 > data.Length) return false;
        if (data[e_lfanew] != (byte)'P' || data[e_lfanew + 1] != (byte)'E') return false;

        int optOffset = e_lfanew + 24;
        ushort magic = BitConverter.ToUInt16(data, optOffset);
        bool pe32plus = magic == 0x20B;
        if (magic != 0x10B && !pe32plus) return false;

        int ddOffset = pe32plus ? optOffset + 112 : optOffset + 96;
        if (ddOffset + 16 > data.Length) return false;

        uint importRva = BitConverter.ToUInt32(data, ddOffset + 8);
        uint importSize = BitConverter.ToUInt32(data, ddOffset + 12);
        uint delayRva = BitConverter.ToUInt32(data, ddOffset + 13 * 8);
        uint delaySize = BitConverter.ToUInt32(data, ddOffset + 13 * 8 + 4);

        ushort numSections = BitConverter.ToUInt16(data, e_lfanew + 6);
        int secTable = optOffset + BitConverter.ToUInt16(data, e_lfanew + 20);
        var sections = new List<Section>(numSections);
        for (int i = 0; i < numSections; i++)
        {
            int off = secTable + i * 40;
            if (off + 40 > data.Length) break;
            sections.Add(new Section
            {
                VirtAddr = BitConverter.ToUInt32(data, off + 12),
                VirtSize = BitConverter.ToUInt32(data, off + 8),
                RawPtr = BitConverter.ToUInt32(data, off + 20),
                RawSize = BitConverter.ToUInt32(data, off + 16),
            });
        }

        PatchImportDir(data, sections, importRva, importSize, pe32plus, false, path, hits);
        if (delayRva != 0)
            PatchImportDir(data, sections, delayRva, delaySize, pe32plus, true, path, hits);

        if (hits.Count == 0)
            return false;

        string bak = path + ".bak";
        if (!File.Exists(bak))
            File.Copy(path, bak);
        File.WriteAllBytes(path, data);
        return true;
    }

    static void PatchImportDir(byte[] data, List<Section> sections, uint dirRva, uint dirSize,
        bool pe32plus, bool delayLoad, string filePath, List<Change> hits)
    {
        if (dirRva == 0) return;
        int dirOff = RvaToOffset(sections, dirRva);
        if (dirOff < 0) return;

        int entrySize = delayLoad ? 32 : 20;
        int maxEntries = dirSize > 0 ? (int)(dirSize / entrySize) + 8 : 512;

        for (int i = 0; i < maxEntries; i++)
        {
            int e = dirOff + i * entrySize;
            if (e + entrySize > data.Length) break;

            uint nameRva, thunkRva;
            if (delayLoad)
            {
                nameRva = BitConverter.ToUInt32(data, e + 4);
                thunkRva = BitConverter.ToUInt32(data, e + 16);
                if (nameRva == 0 && thunkRva == 0) break;
            }
            else
            {
                uint oft = BitConverter.ToUInt32(data, e + 0);
                nameRva = BitConverter.ToUInt32(data, e + 12);
                uint ft = BitConverter.ToUInt32(data, e + 16);
                if (oft == 0 && nameRva == 0 && ft == 0) break;
                thunkRva = oft != 0 ? oft : ft;
            }

            if (thunkRva == 0) continue;
            string dllName = ReadAsciiZ(data, RvaToOffset(sections, nameRva));
            PatchThunks(data, sections, thunkRva, pe32plus, dllName, filePath, hits);
        }
    }

    static void PatchThunks(byte[] data, List<Section> sections, uint thunkRva,
        bool pe32plus, string dllName, string filePath, List<Change> hits)
    {
        int thunkOff = RvaToOffset(sections, thunkRva);
        if (thunkOff < 0) return;

        int ptrSize = pe32plus ? 8 : 4;
        ulong ordFlag = pe32plus ? 0x8000000000000000UL : 0x80000000UL;

        for (int i = 0; i < 100000; i++)
        {
            int t = thunkOff + i * ptrSize;
            if (t + ptrSize > data.Length) break;

            ulong thunk = pe32plus
                ? BitConverter.ToUInt64(data, t)
                : BitConverter.ToUInt32(data, t);
            if (thunk == 0) break;
            if ((thunk & ordFlag) != 0) continue;

            uint ibnRva = (uint)thunk;
            int ibnOff = RvaToOffset(sections, ibnRva);
            if (ibnOff < 0 || ibnOff + 3 >= data.Length) continue;

            int nameOff = ibnOff + 2;
            string name = ReadAsciiZ(data, nameOff);
            if (string.IsNullOrEmpty(name)) continue;

            string repl;
            if (!Map.TryGetValue(name, out repl)) continue;

            byte[] newBytes = Encoding.ASCII.GetBytes(repl);
            if (newBytes.Length > name.Length)
                continue;

            for (int c = 0; c < name.Length; c++)
                data[nameOff + c] = c < newBytes.Length ? newBytes[c] : (byte)0;
            if (nameOff + name.Length < data.Length)
                data[nameOff + name.Length] = 0;

            hits.Add(new Change
            {
                File = filePath,
                Dll = dllName ?? "?",
                OldName = name,
                NewName = repl,
            });
        }
    }

    static int RvaToOffset(List<Section> sections, uint rva)
    {
        if (rva == 0) return -1;
        foreach (var s in sections)
        {
            uint size = Math.Max(s.VirtSize, s.RawSize);
            if (rva >= s.VirtAddr && rva < s.VirtAddr + size)
                return (int)(s.RawPtr + (rva - s.VirtAddr));
        }
        return -1;
    }

    static string ReadAsciiZ(byte[] data, int offset)
    {
        if (offset < 0 || offset >= data.Length) return null;
        int end = offset;
        while (end < data.Length && data[end] != 0) end++;
        if (end == offset) return "";
        return Encoding.ASCII.GetString(data, offset, end - offset);
    }

    struct Section
    {
        public uint VirtAddr, VirtSize, RawPtr, RawSize;
    }
}
