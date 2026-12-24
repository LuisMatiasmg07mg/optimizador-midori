// Interfaz de Optimizador Midori. El diseno fijo esta en Ventana.xaml.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Optimizador Midori")]
[assembly: AssemblyVersion("3.5.0.0")]

namespace OptimizadorPC
{
    // Medidor circular
    public class Ring : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(Ring), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public double Value { get { return (double)GetValue(ValueProperty); } set { SetValue(ValueProperty, value); } }
        public Brush Color = Ui.Accent;

        public void To(double v)
        {
            BeginAnimation(ValueProperty, new DoubleAnimation(Math.Max(0, Math.Min(100, v)), TimeSpan.FromMilliseconds(400)) { EasingFunction = new CubicEase() });
        }

        protected override void OnRender(DrawingContext dc)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2 - 5;
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            dc.DrawEllipse(null, new Pen(Ui.Hex("#27272A"), 9), c, r, r);
            if (Value < 0.5) return;
            double a = Math.Min(Value, 99.99) / 100 * 2 * Math.PI;
            var g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open())
            {
                s.BeginFigure(new Point(c.X, c.Y - r), false, false);
                s.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(Color, 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
        }
    }

    public class Gauge : Border
    {
        readonly Ring ring = new Ring { Width = 104, Height = 104 };
        readonly TextBlock value = Ui.Text("…", 21, Brushes.White, true), note = Ui.Text("", 12.5, Ui.Muted, false);

        public Gauge(string title)
        {
            Background = Ui.Card; CornerRadius = new CornerRadius(14); Margin = new Thickness(6, 0, 6, 0); Padding = new Thickness(8, 14, 8, 14);
            value.HorizontalAlignment = HorizontalAlignment.Center; value.VerticalAlignment = VerticalAlignment.Center;
            var g = new Grid(); g.Children.Add(ring); g.Children.Add(value);
            TextBlock t = Ui.Text(title, 14, Brushes.White, true);
            t.HorizontalAlignment = note.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 8, 0, 2);
            Child = Ui.Stack(g, t, note);
        }

        // Verde bajo "medium", azul hasta "critical", rojo desde ahi.
        public static Brush Level(double v, double medium, double critical) { return v >= critical ? Ui.Critical : v >= medium ? Ui.Medium : Ui.Good; }

        public void Set(double pct, string text, string detail, Brush color)
        {
            ring.Color = color; ring.InvalidateVisual(); ring.To(pct); value.Text = text; note.Text = detail;
        }
    }

    public partial class Ui : Window
    {
        public static Brush Hex(string c) { var b = (Brush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }
        public static readonly Brush Accent = Hex("#F2F2F3"), Card = Hex("#151517"), Muted = Hex("#B0B0B6"), Critical = Hex("#FF5C5C"), Medium = Hex("#4DA3FF"), Good = Hex("#3DDC84"), Chip = Hex("#27272A");

        readonly FrameworkElement root;
        readonly Gauge cpu = new Gauge("Procesador"), ram = new Gauge("Memoria RAM"), gpu = new Gauge("Tarjeta de video"), disk = new Gauge("Disco C:");
        readonly Dictionary<Tweak, CheckBox> switches = new Dictionary<Tweak, CheckBox>();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly string[] pages = { "Inicio", "Perfiles", "MiPC", "Espacio", "Quitar", "Limpiar", "Energia", "Juegos", "Privacidad" };
        List<Job> jobs = new List<Job>();
        long idle0, total0;
        bool gpuBusy, syncing;
        volatile bool scanning;
        TaskCompletionSource<bool> answer;
        public bool Ready;

        T Get<T>(string name) where T : class { return (T)root.FindName(name); }
        TextBlock Label(string name) { return Get<TextBlock>(name); }
        Button Btn(string name) { return Get<Button>(name); }

        public static TextBlock Text(string text, double size, Brush color, bool bold)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = color, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }
        public static StackPanel Stack(params UIElement[] items)
        {
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            foreach (UIElement i in items) s.Children.Add(i);
            return s;
        }

        static UIElement Glyph(string glyph, Brush color)
        {
            return new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Background = Chip,
                Child = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 19, Foreground = color, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        }

        static UIElement AppIcon(string path)
        {
            try
            {
                using (System.Drawing.Icon i = System.Drawing.Icon.ExtractAssociatedIcon(path))
                    return new Image { Width = 34, Height = 34, Source = Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()) };
            }
            catch { return Glyph("\uE71D", Accent); }
        }

        // Cuadro que aparece al pasar el mouse
        static void Tip(FrameworkElement on, string title, string about, string effect)
        {
            TextBlock a = Text(about, 13, Muted, false), e = Text(effect, 13, Hex("#E0E0E3"), false);
            a.Margin = e.Margin = new Thickness(0, 5, 0, 0);
            on.ToolTip = new ToolTip { Background = Hex("#27272A"), BorderBrush = Hex("#48484D"), Padding = new Thickness(14, 11, 14, 12), MaxWidth = 330, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), HasDropShadow = false, Content = about == "" ? Stack(Text(title, 14, Brushes.White, true), e) : Stack(Text(title, 14, Brushes.White, true), a, e) };
            ToolTipService.SetInitialShowDelay(on, 150); ToolTipService.SetShowDuration(on, 30000);
        }

        // En que ayuda, cuanto (1 a 3 barras) y que se gana. Al pasar el mouse: antes y despues.
        static UIElement Impact(string area, int level, string gain, string before, string after, string effect)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0), Background = Brushes.Transparent, Cursor = Cursors.Help, HorizontalAlignment = HorizontalAlignment.Left };
            p.Children.Add(Text(area + "  ", 12.5, Muted, false));
            for (int i = 1; i <= 3; i++) p.Children.Add(new Border { Width = 14, Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 1, 3, 0), VerticalAlignment = VerticalAlignment.Center, Background = i <= level ? Good : Hex("#48484D") });
            p.Children.Add(Text("  " + gain, 13, Good, true));
            Tip(p, gain, before == "" ? "" : "Antes: " + before, "Con esto: " + after);
            TextBlock e = Text(effect, 13, Hex("#E0E0E3"), false); e.Margin = new Thickness(0, 5, 16, 0);
            return Stack(p, e);
        }

        static UIElement Impact(string id, int fps, string area, int level, string effect)
        {
            string[] x = Texts.All[id];
            if (id == "hibernar")
            {
                long size = HiberSize();
                if (size > 0) x = new[] { Engine.Size(size) + " libres en C:", "Un archivo oculto ocupa " + Engine.Size(size) + " de tu disco, aunque nunca hibernes.", x[2] };
            }
            return Impact(fps == 0 ? area : area == "Fluidez" ? "FPS y fluidez" : "FPS y " + area.ToLower(), level, x[0], x[1], x[2], effect);
        }

        static Border Row(UIElement icon, string title, string detail, string badge, UIElement right, UIElement extra = null)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ((FrameworkElement)icon).HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(icon);
            var head = new WrapPanel();
            head.Children.Add(Text(title, 15, Brushes.White, true));
            if (badge != null) head.Children.Add(new Border { Background = Chip, CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(8, 1, 0, 0), Child = Text(badge, 11.5, Muted, false) });
            TextBlock d = Text(detail, 13, Muted, false); d.Margin = new Thickness(0, 2, 16, 0);
            StackPanel text = Stack(head, d);
            if (extra != null) { text.Children.Add(extra); ((FrameworkElement)icon).VerticalAlignment = VerticalAlignment.Top; }
            Grid.SetColumn(text, 1); g.Children.Add(text);
            if (right != null) { ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(right, 2); g.Children.Add(right); }
            return new Border { Background = Card, CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 13, 16, 13), Margin = new Thickness(0, 0, 0, 8), Child = g };
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        public Ui()
        {
            Title = "Optimizador Midori"; Width = 980; Height = 780; MinWidth = 860; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Hex("#000000");
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); UseLayoutRounding = true;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ventana.xaml")) root = (FrameworkElement)XamlReader.Load(s);
            Content = root;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icono.ico"))
                    Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            catch { }
            SourceInitialized += (s, e) => { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4); };

            var gauges = Get<Panel>("Gauges");
            foreach (Gauge g in new[] { cpu, ram, gpu, disk }) gauges.Children.Add(g);
            cpu.MouseLeftButtonUp += async (s, e) => await OpenAfterburner();
            BuildTweaks("Juegos", "Juegos", "Ajustes que ayudan mientras juegas y liberan al PC. Pasa el mouse sobre lo verde para ver el antes y el después.", "Juegos", "Segundo plano");
            BuildTweaks("Privacidad", "Privacidad", "Menos datos enviados a Microsoft y menos distracciones. Pasa el mouse sobre lo verde para ver el antes y el después.", "Privacidad");

            foreach (string page in pages) { string p = page; Get<RadioButton>("Nav" + p).Checked += (s, e) => ShowPage(p); }
            Get<RadioButton>("NavInicio").IsChecked = true;

            Btn("Optimize").Click += async (s, e) => await RunJobs(jobs.Where(j => j.Suggested).ToList());
            Btn("Clean").Click += async (s, e) => await RunJobs(jobs.Where(j => j.Checked).ToList());
            Btn("Rescan").Click += async (s, e) => await Review();
            Btn("Discard").Click += (s, e) => SyncSwitches();
            Btn("ApplyTweaks").Click += async (s, e) => await ChangeTweaks(switches.Where(x => x.Value.IsChecked == true && !Tweaks.IsOn(x.Key)).Select(x => x.Key).ToList(), switches.Where(x => x.Value.IsChecked != true && Tweaks.IsOn(x.Key)).Select(x => x.Key).ToList());
            Btn("Undo").Click += async (s, e) => await UndoAll();
            Btn("OverYes").Click += (s, e) => Answer(true);
            Btn("OverNo").Click += (s, e) => Answer(false);
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && answer != null) { Answer(false); e.Handled = true; } };

            SyncSwitches();
            timer.Tick += (s, e) => { if (WindowState != WindowState.Minimized) Measure(); };
            ShowIntro();
            Closing += SayBye;
            if (Application.Current != null) Application.Current.SessionEnding += (s, e) => leaving = true;
            Loaded += async (s, e) => { Measure(); timer.Start(); Task look = LookForUpdate(); await Review(); await look; };
            Closed += (s, e) => { timer.Stop(); if (scan != null) scan.Stop = true; };
        }

        public void ShowPage(string name)
        {
            foreach (string p in pages) Get<UIElement>("P" + p).Visibility = p == name ? Visibility.Visible : Visibility.Collapsed;
            Get<RadioButton>("Nav" + name).IsChecked = true;
            Get<ScrollViewer>("Scroll").ScrollToTop();
            OnPage(name);
        }

        // ---- Ventana emergente dentro de la app
        void Answer(bool yes) { var a = answer; answer = null; Get<UIElement>("Overlay").Visibility = Visibility.Collapsed; if (a != null) a.TrySetResult(yes); }

        Task<bool> Ask(string title, string text, string yes, bool cancel)
        {
            Show(title, text, false);
            Btn("OverYes").Content = yes; Btn("OverNo").Visibility = cancel ? Visibility.Visible : Visibility.Collapsed;
            answer = new TaskCompletionSource<bool>();
            Dispatcher.BeginInvoke(new Action(() => Btn("OverYes").Focus()), DispatcherPriority.Input);
            return answer.Task;
        }

        void Show(string title, string text, bool working)
        {
            Label("OverTitle").Text = title; Label("OverText").Text = text;
            Get<UIElement>("OverBar").Visibility = working ? Visibility.Visible : Visibility.Collapsed;
            Get<UIElement>("OverButtons").Visibility = working ? Visibility.Collapsed : Visibility.Visible;
            Get<UIElement>("Overlay").Visibility = Visibility.Visible;
        }

        // ---- Medidores
        void Measure()
        {
            long i, k, u;
            Win.GetSystemTimes(out i, out k, out u);
            long total = k + u;
            if (total0 != 0 && total > total0)
            {
                double pct = Math.Max(0, 100.0 * (1 - (i - idle0) / (double)(total - total0)));
                double? temp = Engine.CpuTemp();
                cpu.Set(pct, Math.Round(pct) + " %", temp != null ? Math.Round(temp.Value) + " °C" : Engine.Afterburner() != null ? "Toca para ver °C" : pct >= 85 ? "Muy ocupado" : pct >= 50 ? "Trabajando" : "Tranquilo", temp >= 90 ? Critical : Gauge.Level(pct, 50, 85));
                CpuTip(temp != null);
            }
            idle0 = i; total0 = total;
            var m = new Win.MemStatus();
            Win.GlobalMemoryStatusEx(m);
            ram.Set(m.Load, m.Load + " %", Engine.Size((long)m.AvailPhys) + " libres", Gauge.Level(m.Load, 60, 85));
            var c = new DriveInfo("C");
            double used = 100 - 100.0 * c.AvailableFreeSpace / c.TotalSize;
            disk.Set(used, Math.Round(used) + " %", Engine.Size(c.AvailableFreeSpace) + " libres", Gauge.Level(used, 70, 85));
            if (!gpuBusy) MeasureGpu();
        }

        bool? tipState;
        void CpuTip(bool have)
        {
            if (tipState == have) return;
            tipState = have; bool can = Engine.Afterburner() != null;
            cpu.Cursor = !have && can ? Cursors.Hand : null;
            Tip(cpu, "Temperatura del procesador", have ? "La entrega MSI Afterburner mientras está abierto." : "Windows no la muestra por sí solo. La app la lee de MSI Afterburner cuando está abierto.",
                have ? "Hasta 80 °C jugando es normal. Desde 90 °C conviene revisar el disipador." : can ? "Haz clic para abrirlo. En sus opciones de monitoreo, CPU temperature debe estar activada." : "Instala MSI Afterburner si quieres verla aquí.");
        }

        async Task OpenAfterburner()
        {
            string path = Engine.Afterburner(); if (path == null || Engine.CpuTemp() != null) return;
            if (!await Ask("Ver la temperatura", "Abriré MSI Afterburner, que ya tienes instalado. Déjalo minimizado y la temperatura aparecerá aquí.\n\nWindows puede pedirte permiso.", "Abrir", true)) return;
            string error = null;
            try { Process.Start(path); } catch (Exception ex) { error = ex.Message; }
            if (error != null) await Ask("No se pudo abrir", error, "Entendido", false);
        }

        async void MeasureGpu()
        {
            gpuBusy = true;
            string[] g = await Task.Run(() => Engine.Gpu());
            double v, temp;
            double.TryParse(g[0].Replace(" %", ""), out v); double.TryParse(g[1].Replace(" °C", ""), out temp);
            // Al jugar es normal que llegue a 100 %: el rojo es solo por temperatura.
            gpu.Set(v, g[0], g[1], temp >= 85 ? Ui.Critical : Gauge.Level(v, 50, 101));
            gpuBusy = false;
        }

        // ---- Diagnostico y limpieza
        public async Task Review()
        {
            if (scanning) return;
            scanning = true; Btn("Optimize").IsEnabled = Btn("Clean").IsEnabled = Btn("Rescan").IsEnabled = false;
            List<Finding> found = await Task.Run(() => Engine.Diagnose());
            jobs = await Task.Run(() => Engine.Jobs());
            foreach (Job j in jobs) j.Suggested = j.Checked;

            var list = Get<Panel>("Issues"); list.Children.Clear();
            foreach (Finding f in found) list.Children.Add(Row(Glyph(f.Icon, f.Critical ? Critical : f.Warn ? Medium : Muted), f.Title, f.Text, null, FindingButton(f)));
            int n = found.Count(f => f.Warn);
            Label("Headline").Text = n == 0 ? "Tu PC está en orden" : n == 1 ? "Hay 1 cosa por mejorar" : "Hay " + n + " cosas por mejorar";
            string gain = Gain(jobs.Where(j => j.Suggested));
            Label("Subline").Text = gain == "" ? "No hay nada que liberar por ahora." : "Con un clic puedes liberar " + gain + ".";
            Label("IssuesTitle").Text = n == 0 ? "También puedes revisar" : "Lo que conviene arreglar";

            var mem = new Win.MemStatus(); Win.GlobalMemoryStatusEx(mem); uint ramLoad = mem.Load;
            var cards = Get<Panel>("JobList"); cards.Children.Clear();
            foreach (Job job in jobs)
            {
                Job j = job;
                CheckBox sw = Switch(j.Title, j.Checked);
                sw.Click += (s, e) => { j.Checked = sw.IsChecked == true; Totals(); };
                TextBlock amount = Text(j.Amount, 13.5, Brushes.White, false); amount.VerticalAlignment = VerticalAlignment.Center; amount.Margin = new Thickness(0, 0, 16, 0);
                cards.Children.Add(Row(j.Ram ? AppIcon(j.Path) : Glyph(j.Icon, Accent), j.Title, j.Detail, null, new StackPanel { Orientation = Orientation.Horizontal, Children = { amount, sw } }, JobImpact(j, ramLoad)));
            }
            scanning = false; Btn("Rescan").IsEnabled = true; Btn("Optimize").IsEnabled = jobs.Any(j => j.Suggested);
            Totals(); Ready = true;
            if (Get<UIElement>("PPerfiles").Visibility == Visibility.Visible) BuildProfiles();
        }

        // Cerrar apps solo ayuda de verdad cuando la RAM esta por llenarse.
        static UIElement JobImpact(Job j, uint load)
        {
            if (!j.Ram) return Impact("Espacio", j.Bytes >= 5L << 30 ? 3 : j.Bytes >= 1L << 30 ? 2 : 1, "Libera " + Engine.Size(j.Bytes), "ocupa " + Engine.Size(j.Bytes) + " de tu disco C:.", "ese espacio queda libre para juegos y archivos.", "Solo libera espacio: no cambia los FPS.");
            int size = j.Bytes >= 2L << 30 ? 3 : j.Bytes >= 1L << 30 ? 2 : 1;
            return Impact("RAM", size, "Libera " + Engine.Size(j.Bytes), j.Title + " usa " + Engine.Size(j.Bytes) + " de tu memoria.", "esa memoria queda libre. Puedes volver a abrirlo cuando quieras.", load >= 85 ? "Tu RAM está casi llena (" + load + " %): cerrarlo puede quitar tirones."
                : load >= 70 ? "Tu RAM va en " + load + " %: puede ayudar con juegos pesados." : "Tu RAM va en " + load + " %: ahora te sobra. Ciérralo si no lo estás usando.");
        }

        void Totals()
        {
            string g = Gain(jobs.Where(j => j.Checked));
            Label("CleanTotal").Text = jobs.Count == 0 ? "No hay nada que cerrar ni limpiar." : g == "" ? "Prende lo que quieras cerrar o borrar." : "Vas a liberar " + g + ".";
            Btn("Clean").IsEnabled = !scanning && jobs.Any(j => j.Checked);
        }

        static string Gain(IEnumerable<Job> list)
        {
            long r = list.Where(j => j.Ram).Sum(j => j.Bytes), d = list.Where(j => !j.Ram).Sum(j => j.Bytes);
            return (r > 0 ? Engine.Size(r) + " de RAM" : "") + (r > 0 && d > 0 ? " y " : "") + (d > 0 ? Engine.Size(d) + " de disco" : "");
        }

        CheckBox Switch(string name, bool on)
        {
            var c = new CheckBox { Style = (Style)root.FindResource("Switch"), IsChecked = on };
            AutomationProperties.SetName(c, name);
            return c;
        }

        UIElement FindingButton(Finding f)
        {
            if (f.Link == null) return null;
            var b = new Button { Style = (Style)root.FindResource("Ghost"), Content = f.Link };
            b.Click += async (s, e) =>
            {
                string error = null;
                try
                {
                    if (f.Target.StartsWith("page:")) ShowPage(f.Target.Substring(5));
                    else if (f.Target.StartsWith("copy:")) Clipboard.SetText(f.Target.Substring(5));
                    else Process.Start(f.Target);
                }
                catch (Exception ex) { error = ex.Message; }
                if (error != null) await Ask("No se pudo abrir", error, "Entendido", false);
                else if (f.Target.StartsWith("copy:")) await Ask("Dirección copiada", "1. Abre Brave y haz clic en la barra de direcciones.\n2. Pega con Ctrl + V y presiona Enter.\n3. Activa «Usar aceleración por hardware».\n4. Toca Reiniciar en Brave.", "Entendido", false);
            };
            return b;
        }

        async Task RunJobs(List<Job> todo)
        {
            if (todo.Count == 0) return;
            bool deletes = todo.Any(t => !t.Ram);
            if (!await Ask("Esto es lo que haré", string.Join("\n", todo.Select(t => "•  " + t.Name + "  (" + t.Amount + ")")) + (deletes ? "\n\nLo que se borre no se puede recuperar." : ""), "Hacerlo", true)) return;
            Show("Optimizando…", "Puede tardar unos segundos.", true);
            List<string> results = await Task.Run(() => todo.Select(t => { try { return t.Run(); } catch (Exception ex) { return t.Name + ": " + ex.Message; } }).ToList());
            await Review();
            await Ask("Listo", string.Join("\n", results), "Entendido", false);
        }

        // ---- Ajustes
        void BuildTweaks(string page, string title, string about, params string[] groups)
        {
            var p = Get<StackPanel>("P" + page);
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var pick = new Button { Style = (Style)root.FindResource("Ghost"), Content = "Prender recomendados", VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(pick, Dock.Right); top.Children.Add(pick);
            TextBlock a = Text(about, 14, Muted, false); a.Margin = new Thickness(0, 4, 16, 0);
            top.Children.Add(Stack(Text(title, 24, Brushes.White, true), a));
            p.Children.Add(top);
            pick.Click += (s, e) => { foreach (var x in switches) if (x.Key.Recommended && groups.Contains(x.Key.Group)) x.Value.IsChecked = true; };
            foreach (string group in groups)
            {
                if (groups.Length > 1) { TextBlock h = Text(group == "Juegos" ? "Mientras juegas" : group, 15, Accent, true); h.Margin = new Thickness(0, 12, 0, 8); p.Children.Add(h); }
                foreach (Tweak t in Tweaks.All.Where(x => x.Group == group))
                {
                    CheckBox sw = Switch(t.Name, false);
                    sw.Checked += (s, e) => UpdatePending(); sw.Unchecked += (s, e) => UpdatePending();
                    switches[t] = sw;
                    p.Children.Add(Row(Glyph(t.Icon, Accent), t.Name, t.Detail, t.Recommended ? "Recomendado" : "A tu gusto", sw, Impact(t.Id, t.Fps, t.Area, t.Level, t.Effect)));
                }
            }
        }

        void SyncSwitches()
        {
            syncing = true;
            foreach (var x in switches) x.Value.IsChecked = Tweaks.IsOn(x.Key);
            syncing = false; UpdatePending();
            Btn("Undo").IsEnabled = Tweaks.All.Any(Tweaks.HasBackup) || Power.HasBackup();
        }

        void UpdatePending()
        {
            if (syncing) return;
            int n = switches.Count(x => (x.Value.IsChecked == true) != Tweaks.IsOn(x.Key));
            Label("PendingText").Text = n == 1 ? "1 cambio sin aplicar" : n + " cambios sin aplicar";
            Get<UIElement>("Pending").Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        async Task ChangeTweaks(List<Tweak> on, List<Tweak> off)
        {
            if (on.Count + off.Count == 0) return;
            string text = (on.Count > 0 ? "Prender:\n" + string.Join("\n", on.Select(t => "•  " + t.Name)) : "") + (on.Count > 0 && off.Count > 0 ? "\n\n" : "") + (off.Count > 0 ? "Deshacer:\n" + string.Join("\n", off.Select(t => "•  " + t.Name)) : "");
            if (on.Concat(off).Any(t => t.Admin)) text += "\n\nWindows te pedirá permiso de administrador. Elige Sí.";
            if (!await Ask("Confirma los cambios", text, "Aplicar", true)) return;
            Show("Aplicando…", "Si aparece un aviso de Windows, elige Sí.", true);
            string result;
            try { result = await Task.Run(() => Tweaks.Change(on, off)); } catch (Exception ex) { result = ex.Message; }
            SyncSwitches();
            await Ask("Resultado", result, "Entendido", false);
        }
    }

    static class Program
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        [STAThread]
        static int Main(string[] args)
        {
            SetCurrentProcessExplicitAppUserModelID("Midori.Optimizador");
            if (args.Length == 2 && args[0] == "--ajustes") return Tweaks.RunList(args[1]);
            if (args.Length == 2 && args[0] == "--actualizado") { Updater.WaitFor(args[1]); Ui.JustUpdated = true; }
            bool first;
            using (new Mutex(true, "OptimizadorPC", out first)) 
            {
                if (!first) return 0;
                Updater.Clean();
                return new Application().Run(new Ui());
            }
        }
    }
}
