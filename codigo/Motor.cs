// Optimizador Midori: diagnostica, cierra programas de fondo y limpia temporales.
// Solo trabaja cuando se abre. Los ajustes de Windows estan en Ajustes.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;


namespace OptimizadorPC
{
    public static class Win
    {
        [StructLayout(LayoutKind.Sequential)]
        public class MemStatus
        {
            public uint Length = 64, Load;
            public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExt;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct BinInfo { public int Size; public long Bytes, Items; }

        [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx([In, Out] MemStatus m);
        [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHQueryRecycleBin(string root, ref BinInfo info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);
    }

    public class AppGroup
    {
        public string Name, Process;
        public bool Suggest;
        public AppGroup(string name, string process, bool suggest) { Name = name; Process = process; Suggest = suggest; }
    }

    public class Finding
    {
        public bool Warn;
        public string Icon, Title, Text, Link, Target;
        public bool Critical;
        public Finding(bool warn, string icon, string title, string text, string link = null, string target = null) { Warn = warn; Icon = icon; Title = title; Text = text; Link = link; Target = target; }
    }

    public class Job
    {
        public string Name, Title, Detail, Icon, Path, Amount;
        public long Bytes;
        public bool Ram, Suggested;
        public bool Checked;
        public Func<string> Run;
    }

    public static class Engine
    {
        // Steam y Riot quedan fuera a proposito: cerrarlos puede cortar una partida.
        public static readonly AppGroup[] Apps =
        {
            new AppGroup("CurseForge", "CurseForge", true),
            new AppGroup("Lunar Client", "Lunar Client", true),
            new AppGroup("Microsoft Edge", "msedge", true),
            new AppGroup("Epic Games", "EpicGamesLauncher", true),
            new AppGroup("EA", "EADesktop", true),
            new AppGroup("Battle.net", "Battle.net", true),
            new AppGroup("Overwolf", "Overwolf", true),
            new AppGroup("Docker Desktop", "Docker Desktop", true),
            new AppGroup("Spotify", "Spotify", false),
            new AppGroup("Discord", "Discord", false)
        };

        public static string Size(long b)
        {
            if (b >= 1L << 30) return (b / (double)(1L << 30)).ToString("0.0") + " GB";
            return Math.Round(b / 1048576.0) + " MB";
        }

        static List<Process> Find(string name)
        {
            int session = Process.GetCurrentProcess().SessionId;
            return Process.GetProcessesByName(name).Where(p => { try { return p.SessionId == session; } catch { return false; } }).ToList();
        }

        static bool HasWindow(IEnumerable<Process> ps)
        {
            return ps.Any(p => { try { p.Refresh(); return !p.HasExited && p.MainWindowHandle != IntPtr.Zero; } catch { return false; } });
        }

        // Pide cerrar las ventanas. Solo fuerza lo que quedo de fondo, sin ventana.
        public static string CloseApp(AppGroup app)
        {
            foreach (Process p in Find(app.Process))
                try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { }
            for (int i = 0; i < 12 && HasWindow(Find(app.Process)); i++) Thread.Sleep(500);
            if (HasWindow(Find(app.Process))) return app.Name + ": sigue abierto, quizá te está preguntando algo";
            foreach (Process p in Find(app.Process)) try { p.Kill(); p.WaitForExit(2000); } catch { }
            return app.Name + (Find(app.Process).Count == 0 ? ": cerrado" : ": no se pudo cerrar del todo");
        }

        // Archivos sin usar en los ultimos dias. No entra en enlaces ni en la carpeta de Claude.
        public static IEnumerable<FileInfo> OldFiles(string root, int days)
        {
            DateTime limit = DateTime.Now.AddDays(-days);
            var pending = new Stack<DirectoryInfo>();
            if (Directory.Exists(root)) pending.Push(new DirectoryInfo(root));
            while (pending.Count > 0)
            {
                DirectoryInfo dir = pending.Pop();
                FileInfo[] files; DirectoryInfo[] subs;
                try { files = dir.GetFiles(); subs = dir.GetDirectories(); } catch { continue; }
                foreach (FileInfo f in files)
                {
                    bool old;
                    try { old = f.LastWriteTime < limit && f.CreationTime < limit && (f.Attributes & FileAttributes.ReparsePoint) == 0; } catch { continue; }
                    if (old) yield return f;
                }
                foreach (DirectoryInfo s in subs)
                    if ((s.Attributes & FileAttributes.ReparsePoint) == 0 && !s.Name.Equals("claude", StringComparison.OrdinalIgnoreCase)) pending.Push(s);
            }
        }

        public static long Delete(string root, int days)
        {
            long freed = 0;
            foreach (FileInfo f in OldFiles(root, days).ToList())
                try { long n = f.Length; f.Delete(); freed += n; } catch { } // en uso: se salta
            return freed;
        }

        static string PathOf(IEnumerable<Process> ps)
        {
            foreach (Process p in ps) try { return p.MainModule.FileName; } catch { }
            return null;
        }

        static string Local(string sub) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), sub); }

        public static List<Job> Jobs()
        {
            var jobs = new List<Job>();
            bool playing = Process.GetProcessesByName("javaw").Length > 0;
            foreach (AppGroup a in Apps)
            {
                AppGroup app = a;
                List<Process> ps = Find(app.Process);
                if (ps.Count == 0) continue;
                long mem = ps.Sum(p => { try { return p.PrivateMemorySize64; } catch { return 0L; } });
                bool window = HasWindow(ps);
                bool minecraft = playing && (app.Name == "CurseForge" || app.Name == "Lunar Client");
                jobs.Add(new Job
                {
                    Name = "Cerrar " + app.Name, Title = app.Name, Bytes = mem, Ram = true, Path = PathOf(ps),
                    Detail = window ? "Tiene una ventana abierta" : "Está de fondo, sin ventana",
                    Amount = Size(mem) + " de RAM",
                    Checked = app.Suggest && !window && !minecraft,
                    Run = () => CloseApp(app)
                });
            }
            string temp = Path.GetTempPath(), dumps = Local("CrashDumps");
            long t = OldFiles(temp, 3).Sum(f => { try { return f.Length; } catch { return 0L; } });
            if (t > 1048576) jobs.Add(new Job { Name = "Borrar temporales de más de 3 días", Title = "Archivos temporales", Detail = "Restos de programas con más de 3 días", Icon = "\uE74D", Bytes = t, Amount = Size(t) + " de disco", Checked = true, Run = () => "Temporales: " + Size(Delete(temp, 3)) + " liberados" });
            long d = OldFiles(dumps, 3).Sum(f => { try { return f.Length; } catch { return 0L; } });
            if (d > 1048576) jobs.Add(new Job { Name = "Borrar informes de errores antiguos", Title = "Informes de errores", Detail = "Registros antiguos de programas que fallaron", Icon = "\uE7BA", Bytes = d, Amount = Size(d) + " de disco", Checked = true, Run = () => "Informes de errores: " + Size(Delete(dumps, 3)) + " liberados" });
            var bin = new Win.BinInfo { Size = Marshal.SizeOf(typeof(Win.BinInfo)) };
            if (Win.SHQueryRecycleBin(null, ref bin) == 0 && bin.Bytes > 1048576)
                jobs.Add(new Job { Name = "Vaciar la Papelera", Title = "Papelera", Detail = bin.Items + " elementos. Revísala antes de vaciarla", Icon = "\uE74D", Bytes = bin.Bytes, Amount = Size(bin.Bytes) + " de disco", Checked = false,
                    Run = () => Win.SHEmptyRecycleBin(IntPtr.Zero, null, 7) == 0 ? "Papelera: vacía" : "Papelera: no se pudo vaciar" });
            return jobs;
        }

        public static List<Finding> Diagnose()
        {
            var r = new List<Finding>();
            string state = Local(@"BraveSoftware\Brave-Browser\User Data\Local State");
            try
            {
                if (File.Exists(state) && Regex.IsMatch(File.ReadAllText(state), "\"hardware_acceleration_mode\"\\s*:\\s*\\{\\s*\"enabled\"\\s*:\\s*false"))
                    r.Add(new Finding(true, "\uE774", "Brave no usa tu tarjeta de video", "Puede poner lenta la pantalla al ver videos o bajar por una página.", "Cómo arreglarlo", "copy:brave://settings/system"));
            }
            catch { }
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                double pct = 100.0 * d.AvailableFreeSpace / d.TotalSize;
                if (pct < 15) r.Add(new Finding(true, "\uEDA2", "El disco " + d.Name.Substring(0, 2) + " está casi lleno", "Quedan " + Size(d.AvailableFreeSpace) + " libres (" + Math.Round(pct) + " %). Lo ideal es 15 % o más.", "Ver qué ocupa", "page:Espacio") { Critical = true });
            }
            double daysUp = Win.GetTickCount64() / 86400000.0;
            if (daysUp >= 2) r.Add(new Finding(true, "\uE777", "Hace " + Math.Floor(daysUp) + " días que no reinicias", "Guarda lo que tengas abierto y usa Reiniciar en el menú inicio, no Apagar."));
            var m = new Win.MemStatus();
            Win.GlobalMemoryStatusEx(m);
            if (m.Load >= 85) r.Add(new Finding(true, "\uE964", "Queda poca memoria RAM", "Está en uso el " + m.Load + " %. Cierra lo que no necesites.", "Liberar", "page:Limpiar") { Critical = true });
            r.Add(new Finding(false, "\uE7E8", "Programas al prender el PC", "Apaga los que no necesites para que Windows parta más rápido.", "Abrir", "ms-settings:startupapps"));
            return r;
        }

        // Windows no entrega la temperatura del procesador sin un driver propio.
        // La leemos de MSI Afterburner, que la publica mientras esta abierto. No instala nada.
        public static double? CpuTemp(string source = "MAHMSharedMemory")
        {
            try
            {
                using (MemoryMappedFile m = MemoryMappedFile.OpenExisting(source, MemoryMappedFileRights.Read))
                using (MemoryMappedViewAccessor v = m.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    if (v.ReadUInt32(0) != 0x4D41484D) return null;
                    long head = v.ReadUInt32(8), count = v.ReadUInt32(12), size = v.ReadUInt32(16);
                    if (size < 1304 || count > 1000 || head + count * size > v.Capacity) return null;
                    double max = 0; var name = new byte[260];
                    for (long i = 0; i < count; i++)
                    {
                        v.ReadArray(head + i * size, name, 0, 260);
                        string n = Encoding.ASCII.GetString(name); int end = n.IndexOf((char)0); if (end >= 0) n = n.Substring(0, end);
                        float t = v.ReadSingle(head + i * size + 1300);
                        if (!Regex.IsMatch(n, @"^CPU\d* temperature$") || !(t > 0 && t < 150)) continue;
                        if (n == "CPU temperature") return t;
                        max = Math.Max(max, t);
                    }
                    return max > 0 ? max : (double?)null;
                }
            }
            catch { return null; }
        }

        public static string Afterburner()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"MSI Afterburner\MSIAfterburner.exe");
            return File.Exists(p) ? p : null;
        }

        public static string[] Gpu()
        {
            try
            {
                var si = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), "--query-gpu=utilization.gpu,temperature.gpu --format=csv,noheader,nounits")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (Process p = Process.Start(si))
                {
                    string[] v = p.StandardOutput.ReadLine().Split(',');
                    p.WaitForExit(3000);
                    return new[] { v[0].Trim() + " %", v[1].Trim().Split('.')[0] + " °C" };
                }
            }
            catch { return new[] { "—", "sin datos" }; }
        }
    }
}
