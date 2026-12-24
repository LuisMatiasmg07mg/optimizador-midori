// Planes de energia y opciones del plan activo. Guarda lo original para deshacerlo.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace OptimizadorPC
{
    public class PowerOption
    {
        public string Id, Icon, Name, Detail, Area, Effect;
        public Guid Sub, Set;
        public uint On, Default;
        public int Level, Tier;
    }

    public class Plan
    {
        public int Rank; // 1 equilibrado, 2 alto, 3 maximo
        public string Icon, Name, Detail, Effect;
        public int Fps, Level;
        public Guid Base;
    }

    public static class Power
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr k, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr k, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr k, IntPtr scheme, IntPtr sub, uint access, uint index, ref Guid buffer, ref uint size);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerReadFriendlyName(IntPtr k, ref Guid scheme, IntPtr sub, IntPtr set, StringBuilder buffer, ref uint size);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr k, ref Guid scheme, ref Guid sub, ref Guid set, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr k, ref Guid scheme, ref Guid sub, ref Guid set, uint value);
        [DllImport("powrprof.dll")] static extern uint PowerDuplicateScheme(IntPtr k, ref Guid source, ref IntPtr dest);
        [DllImport("powrprof.dll")] static extern uint PowerDeleteScheme(IntPtr k, ref Guid scheme);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        const string Root = @"Software\OptimizadorPC\Energia";
        static readonly Guid Saver = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"), Cpu = new Guid("54533251-82be-4824-96c1-47b60b740d00");

        public static readonly Plan[] Plans =
        {
            new Plan { Rank = 1, Icon = "\uE945", Name = "Equilibrado", Base = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), Fps = 0, Level = 1, Detail = "El que trae Windows. Baja la fuerza cuando no haces nada y la sube al jugar.", Effect = "Gasta menos luz y calienta menos. Es suficiente para la mayoría de los juegos." },
            new Plan { Rank = 2, Icon = "\uE945", Name = "Alto rendimiento", Base = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), Fps = 1, Level = 2, Detail = "El procesador se mantiene rápido casi todo el tiempo.", Effect = "Puede quitar algún tirón. Gasta un poco más de luz." },
            new Plan { Rank = 3, Icon = "\uE945", Name = "Máximo rendimiento", Base = new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61"), Fps = 1, Level = 2, Detail = "Quita casi todas las pausas por ahorro. Windows lo trae escondido y la app lo activa.", Effect = "Se parece mucho a Alto rendimiento. Es el que más luz gasta y más calor genera." }
        };

        public static readonly PowerOption[] Options =
        {
            new PowerOption { Id = "usb", Tier = 2, Icon = "\uE88E", Name = "No apagar los puertos USB", Detail = "Windows puede dormir los USB para ahorrar.", Area = "Estabilidad", Level = 2, On = 0, Default = 1, Effect = "Evita que el mouse, el micrófono o los audífonos se corten por un instante.",
                Sub = new Guid("2a737441-1930-4402-8d77-b2bebba308a3"), Set = new Guid("48e6b7a6-50f5-4782-a5d4-53bb8f07e226") },
            new PowerOption { Id = "pcie", Tier = 2, Icon = "\uE950", Name = "Tarjeta de video y disco NVMe sin ahorro", Detail = "Mantiene despierta la conexión de esas piezas con la placa madre.", Area = "Fluidez", Level = 1, On = 0, Default = 1, Effect = "Puede quitar algún tirón al pasar de reposo a carga. Gasta un poco más de luz.",
                Sub = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20"), Set = new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5") },
            new PowerOption { Id = "cpumax", Tier = 2, Icon = "\uE9D9", Name = "Permitir el 100 % del procesador", Detail = "Quita el tope de fuerza, si algo lo había bajado.", Area = "Fluidez", Level = 1, On = 100, Default = 100, Effect = "Lo normal es que ya esté así. Solo se nota si algún programa lo había limitado.",
                Sub = Cpu, Set = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec") },
            new PowerOption { Id = "cpumin", Icon = "\uE945", Name = "Procesador siempre al máximo", Detail = "No baja la velocidad ni cuando el PC está sin hacer nada.", Area = "Fluidez", Level = 1, On = 100, Default = 5, Effect = "Ojo: sube la temperatura y el gasto de luz, y casi no se nota en los juegos. Por eso no está en ningún perfil.",
                Sub = Cpu, Set = new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c") },
            new PowerOption { Id = "suspender", Icon = "\uE708", Name = "Que el PC no se suspenda solo", Detail = "Sirve si dejas descargas, servidores o streams corriendo.", Area = "Estabilidad", Level = 1, On = 0, Default = 1800, Effect = "Ojo: el PC queda prendido hasta que tú lo apagues.",
                Sub = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), Set = new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da") }
        };

        public static Guid Active()
        {
            IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty;
            var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g;
        }

        public static string NameOf(Guid g)
        {
            uint size = 1024; var b = new StringBuilder(512);
            return PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref size) == 0 ? b.ToString() : "";
        }

        public static List<Guid> All()
        {
            var r = new List<Guid>();
            for (uint i = 0; ; i++) { Guid g = Guid.Empty; uint size = 16; if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, ref g, ref size) != 0) return r; r.Add(g); }
        }

        // 0 ahorro, 1 equilibrado u otro, 2 alto, 3 maximo
        public static int RankOf(Guid g)
        {
            if (g == Saver) return 0;
            Plan p = Plans.FirstOrDefault(x => x.Base == g);
            if (p != null) return p.Rank;
            return Regex.IsMatch(NameOf(g), "Máximo rendimiento|Ultimate Performance", RegexOptions.IgnoreCase) ? 3 : 1;
        }

        public static uint? Read(Guid scheme, PowerOption o)
        {
            uint v; Guid s = o.Sub, k = o.Set;
            return PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref s, ref k, out v) == 0 ? v : (uint?)null;
        }
        public static bool IsOn(PowerOption o) { return Read(Active(), o) == o.On; }

        public static bool Write(Guid scheme, PowerOption o, uint value)
        {
            Guid s = o.Sub, k = o.Set;
            return PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref s, ref k, value) == 0;
        }

        public static Guid Duplicate(Guid source)
        {
            IntPtr p = IntPtr.Zero;
            if (PowerDuplicateScheme(IntPtr.Zero, ref source, ref p) != 0 || p == IntPtr.Zero) return Guid.Empty;
            var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g;
        }
        public static bool Delete(Guid g) { return g != Active() && PowerDeleteScheme(IntPtr.Zero, ref g) == 0; }

        static bool Activate(Guid g) { return PowerSetActiveScheme(IntPtr.Zero, ref g) == 0 && Active() == g; }

        static void Save(string name, object value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root)) if (k.GetValue(name) == null) k.SetValue(name, value);
        }
        public static bool HasBackup() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root)) return k != null && k.ValueCount > 0; }

        public static bool Use(Plan p)
        {
            Guid now = Active();
            if (RankOf(now) == p.Rank && now != Guid.Empty && (p.Rank != 1 || now == p.Base)) return true;
            Guid g = All().FirstOrDefault(x => x == p.Base || (p.Rank == 3 && RankOf(x) == 3));
            if (g == Guid.Empty) g = Duplicate(p.Base);
            if (g == Guid.Empty) return false;
            Save("plan", now.ToString());
            return Activate(g);
        }

        public static bool Set(PowerOption o, bool on)
        {
            Guid g = Active(); string name = g + "|" + o.Id; uint? old = Read(g, o);
            if (old == null) return false;
            uint value = o.On;
            if (on) Save(name, old.Value.ToString());
            else using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root)) { value = uint.Parse(Convert.ToString(k.GetValue(name, o.Default.ToString()))); if (value == o.On) value = o.Default; k.DeleteValue(name, false); }
            return Write(g, o, value) && Activate(g);
        }

        public static bool Restore()
        {
            bool ok = true;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root))
            {
                if (k == null) return true;
                List<Guid> have = All(); Guid back = Active();
                foreach (string n in k.GetValueNames())
                {
                    string v = Convert.ToString(k.GetValue(n));
                    if (n == "plan") { if (have.Contains(new Guid(v))) back = new Guid(v); continue; }
                    string[] a = n.Split('|'); var g = new Guid(a[0]); PowerOption o = Options.FirstOrDefault(x => x.Id == a[1]);
                    if (o != null && have.Contains(g)) ok &= Write(g, o, uint.Parse(v));
                }
                ok &= Activate(back);
            }
            if (ok) Registry.CurrentUser.DeleteSubKeyTree(Root, false);
            return ok;
        }

        // Lo que falta para un perfil. Nunca baja a un plan mas lento que el actual.
        public static Plan PlanFor(int tier) { return tier >= 2 && RankOf(Active()) < tier ? Plans[tier - 1] : null; }
        public static List<PowerOption> OptionsFor(int tier) { return Options.Where(o => o.Tier > 0 && o.Tier <= tier && Read(Active(), o) != null && !IsOn(o)).ToList(); }
    }

    public partial class Ui
    {
        void BuildPower()
        {
            var p = Get<StackPanel>("PEnergia"); p.Children.Clear();
            Guid now = Power.Active(); int rank = Power.RankOf(now);
            p.Children.Add(Head("Energía", "Elige cuánta fuerza usa tu PC. Ahora usas: " + Power.NameOf(now) + ".", null));
            p.Children.Add(Section("Plan de energía"));
            foreach (Plan plan in Power.Plans)
            {
                Plan x = plan; bool on = rank == x.Rank && (x.Rank != 1 || now == x.Base);
                UIElement right = on ? (UIElement)new TextBlock { Text = "En uso", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Good } : Make("Usar este", true, async () => await PowerDo(() => Power.Use(x), "Plan " + x.Name + " activado."));
                p.Children.Add(Row(Glyph(x.Icon, on ? Good : Accent), x.Name, x.Detail, null, right, Impact("plan" + x.Rank, x.Fps, "Fluidez", x.Level, x.Effect)));
            }
            p.Children.Add(Section("Que nada se frene por ahorrar"));
            foreach (PowerOption option in Power.Options)
            {
                PowerOption o = option;
                if (Power.Read(now, o) == null || (o.On == o.Default && Power.IsOn(o))) continue; // ya viene asi: apagarlo no haria nada
                CheckBox sw = Switch(o.Name, Power.IsOn(o));
                sw.Click += async (s, e) => { bool on = sw.IsChecked == true; await PowerDo(() => Power.Set(o, on), null); };
                p.Children.Add(Row(Glyph(o.Icon, Accent), o.Name, o.Detail, o.Tier > 0 ? "Recomendado" : "A tu gusto", sw, Impact(o.Id, 0, o.Area, o.Level, o.Effect)));
            }
            TextBlock end = Text("Estos cambios se aplican al tiro, sin reiniciar, y valen para el plan en uso. Se deshacen con Volver a lo original.", 13, Muted, false);
            end.Margin = new Thickness(4, 8, 4, 0); p.Children.Add(end);
        }

        async Task PowerDo(Func<bool> action, string done)
        {
            bool ok = false; string error = "Windows no permitió el cambio.";
            try { ok = await Task.Run(action); } catch (Exception ex) { error = ex.Message; }
            pcLoaded = false; BuildPower(); SyncSwitches();
            if (!ok) await Ask("No se pudo cambiar", error, "Entendido", false);
            else if (done != null) await Ask("Listo", done, "Entendido", false);
        }

        async Task UndoAll()
        {
            List<Tweak> off = Tweaks.All.Where(Tweaks.HasBackup).ToList();
            if (off.Count > 0) await ChangeTweaks(new List<Tweak>(), off);
            if (Power.HasBackup() && await Ask("Energía", "¿Volver también al plan de energía y las opciones que tenías antes?", "Volver", true)) await PowerDo(() => Power.Restore(), "La energía quedó como antes.");
        }
    }
}
