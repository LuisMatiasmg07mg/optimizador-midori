// Solo lectura: piezas del PC, uso del disco y programas instalados.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace OptimizadorPC
{
    public class Part
    {
        public string Icon, Kind, Name, Detail, Verdict;
        public int Level; // 0 bien, 1 medio, 2 critico
    }

    public static class Hardware
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
            public ushort Spec, Driver, Size, Extra;
            public uint Fields;
            public int X, Y;
            public uint Orientation, FixedOutput;
            public short Color, Duplex, YRes, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form;
            public ushort LogPixels;
            public uint Bits, Width, Height, Flags, Frequency, Icm1, Icm2, Media, Dither, R1, R2, PanW, PanH;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint n, ref DisplayDevice d, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int mode, ref DevMode m);

        static List<ManagementBaseObject> Query(string scope, string q)
        {
            try { using (var s = new ManagementObjectSearcher(scope, q)) return s.Get().Cast<ManagementBaseObject>().ToList(); }
            catch { return new List<ManagementBaseObject>(); }
        }
        static string S(ManagementBaseObject o, string p) { return Regex.Replace(Convert.ToString(o[p]) ?? "", @"\s+", " ").Trim(); }
        static long N(ManagementBaseObject o, string p) { try { return Convert.ToInt64(o[p]); } catch { return 0; } }

        public static string Run(string file, string args)
        {
            try
            {
                var si = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage) };
                using (Process p = Process.Start(si)) { string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return o; }
            }
            catch { return ""; }
        }

        public static List<Part> Read()
        {
            const string cim = @"root\cimv2";
            var r = new List<Part>();
            foreach (ManagementBaseObject c in Query(cim, "SELECT * FROM Win32_Processor"))
            {
                string name = Regex.Replace(S(c, "Name"), @" \d+-Core Processor$", "");
                long cores = N(c, "NumberOfCores");
                r.Add(new Part { Icon = "\uE950", Kind = "Procesador", Name = name, Detail = cores + " núcleos y " + N(c, "NumberOfLogicalProcessors") + " hilos",
                    Level = cores >= 6 ? 0 : cores >= 4 ? 1 : 2,
                    Verdict = name.Contains("X3D") ? "Excelente para jugar: su memoria extra (X3D) sube los FPS en muchos juegos." : cores >= 8 ? "Alcanza para jugar y transmitir a la vez." : cores >= 6 ? "Bien para jugar." : "Puede limitar los juegos nuevos." });
            }

            string[] nv = Run(Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), "--query-gpu=name,memory.total,driver_version --format=csv,noheader,nounits").Split('\n')[0].Split(',');
            if (nv.Length == 3)
            {
                double mb; double.TryParse(nv[1].Trim(), out mb); double gb = Math.Round(mb / 1024);
                r.Add(Gpu(nv[0].Trim(), gb, nv[2].Trim()));
            }
            else foreach (ManagementBaseObject g in Query(cim, "SELECT * FROM Win32_VideoController").Where(x => Regex.IsMatch(S(x, "Name"), "NVIDIA|AMD|Radeon|Intel", RegexOptions.IgnoreCase)))
                r.Add(Gpu(S(g, "Name"), 0, S(g, "DriverVersion")));

            List<ManagementBaseObject> mem = Query(cim, "SELECT * FROM Win32_PhysicalMemory");
            if (mem.Count > 0)
            {
                long gb = mem.Sum(m => N(m, "Capacity")) >> 30, now = mem.Min(m => N(m, "ConfiguredClockSpeed")), max = mem.Min(m => N(m, "Speed"));
                bool slow = now > 0 && now < max;
                r.Add(new Part { Icon = "\uE964", Kind = "Memoria RAM", Name = gb + " GB a " + now + " MHz", Detail = mem.Count + (mem.Count == 1 ? " módulo" : " módulos") + ": " + string.Join(" + ", mem.Select(m => (N(m, "Capacity") >> 30) + " GB")),
                    Level = gb < 8 ? 2 : gb < 16 || slow || mem.Count == 1 ? 1 : 0,
                    Verdict = slow ? "Puede ir a " + max + " MHz. Se activa en la BIOS (XMP o EXPO) y sube los FPS." : mem.Count == 1 ? "Con dos módulos iguales rendiría más." : gb >= 32 ? "Te sobra para jugar con programas abiertos. Va a su velocidad completa." : gb >= 16 ? "Bien para jugar. Va a su velocidad completa." : "Es poca para juegos actuales." });
            }

            foreach (ManagementBaseObject d in Query(@"root\Microsoft\Windows\Storage", "SELECT * FROM MSFT_PhysicalDisk"))
            {
                bool hdd = N(d, "MediaType") == 3, nvme = N(d, "BusType") == 17; long health = N(d, "HealthStatus");
                r.Add(new Part { Icon = "\uEDA2", Kind = "Disco", Name = S(d, "FriendlyName"), Detail = Engine.Size(N(d, "Size")) + ", " + (nvme ? "SSD NVMe" : hdd ? "disco duro (HDD)" : "SSD SATA"),
                    Level = health != 0 ? 2 : hdd ? 1 : 0,
                    Verdict = health != 0 ? "Windows detecta un problema. Respalda tus archivos pronto." : nvme ? "Muy rápido y en buen estado. Ideal para Windows y tus juegos principales." : hdd ? "Lento para juegos. Úsalo para guardar archivos." : "Rápido y en buen estado. Bueno para juegos." });
            }

            foreach (Part p in Screens()) r.Add(p);
            foreach (ManagementBaseObject b in Query(cim, "SELECT * FROM Win32_BaseBoard"))
                r.Add(new Part { Icon = "\uE9D9", Kind = "Placa madre", Name = S(b, "Product"), Detail = S(b, "Manufacturer"), Verdict = "Une todas las piezas. No hay nada que ajustar desde Windows." });

            Match plan = Regex.Match(Run("powercfg.exe", "/getactivescheme"), @"([0-9a-f\-]{36}).*\((.+)\)");
            if (plan.Success)
            {
                bool eco = plan.Groups[1].Value == "a1841308-3541-4fab-bc81-f71556f20b4a", balanced = plan.Groups[1].Value == "381b4222-f694-41f0-9685-ff5bb260df2e";
                r.Add(new Part { Icon = "\uE945", Kind = "Plan de energía", Name = plan.Groups[2].Value, Detail = "Decide cuánta fuerza usa el procesador", Level = eco ? 2 : balanced ? 1 : 0,
                    Verdict = eco ? "Limita tu PC. Cámbialo a Equilibrado o Alto rendimiento." : balanced ? "Bien para uso normal. Alto rendimiento puede evitar algún tirón." : "Ya está orientado al rendimiento." });
            }
            return r;
        }

        static Part Gpu(string name, double gb, string driver)
        {
            return new Part { Icon = "\uE7FC", Kind = "Tarjeta de video", Name = name, Detail = (gb > 0 ? gb + " GB de video, " : "") + "driver " + driver,
                Level = gb == 0 || gb >= 6 ? 0 : 1,
                Verdict = gb >= 12 ? "Bien para 1440p con calidad alta." : gb >= 6 ? "Bien para 1080p. En juegos pesados, bajar sombras y texturas es lo que más FPS da." : gb > 0 ? "Tiene poca memoria: usa texturas bajas en juegos nuevos." : "Baja sombras y texturas si te faltan FPS." };
        }

        static IEnumerable<Part> Screens()
        {
            var list = new List<Part>();
            for (uint i = 0; ; i++)
            {
                var d = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                if (!EnumDisplayDevicesW(null, i, ref d, 0)) break;
                if ((d.Flags & 1) == 0) continue;
                var m = new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) };
                if (!EnumDisplaySettingsW(d.Name, -1, ref m)) continue;
                uint w = m.Width, h = m.Height, hz = m.Frequency, max = hz;
                for (int k = 0; EnumDisplaySettingsW(d.Name, k, ref m); k++) if (m.Width == w && m.Height == h && m.Frequency > max) max = m.Frequency;
                list.Add(new Part { Icon = "\uE7F4", Kind = "Pantalla " + (list.Count + 1), Name = w + " × " + h + " a " + hz + " Hz", Detail = "Máximo a esta resolución: " + max + " Hz", Level = max > hz + 1 ? 1 : 0,
                    Verdict = max > hz + 1 ? "Puede ir más fluida: súbela a " + max + " Hz en Configuración, Pantalla avanzada." : "Va a su máxima fluidez." });
            }
            return list;
        }
    }

    // ---- Espacio en disco
    public class Node
    {
        public string Name, Path;
        public long Size, Loose; // Loose = archivos sueltos en esta carpeta
        public Node Parent;
        public List<Node> Dirs = new List<Node>();
    }

    public class DiskScan
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileExW(string p, int level, out FindDataRaw d, int op, IntPtr f, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool FindNextFileW(IntPtr h, out FindDataRaw d);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);

        // Las fechas van como pares de 32 bits para respetar la alineacion de Windows
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FindDataRaw
        {
            public uint Attr, C1, C2, A1, A2, W1, W2, High, Low, Tag, Res;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Short;
        }

        public long Seen; // bytes contados, para mostrar el avance
        public volatile bool Stop;
        public readonly ConcurrentBag<KeyValuePair<string, long>> Big = new ConcurrentBag<KeyValuePair<string, long>>();
        const long BigFile = 500L << 20, Keep = 10L << 20;

        public Node Run(string root) { var n = new Node { Name = root, Path = root }; Walk(n, 0); return n; }

        void Walk(Node n, int depth)
        {
            FindDataRaw d;
            IntPtr h = FindFirstFileExW(@"\\?\" + n.Path.TrimEnd('\\') + @"\*", 1, out d, 0, IntPtr.Zero, 2);
            if (h == new IntPtr(-1)) return; // carpeta protegida
            var subs = new List<Node>();
            try
            {
                do
                {
                    if (d.Name == "." || d.Name == "..") continue;
                    bool link = (d.Attr & 0x400) != 0 && (d.Tag == 0xA000000C || d.Tag == 0xA0000003);
                    if (link) continue;
                    string path = n.Path.TrimEnd('\\') + "\\" + d.Name;
                    if ((d.Attr & 0x10) != 0) { subs.Add(new Node { Name = d.Name, Path = path, Parent = n }); continue; }
                    if ((d.Attr & 0x401000) != 0) continue; // solo en la nube: no ocupa disco
                    long size = ((long)d.High << 32) | d.Low;
                    n.Loose += size; Interlocked.Add(ref Seen, size);
                    if (size >= BigFile) Big.Add(new KeyValuePair<string, long>(path, size));
                } while (!Stop && FindNextFileW(h, out d));
            }
            finally { FindClose(h); }
            if (depth < 4) Parallel.ForEach(subs, s => { if (!Stop) Walk(s, depth + 1); });
            else foreach (Node s in subs) if (!Stop) Walk(s, depth + 1);
            n.Size = n.Loose + subs.Sum(s => s.Size);
            n.Dirs = subs.Where(s => s.Size >= Keep).OrderByDescending(s => s.Size).ToList();
        }

        public static string Note(Node n)
        {
            string p = n.Path.ToLowerInvariant();
            if (n.Parent != null && n.Parent.Parent == null)
                switch (n.Name.ToLowerInvariant())
                {
                    case "windows": return "El sistema. No borres nada aquí a mano.";
                    case "program files": case "program files (x86)": return "Programas instalados. Quítalos desde Quitar programas.";
                    case "programdata": return "Datos compartidos de programas. No la borres completa.";
                    case "users": return "Tus archivos y los datos de tus programas.";
                    case "$recycle.bin": return "La Papelera.";
                    case "riot games": return "LoL, VALORANT y TFT. Se quitan desde Quitar programas.";
                }
            if (p.EndsWith(@"\appdata")) return "Datos de tus programas y juegos. No la borres completa.";
            if (p.EndsWith(@"\downloads")) return "Tus descargas. Suele tener instaladores viejos que ya no usas.";
            if (p.EndsWith(@"\steamapps") || p.EndsWith(@"\steamapps\common")) return "Tus juegos de Steam.";
            if (p.EndsWith(@"\modrinthapp") || p.EndsWith(@"\modrinthapp\profiles")) return "Tus instancias de Minecraft, con sus mundos. Cuidado al borrar.";
            if (p.EndsWith(@"\docker")) return "Discos virtuales de Docker. Se limpian desde Docker Desktop.";
            if (p.EndsWith(@"\videos")) return "Tus videos y grabaciones.";
            if (p.EndsWith(@"\temp")) return "Temporales. Se limpian desde Liberar recursos.";
            return "Toca Entrar para ver qué hay dentro.";
        }
    }

    // ---- Programas instalados
    public class Installed
    {
        public string Name, Publisher, Uninstall, IconPath, Folder, Package, Detail;
        public long Bytes;
        public bool Recommended;
    }

    public static class Programs
    {
        // Piezas que usan otros programas o el hardware: quitarlas puede romper algo.
        const string Hidden = @"Visual C\+\+|Redistributable|Driver|Controlador|NVIDIA|Realtek|Chipset|Vanguard|Runtime|\bSDK\b|PhysX|GameInput|WebView|^Microsoft Edge|Epic Online Services|Maintenance Service|Compatibility Fix|XNA Framework|\.proof$|Xbox Service|Update Health|Npcap";

        static readonly string[][] Apps =
        {
            new[] { "Microsoft.BingNews", "Noticias", "Noticias de Microsoft.", "1" },
            new[] { "Microsoft.GetHelp", "Obtener ayuda", "Asistente de ayuda de Microsoft.", "1" },
            new[] { "Microsoft.WindowsFeedbackHub", "Centro de opiniones", "Sirve para enviar comentarios a Microsoft.", "1" },
            new[] { "Microsoft.PowerAutomateDesktop", "Power Automate", "Automatiza tareas de oficina.", "1" },
            new[] { "Clipchamp.Clipchamp", "Clipchamp", "Editor de video de Microsoft.", "1" },
            new[] { "Microsoft.MicrosoftSolitaireCollection", "Solitario", "Juegos de cartas con anuncios.", "1" },
            new[] { "Microsoft.MicrosoftOfficeHub", "Microsoft 365", "Acceso a Office en la web. No quita tu Office.", "1" },
            new[] { "Microsoft.Copilot", "Copilot", "Asistente de Microsoft.", "1" },
            new[] { "Microsoft.Todos", "Microsoft To Do", "Listas de tareas. Quedan en tu cuenta.", "0" },
            new[] { "Microsoft.YourPhone", "Enlace Móvil", "Conecta tu celular con el PC.", "0" },
            new[] { "Microsoft.MicrosoftPCManager", "PC Manager", "Optimizador de Microsoft. Repite funciones de esta app.", "0" },
            new[] { "11413PtruceanBogdan.Wintoys", "Wintoys", "Ajustes de Windows. Repite funciones de esta app.", "0" },
            new[] { "Microsoft.WindowsAlarms", "Reloj", "Alarmas y temporizadores.", "0" },
            new[] { "Microsoft.WindowsSoundRecorder", "Grabadora de sonido", "Borra también las grabaciones guardadas en la app.", "0" }
        };

        public static List<Installed> Desktop()
        {
            var found = new Dictionary<string, Installed>(StringComparer.OrdinalIgnoreCase);
            foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    using (RegistryKey h = RegistryKey.OpenBaseKey(hive, view))
                    using (RegistryKey root = h.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (root == null) continue;
                        foreach (string id in root.GetSubKeyNames())
                            using (RegistryKey k = root.OpenSubKey(id))
                            {
                                if (k == null) continue;
                                string name = (Convert.ToString(k.GetValue("DisplayName")) ?? "").Trim(), un = Convert.ToString(k.GetValue("UninstallString"));
                                if (name == "" || string.IsNullOrEmpty(un) || Equals(k.GetValue("SystemComponent"), 1) || k.GetValue("ParentKeyName") != null || found.ContainsKey(name)) continue;
                                object kb = k.GetValue("EstimatedSize");
                                found[name] = new Installed { Name = name, Publisher = Convert.ToString(k.GetValue("Publisher")), Uninstall = un, Folder = Convert.ToString(k.GetValue("InstallLocation")).Trim('"', ' '),
                                    IconPath = Regex.Replace(Convert.ToString(k.GetValue("DisplayIcon")), @",-?\d+$", "").Trim('"', ' '), Bytes = kb is int ? (long)(uint)(int)kb * 1024 : 0 };
                            }
                    }
            return found.Values.ToList();
        }

        public static bool IsPart(Installed p) { return Regex.IsMatch(p.Name, Hidden, RegexOptions.IgnoreCase); }

        // Muchos juegos no declaran su tamano: se mide su carpeta.
        public static void Measure(IEnumerable<Installed> list)
        {
            Parallel.ForEach(list.Where(p => p.Bytes < 1048576 && SafeFolder(p.Folder)), new ParallelOptions { MaxDegreeOfParallelism = 4 }, p => { p.Bytes = new DiskScan().Run(p.Folder.TrimEnd('\\')).Size; });
            foreach (var g in list.Where(p => p.Bytes > 0 && SafeFolder(p.Folder)).GroupBy(p => p.Folder.TrimEnd('\\').ToLowerInvariant()).Where(g => g.Count() > 1))
                foreach (Installed p in g) p.Detail = "Comparte carpeta y tamaño con otros " + (g.Count() - 1) + " de esta lista";
        }

        static bool SafeFolder(string f)
        {
            try
            {
                if (string.IsNullOrEmpty(f) || !Directory.Exists(f)) return false;
                string p = Path.GetFullPath(f).TrimEnd('\\');
                return p.Length > 3 && !new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.LocalApplicationData }
                    .Any(s => p.Equals(Environment.GetFolderPath(s), StringComparison.OrdinalIgnoreCase));
            }
            catch { return false; }
        }

        public static List<Installed> Store()
        {
            string o = Hardware.Run("powershell.exe", "-NoProfile -Command \"Get-AppxPackage | ForEach-Object { $_.Name + '|' + $_.PackageFullName }\"");
            var have = o.Split('\n').Select(l => l.Trim().Split('|')).Where(a => a.Length == 2).GroupBy(a => a[0]).ToDictionary(g => g.Key, g => g.First()[1]);
            return Apps.Where(a => have.ContainsKey(a[0])).Select(a => new Installed { Name = a[1], Detail = a[2], Recommended = a[3] == "1", Package = have[a[0]] }).ToList();
        }

        public static bool RemoveStore(Installed p)
        {
            if (!Regex.IsMatch(p.Package, @"^[\w.\-~]+$")) return false;
            Hardware.Run("powershell.exe", "-NoProfile -Command \"Remove-AppxPackage -Package '" + p.Package + "'\"");
            return !Hardware.Run("powershell.exe", "-NoProfile -Command \"(Get-AppxPackage).PackageFullName\"").Contains(p.Package);
        }

        // Separa el programa de sus argumentos. Los MSI se abren en modo desinstalar.
        public static string[] Split(string cmd)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (Regex.IsMatch(cmd, @"^[a-z][a-z0-9+.\-]+://", RegexOptions.IgnoreCase)) return new[] { cmd, "" };
            Match m = Regex.Match(cmd, "^\"([^\"]+)\"\\s*(.*)$");
            if (!m.Success) m = Regex.Match(cmd, @"^(.+?\.(?:exe|cmd|bat))(?:\s+(.*))?$", RegexOptions.IgnoreCase);
            string file = m.Success ? m.Groups[1].Value : cmd, args = m.Success ? m.Groups[2].Value : "";
            if (Path.GetFileNameWithoutExtension(file).Equals("msiexec", StringComparison.OrdinalIgnoreCase)) args = Regex.Replace(args, @"/I\s*\{", "/X{", RegexOptions.IgnoreCase);
            return new[] { file, args };
        }

        public static void OpenUninstaller(Installed p)
        {
            string[] c = Split(p.Uninstall);
            Process.Start(new ProcessStartInfo(c[0], c[1]) { UseShellExecute = true });
        }
    }
}
