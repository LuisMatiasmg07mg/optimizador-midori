// Paginas Perfiles, Mi PC, Espacio y Quitar programas.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace OptimizadorPC
{
    public class Profile
    {
        public int Tier;
        public string Icon, Name, For, Note;
        public static readonly Profile[] All =
        {
            new Profile { Tier = 1, Icon = "\uE73E", Name = "Básico", For = "Quita lo que casi nadie usa. No notarás nada raro en Windows.", Note = "Para empezar o para un PC de la familia." },
            new Profile { Tier = 2, Icon = "\uE7FC", Name = "Equilibrado", For = "Todo lo del Básico, y además menos programas de fondo, más espacio en C:, menús más rápidos y sin funciones de IA que registran tu pantalla.", Note = "El que recomiendo para jugar y usar el PC a diario." },
            new Profile { Tier = 3, Icon = "\uE945", Name = "Experto", For = "Todo lo anterior, y además quita efectos visuales y le da más prioridad al juego que tienes delante.", Note = "Windows se verá más simple: sin transparencias ni animaciones." }
        };
        public List<Tweak> Items { get { return Tweaks.All.Where(t => t.Tier > 0 && t.Tier <= Tier).ToList(); } }
        public List<Tweak> Missing { get { return Items.Where(t => !Tweaks.IsOn(t)).ToList(); } }
    }

    public partial class Ui
    {
        bool pcLoaded, appsBusy, appsStale = true;
        DiskScan scan;
        List<Installed> desktop = new List<Installed>(), store = new List<Installed>();
        public bool PcReady, AppsReady, DiskReady;

        void OnPage(string p)
        {
            if (p == "Perfiles") BuildProfiles();
            else if (p == "Energia") BuildPower();
            else if (p == "MiPC" && !pcLoaded) { pcLoaded = true; LoadPc(); }
            else if (p == "Espacio" && Get<Panel>("PEspacio").Children.Count == 0) BuildDrives();
            else if (p == "Quitar" && appsStale) LoadApps();
        }

        static UIElement Head(string title, string about, UIElement right)
        {
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            if (right != null) { ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(right, Dock.Right); top.Children.Add(right); }
            TextBlock a = Text(about, 14, Muted, false); a.Margin = new Thickness(0, 4, 16, 0);
            top.Children.Add(Stack(Text(title, 24, Brushes.White, true), a));
            return top;
        }

        static TextBlock Section(string text) { TextBlock t = Text(text, 17, Brushes.White, true); t.Margin = new Thickness(0, 14, 0, 10); return t; }

        Button Make(string text, bool primary, Action click)
        {
            var b = new Button { Content = text, Style = (Style)root.FindResource(primary ? "Primary" : "Ghost"), Margin = new Thickness(8, 0, 0, 0) };
            if (primary) b.Padding = new Thickness(18, 8, 18, 8);
            b.Click += (s, e) => click();
            return b;
        }

        static StackPanel Side(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (UIElement i in items) if (i != null) p.Children.Add(i);
            return p;
        }

        static TextBlock Amount(string t) { TextBlock a = Text(t, 14, Brushes.White, true); a.VerticalAlignment = VerticalAlignment.Center; a.Margin = new Thickness(0, 0, 6, 0); return a; }

        static UIElement Bar(double pct, Brush color)
        {
            pct = Math.Max(0.5, Math.Min(100, pct));
            var g = new Grid { Height = 6, Margin = new Thickness(0, 8, 16, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(pct, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100.001 - pct, GridUnitType.Star) });
            var back = new Border { CornerRadius = new CornerRadius(3), Background = Chip }; Grid.SetColumnSpan(back, 2);
            g.Children.Add(back); g.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = color });
            return g;
        }

        // ---- Perfiles
        public void BuildProfiles()
        {
            var p = Get<StackPanel>("PPerfiles"); p.Children.Clear();
            p.Children.Add(Head("Perfiles", "Elige uno y la app hace todo junto: aplica sus ajustes, sube el plan de energía, cierra lo que está de fondo y limpia temporales. Los ajustes se deshacen con Volver a lo original.", null));
            foreach (Profile profile in Profile.All)
            {
                Profile f = profile;
                List<Tweak> miss = f.Missing; int total = f.Items.Count;
                var bars = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 8, 0) };
                List<Tweak> all = Profile.All[2].Items;
                Func<Tweak, bool> isFps = x => x.Fps > 0, isSmooth = x => x.Group == "Segundo plano" || x.Id == "animaciones", isPriv = x => x.Group == "Privacidad";
                long hiber = HiberSize(), temp = jobs.Where(j => j.Suggested && !j.Ram).Sum(j => j.Bytes), space = temp + (f.Items.Any(x => x.Id == "hibernar") ? hiber : 0);
                const string scale = " 10 es lo máximo que esta app puede hacer.";
                bars.Children.Add(Points("FPS", Score(f.Items.Count(isFps), all.Count(isFps)), "Ajustes que ayudan en los juegos." + scale + " No son FPS extra: se nota más en menos tirones.", Names(f.Items.Where(isFps))));
                bars.Children.Add(Points("Fluidez", Score(f.Items.Count(isSmooth), all.Count(isSmooth)), "Quita tareas, esperas y avisos de Windows." + scale, Names(f.Items.Where(isSmooth))));
                bars.Children.Add(Points("Privacidad", Score(f.Items.Count(isPriv), all.Count(isPriv)), "Menos datos tuyos guardados o enviados a Microsoft." + scale, Names(f.Items.Where(isPriv))));
                bars.Children.Add(Points("Espacio", Score(space, temp + hiber), "Lo que libera en tu disco, medido en tu PC." + scale, space == 0 ? "No hay nada que liberar." : (space > temp ? "•  Hibernación: " + Engine.Size(hiber) + "\n" : "") + "•  Temporales e informes: " + Engine.Size(temp)));
                TextBlock note = Text(f.Note, 13, Hex("#E0E0E3"), false); note.Margin = new Thickness(0, 2, 16, 0);
                TextBlock state = Text(miss.Count == 0 ? "Ya tienes sus " + total + " ajustes" : "Tienes " + (total - miss.Count) + " de " + total + " ajustes", 13, miss.Count == 0 ? Good : Muted, true); state.Margin = new Thickness(0, 10, 0, 0);
                StackPanel progress = Stack(state, Bar(100.0 * (total - miss.Count) / total, Good)); progress.Background = Brushes.Transparent;
                Tip(progress, miss.Count == 0 ? "Perfil completo" : miss.Count == 1 ? "Te falta 1 ajuste" : "Te faltan " + miss.Count + " ajustes", "La barra larga muestra cuántos ajustes de este perfil ya tienes puestos.", miss.Count == 0 ? "No hay nada pendiente." : string.Join("\n", miss.Select(x => "•  " + x.Name)));
                Button b = Make(miss.Count == 0 ? "Repasar" : "Aplicar perfil", miss.Count > 0, async () => await ApplyProfile(f));
                p.Children.Add(Row(Glyph(f.Icon, Accent), f.Name, f.For, f.Tier == 2 ? "Recomendado" : null, b, Stack(bars, note, progress)));
            }
            TextBlock end = Text("10/10 es lo m\u00E1ximo que esta app puede hacer, no FPS extra. Pasa el mouse sobre cada barra para ver qué incluye. ✓ es lo que ya tienes. Equilibrado y Experto también mejoran la energía. Ningún perfil toca Defender, las actualizaciones ni la seguridad de Windows. La impresora, los widgets con el clima y la ubicación quedan fuera de los perfiles: se apagan a mano en Juegos y Privacidad.", 13, Muted, false);
            end.Margin = new Thickness(4, 8, 4, 0); p.Children.Add(end);
        }

        static string Names(IEnumerable<Tweak> list) { return string.Join("\n", list.Select(x => (Tweaks.IsOn(x) ? "✓  " : "•  ") + x.Name)); }

        static long HiberSize()
        {
            try { return new DirectoryInfo(@"C:\").GetFiles("hiberfil.sys").Sum(x => x.Length); } catch { return 0; }
        }

        // Puntaje de 1 a 10 comparado con todo lo que la app puede hacer
        static int Score(double part, double total) { return total <= 0 || part <= 0 ? 0 : Math.Max(1, (int)Math.Round(10 * part / total, MidpointRounding.AwayFromZero)); }

        static UIElement Points(string name, int score, string about, string detail)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Help };
            TextBlock n = Text(name, 12.5, Muted, false); n.Width = 66; p.Children.Add(n);
            for (int i = 1; i <= 10; i++) p.Children.Add(new Border { Width = 9, Height = 7, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 1, 3, 0), VerticalAlignment = VerticalAlignment.Center, Background = i <= score ? Good : Hex("#48484D") });
            p.Children.Add(Text("  " + score + "/10", 12.5, Brushes.White, true));
            Tip(p, name + ": " + score + " de 10", about, detail);
            return p;
        }

        async Task ApplyProfile(Profile f)
        {
            if (scanning) await Task.Run(() => { while (scanning) System.Threading.Thread.Sleep(100); });
            List<Tweak> miss = f.Missing; List<Job> todo = jobs.Where(j => j.Suggested).ToList();
            Plan plan = Power.PlanFor(f.Tier); List<PowerOption> energy = Power.OptionsFor(f.Tier);
            if (miss.Count + todo.Count + energy.Count == 0 && plan == null) { await Ask("Todo al día", "Ya tienes todos los ajustes de " + f.Name + " y no hay nada que limpiar.", "Entendido", false); return; }
            string text = miss.Count > 0 ? "Ajustes nuevos:\n" + string.Join("\n", miss.Select(t => "•  " + t.Name)) : "Los ajustes ya están puestos.";
            if (plan != null || energy.Count > 0) text += "\n\nEnergía:" + (plan != null ? "\n•  Plan " + plan.Name : "") + string.Concat(energy.Select(o => "\n•  " + o.Name));
            if (todo.Count > 0) text += "\n\nLimpieza:\n" + string.Join("\n", todo.Select(j => "•  " + j.Name + "  (" + j.Amount + ")"));
            if (todo.Any(j => !j.Ram)) text += "\n\nLos ajustes se pueden deshacer. Los archivos borrados, no.";
            if (miss.Any(t => t.Admin)) text += "\n\nWindows te pedirá permiso de administrador. Elige Sí.";
            if (!await Ask("Perfil " + f.Name, text, "Aplicar", true)) return;
            Show("Aplicando " + f.Name + "…", "Si aparece un aviso de Windows, elige Sí.", true);
            string result = "";
            try { if (miss.Count > 0) result = await Task.Run(() => Tweaks.Change(miss, new List<Tweak>())); } catch (Exception ex) { result = ex.Message; }
            if (plan != null || energy.Count > 0)
            {
                bool ok = false;
                try { ok = await Task.Run(() => (plan == null || Power.Use(plan)) & Power.OptionsFor(f.Tier).Select(o => Power.Set(o, true)).ToList().All(x => x)); } catch { }
                result = (ok ? "✓  Energía lista" : "✗  Energía: no se pudo cambiar todo") + "\n" + result; pcLoaded = false;
            }
            List<string> cleaned = await Task.Run(() => todo.Select(t => { try { return t.Run(); } catch (Exception ex) { return t.Name + ": " + ex.Message; } }).ToList());
            SyncSwitches(); BuildProfiles();
            await Review();
            await Ask("Resultado", (cleaned.Count > 0 ? string.Join("\n", cleaned) + "\n\n" : "") + result, "Entendido", false);
        }

        // ---- Mi PC
        async void LoadPc()
        {
            var p = Get<StackPanel>("PMiPC"); p.Children.Clear();
            p.Children.Add(Head("Mi PC", "Tus piezas y qué tan bien están para jugar.", null));
            TextBlock wait = Text("Reconociendo tus piezas…", 14, Muted, false); p.Children.Add(wait);
            List<Part> parts;
            try { parts = await Task.Run(() => Hardware.Read()); } catch (Exception ex) { wait.Text = "No se pudo leer: " + ex.Message; pcLoaded = false; return; }
            p.Children.Remove(wait);
            foreach (Part x in parts)
            {
                TextBlock v = Text(x.Verdict, 13, Hex("#E0E0E3"), false); v.Margin = new Thickness(0, 6, 16, 0);
                Brush c = x.Level == 2 ? Critical : x.Level == 1 ? Medium : Good;
                p.Children.Add(Row(Glyph(x.Icon, c), x.Name, x.Detail, x.Kind, Amount(x.Level == 2 ? "Atención" : x.Level == 1 ? "Mejorable" : "Bien"), v));
            }
            PcReady = true;
        }

        // ---- Espacio
        void BuildDrives()
        {
            var p = Get<StackPanel>("PEspacio"); p.Children.Clear();
            p.Children.Add(Head("Espacio", "Mira qué carpetas y archivos ocupan más. Esta página solo muestra: no borra nada.", null));
            foreach (DriveInfo drive in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
            {
                string rootPath = drive.Name; double used = 100 - 100.0 * drive.AvailableFreeSpace / drive.TotalSize;
                p.Children.Add(Row(Glyph("\uEDA2", Gauge.Level(used, 70, 85)), "Disco " + rootPath.Substring(0, 2), Engine.Size(drive.AvailableFreeSpace) + " libres de " + Engine.Size(drive.TotalSize), Math.Round(used) + " % lleno",
                    Make("Analizar", true, () => ScanDisk(rootPath)), Bar(used, Gauge.Level(used, 70, 85))));
            }
        }

        public async void ScanDisk(string path)
        {
            if (scan != null) scan.Stop = true;
            DiskReady = false;
            var s = scan = new DiskScan();
            BuildDrives();
            var p = Get<StackPanel>("PEspacio");
            TextBlock wait = Text("Analizando…", 15, Brushes.White, true); wait.Margin = new Thickness(4, 12, 0, 8); p.Children.Add(wait);
            var d = new DriveInfo(path.Substring(0, 1)); double used = d.TotalSize - d.AvailableFreeSpace;
            var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            tick.Tick += (x, e) => wait.Text = "Analizando " + path.Substring(0, 2) + "  " + Math.Min(99, Math.Round(100 * System.Threading.Interlocked.Read(ref s.Seen) / used)) + " %";
            tick.Start();
            Node n = null; string error = null;
            try { n = await Task.Run(() => s.Run(path)); } catch (Exception ex) { error = ex.Message; }
            tick.Stop();
            if (s != scan || s.Stop) return;
            if (n == null) { wait.Text = "No se pudo analizar: " + error; return; }
            ShowNode(n, s); DiskReady = true;
        }

        public void ShowNode(Node n, DiskScan s)
        {
            BuildDrives();
            var p = Get<StackPanel>("PEspacio");
            Node up = n.Parent;
            var line = new DockPanel { Margin = new Thickness(0, 14, 0, 10) };
            StackPanel side = Side(up == null ? null : Make("Volver atrás", false, () => ShowNode(up, s)), Make("Abrir carpeta", false, () => Open(n.Path, false)));
            DockPanel.SetDock(side, Dock.Right); line.Children.Add(side);
            line.Children.Add(Stack(Text(n.Path, 17, Brushes.White, true), Text(Engine.Size(n.Size) + " en total", 13, Muted, false)));
            p.Children.Add(line);
            foreach (Node child in n.Dirs.Take(12))
            {
                Node c = child;
                p.Children.Add(Row(Glyph("\uE8B7", Accent), c.Name, DiskScan.Note(c), null, Side(Amount(Engine.Size(c.Size)), c.Dirs.Count > 0 ? Make("Entrar", false, () => ShowNode(c, s)) : Make("Abrir", false, () => Open(c.Path, false))), Bar(100.0 * c.Size / Math.Max(1, n.Size), Medium)));
            }
            long rest = n.Size - n.Dirs.Take(12).Sum(c => c.Size);
            if (rest > 10L << 20) p.Children.Add(Row(Glyph("\uE8A5", Muted), "Todo lo demás", "Archivos sueltos y carpetas más chicas.", null, Amount(Engine.Size(rest)), Bar(100.0 * rest / Math.Max(1, n.Size), Muted)));
            var big = s.Big.Where(b => b.Key.StartsWith(n.Path.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)).OrderByDescending(b => b.Value).Take(10).ToList();
            if (big.Count > 0)
            {
                p.Children.Add(Section("Los archivos más grandes aquí"));
                foreach (var file in big)
                {
                    string f = file.Key, name = Path.GetFileName(f), sys = name.Equals("hiberfil.sys", StringComparison.OrdinalIgnoreCase) ? "Es la hibernación. No lo borres a mano: apágala en Juegos, Segundo plano."
                        : name.Equals("pagefile.sys", StringComparison.OrdinalIgnoreCase) || name.Equals("swapfile.sys", StringComparison.OrdinalIgnoreCase) ? "Memoria de apoyo de Windows. No lo borres." : null;
                    p.Children.Add(Row(Glyph("\uE8A5", sys != null ? Muted : Accent), name, sys ?? Path.GetDirectoryName(f), sys != null ? "Windows" : null, Side(Amount(Engine.Size(file.Value)), sys != null ? null : Make("Ver", false, () => Open(f, true)))));
                }
            }
            TextBlock note = Text("Los tamaños son aproximados. Windows protege algunas carpetas y esas no se cuentan. Antes de borrar algo que no reconozcas, búscalo o pregunta.", 13, Muted, false); note.Margin = new Thickness(4, 8, 4, 0);
            p.Children.Add(note);
        }

        async void Open(string path, bool select)
        {
            string error = null;
            try { Process.Start("explorer.exe", (select ? "/select," : "") + "\"" + path + "\""); } catch (Exception ex) { error = ex.Message; }
            if (error != null) await Ask("No se pudo abrir", error, "Entendido", false);
        }

        // ---- Quitar programas
        public async void LoadApps()
        {
            if (appsBusy) return;
            appsBusy = true; appsStale = false; AppsReady = false;
            var p = Get<StackPanel>("PQuitar"); p.Children.Clear();
            p.Children.Add(Head("Quitar programas", "Buscando lo que tienes instalado…", null));
            try
            {
                desktop = await Task.Run(() => Programs.Desktop());
                store = await Task.Run(() => Programs.Store());
                await Task.Run(() => Programs.Measure(desktop.Where(x => !Programs.IsPart(x))));
            }
            catch (Exception ex) { p.Children.Add(Text("Falta parte de la lista: " + ex.Message, 13, Muted, false)); }
            ShowApps(); appsBusy = false; AppsReady = true;
        }

        void ShowApps()
        {
            var p = Get<StackPanel>("PQuitar"); p.Children.Clear();
            List<Installed> list = desktop.Where(x => !Programs.IsPart(x)).OrderByDescending(x => x.Bytes).ToList();
            int hidden = desktop.Count - list.Count;
            p.Children.Add(Head("Quitar programas", "Ordenados por lo que ocupan. Oculté " + hidden + " componentes, como drivers y Vanguard, porque otros programas o tus juegos los necesitan.", Make("Actualizar", false, () => LoadApps())));

            if (store.Count > 0)
            {
                List<Installed> rec = store.Where(x => x.Recommended).ToList();
                p.Children.Add(Section("Apps que trae Windows"));
                if (rec.Count > 1) p.Children.Add(Row(Glyph("\uE74D", Medium), "Quitar las " + rec.Count + " recomendadas", string.Join(", ", rec.Select(x => x.Name)), "Recomendado", Make("Quitar todas", true, async () => await RemoveStore(rec))));
                foreach (Installed app in store) { Installed a = app; p.Children.Add(Row(Glyph("\uE71D", Accent), a.Name, a.Detail, a.Recommended ? "Recomendado" : "A tu gusto", Make("Quitar", false, async () => await RemoveStore(new List<Installed> { a })))); }
            }

            p.Children.Add(Section("Tus programas y juegos"));
            var box = new TextBox { FontSize = 14, Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 10), Background = Card, Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Hex("#48484D") };
            System.Windows.Automation.AutomationProperties.SetName(box, "Buscar programa");
            TextBlock hint = Text("Buscar programa", 14, Muted, false); hint.IsHitTestVisible = false; hint.Margin = new Thickness(15, 10, 0, 0);
            var field = new Grid(); field.Children.Add(box); field.Children.Add(hint); p.Children.Add(field);
            var rows = new List<KeyValuePair<string, Border>>();
            long top = Math.Max(1, list.Count > 0 ? list[0].Bytes : 1);
            foreach (Installed app in list)
            {
                Installed a = app;
                Border r = Row(File.Exists(a.IconPath) ? AppIcon(a.IconPath) : Glyph("\uE71D", Accent), a.Name, a.Detail ?? (string.IsNullOrEmpty(a.Publisher) ? "Sin autor indicado" : a.Publisher), null,
                    Side(Amount(a.Bytes > 0 ? Engine.Size(a.Bytes) : "Sin dato"), Make("Desinstalar", false, async () => await Uninstall(a))), a.Bytes > 0 ? Bar(100.0 * a.Bytes / top, Medium) : null);
                rows.Add(new KeyValuePair<string, Border>(a.Name, r)); p.Children.Add(r);
            }
            box.TextChanged += (s, e) =>
            {
                hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed;
                foreach (var r in rows) r.Value.Visibility = r.Key.IndexOf(box.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0 ? Visibility.Visible : Visibility.Collapsed;
            };
        }

        async Task RemoveStore(List<Installed> list)
        {
            if (!await Ask(list.Count == 1 ? "Quitar " + list[0].Name : "Quitar " + list.Count + " apps", string.Join("\n", list.Select(a => "•  " + a.Name + ": " + a.Detail)) + "\n\nSe quitan de tu usuario junto con sus datos. Puedes volver a instalarlas desde Microsoft Store.", "Quitar", true)) return;
            Show("Quitando…", "Puede tardar unos segundos por app.", true);
            List<string> res = await Task.Run(() => list.Select(a => (Programs.RemoveStore(a) ? "✓  " : "✗  No se pudo: ") + a.Name).ToList());
            LoadApps();
            await Ask("Resultado", string.Join("\n", res), "Entendido", false);
        }

        async Task Uninstall(Installed a)
        {
            if (!await Ask("Desinstalar " + a.Name, "Se abrirá el desinstalador del propio programa, y ahí confirmas." + (a.Bytes > 0 ? "\n\nLiberarías cerca de " + Engine.Size(a.Bytes) + "." : "") + "\n\nSi es un juego, revisa antes que tus partidas estén guardadas en la nube.", "Abrir desinstalador", true)) return;
            string error = null;
            try { Programs.OpenUninstaller(a); } catch (Exception ex) { error = ex.Message; }
            if (error != null) await Ask("No se pudo abrir", error, "Entendido", false);
            else await Ask("Desinstalador abierto", "Cuando termine, toca Actualizar para ver la lista al día.", "Entendido", false);
        }
    }
}
