// Aviso de version nueva, descarga y animacion de los dos gatos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace OptimizadorPC
{
    public class Release { public Version Version; public string Hash, News; }

    public static class Updater
    {
        // version.txt: linea 1 version, linea 2 SHA-256 del exe, linea 3 novedades.
        public static string Base = "https://github.com/LuisMatiasmg07mg/optimizador-midori/raw/";
        const int Max = 50 * 1024 * 1024;

        public static Version Current { get { return Short(Assembly.GetExecutingAssembly().GetName().Version); } }
        static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

        static byte[] Get(string url, int limit, Action<double> progress)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            WebRequest q = WebRequest.Create(url); q.Timeout = 15000;
            var h = q as HttpWebRequest;
            if (h != null) { h.UserAgent = "OptimizadorMidori"; h.ReadWriteTimeout = 15000; }
            using (WebResponse r = q.GetResponse())
            using (Stream s = r.GetResponseStream())
            using (var m = new MemoryStream())
            {
                var b = new byte[16384]; int n;
                while ((n = s.Read(b, 0, b.Length)) > 0)
                {
                    m.Write(b, 0, n);
                    if (m.Length > limit) throw new InvalidDataException("El archivo es más grande de lo esperado.");
                    if (progress != null && r.ContentLength > 0) progress(100.0 * m.Length / r.ContentLength);
                }
                return m.ToArray();
            }
        }

        // La version nueva, o null si ya tienes la ultima o no hay internet.
        public static Release Check()
        {
            try
            {
                string[] l = Encoding.UTF8.GetString(Get(Base + "main/version.txt", 10000, null)).TrimStart('\uFEFF').Replace("\r", "").Split('\n');
                Version v;
                if (l.Length < 2 || !Regex.IsMatch(l[0].Trim(), @"^\d+\.\d+\.\d+$") || !Version.TryParse(l[0].Trim(), out v) || !Regex.IsMatch(l[1].Trim(), "^[0-9A-Fa-f]{64}$")) return null;
                return v > Current ? new Release { Version = v, Hash = l[1].Trim().ToUpperInvariant(), News = l.Length > 2 ? l[2].Trim() : "" } : null;
            }
            catch { return null; }
        }

        public static byte[] Download(Release r, Action<double> progress)
        {
            byte[] data = Get(Base + "v" + r.Version + "/Optimizador-Midori.exe", Max, progress);
            using (SHA256 sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "") != r.Hash) throw new InvalidDataException("La descarga llegó incompleta o no es la correcta. No cambié nada.");
            return data;
        }

        // Windows deja renombrar un programa abierto, pero no sobrescribirlo.
        public static string Replace(byte[] data)
        {
            string exe = Exe, next = exe + ".nueva", old = exe + ".anterior";
            File.WriteAllBytes(next, data);
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(next, exe); } catch { File.Move(old, exe); throw; }
            return exe;
        }

        public static void Clean()
        {
            foreach (string e in new[] { ".anterior", ".nueva" }) try { File.Delete(Exe + e); } catch { }
        }

        // La version nueva espera a que se cierre la anterior.
        public static void WaitFor(string pid)
        {
            int id; if (!int.TryParse(pid, out id)) return;
            try { using (Process p = Process.GetProcessById(id)) p.WaitForExit(15000); } catch { }
        }
    }

    // Un gato negro y uno blanco se persiguen alrededor del porcentaje.
    public class Cats : FrameworkElement
    {
        const double Ground = 62;
        readonly Stopwatch clock = Stopwatch.StartNew();
        static readonly Brush White = Ui.Hex("#F2F2F3"), Black = Ui.Hex("#050506");
        public double Percent;
        public double? Time; // solo para pruebas

        public Cats()
        {
            Width = Height = 270;
            Loaded += (s, e) => CompositionTarget.Rendering += Tick;
            Unloaded += (s, e) => CompositionTarget.Rendering -= Tick;
        }
        void Tick(object s, EventArgs e) { InvalidateVisual(); }

        // Dobla un dibujo plano (x a lo largo, y hacia arriba) sobre el circulo.
        static Point Bend(double x, double y) { double a = x / (Ground + 20); return new Point((Ground + y) * Math.Sin(a), -(Ground + y) * Math.Cos(a)); }

        static Geometry Line(double width, params double[] p)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(Bend(p[0], p[1]), false, false);
                for (int i = 2; i < p.Length; i += 2) c.LineTo(Bend(p[i], p[i + 1]), true, true);
            }
            return g.GetWidenedPathGeometry(new Pen(Brushes.Black, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round });
        }

        static Geometry Shape(params double[] p)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(Bend(p[0], p[1]), true, true);
                for (int i = 2; i < p.Length; i += 2) c.LineTo(Bend(p[i], p[i + 1]), true, true);
            }
            return g;
        }

        static double[] Curve(double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
        {
            var r = new List<double>();
            for (int i = 0; i <= 12; i++)
            {
                double t = i / 12.0, u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                r.Add(a * x0 + b * x1 + c * x2 + d * x3); r.Add(a * y0 + b * y1 + c * y2 + d * y3);
            }
            return r.ToArray();
        }

        static void Cat(DrawingContext dc, double t, bool white)
        {
            double run = t * 2 * Math.PI * 2.4, hop = 1.5 * Math.Sin(run * 2), sway = 5 * Math.Sin(run);
            var parts = new List<Geometry>();
            parts.Add(Line(21, Curve(-21, 26 + hop, -8, 30 + hop, 6, 28 + hop, 21, 28 + hop)));
            foreach (double[] leg in new[] { new[] { -23.0, 0 }, new[] { -16, 2.2 }, new[] { 16, 3.4 }, new[] { 23, 5.4 } })
            {
                double swing = Math.Sin(run + leg[1]), lift = Math.Max(0, Math.Cos(run + leg[1])) * 6;
                parts.Add(Line(6.5, leg[0], 21 + hop, leg[0] + swing * 6 - 2, 12 + lift / 2, leg[0] + swing * 12, 4 + lift));
            }
            parts.Add(Line(6, Curve(-27, 31 + hop, -41, 32 + hop, -43, 44 + sway, -51, 50 + sway)));
            parts.Add(Line(15, 17, 29 + hop, 26, 33 + hop, 35, 37 + hop));
            Point head = Bend(36, 39 + hop);
            parts.Add(new EllipseGeometry(head, 13.5, 12.5));
            parts.Add(Shape(25, 44 + hop, 26, 58 + hop, 36, 50 + hop));
            parts.Add(Shape(35, 50 + hop, 44, 57 + hop, 47, 42 + hop));
            Geometry all = parts[0];
            for (int i = 1; i < parts.Count; i++) all = Geometry.Combine(all, parts[i], GeometryCombineMode.Union, null);
            dc.DrawGeometry(white ? White : Black, white ? null : new Pen(White, 2) { LineJoin = PenLineJoin.Round }, all);
            dc.DrawEllipse(white ? Black : White, null, Bend(41, 41 + hop), 2.3, 2.3);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double t = Time ?? clock.Elapsed.TotalSeconds;
            dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
            dc.DrawEllipse(null, new Pen(Ui.Chip, 7), new Point(), 54, 54);
            double a = Math.Min(Percent, 99.99) / 100 * 2 * Math.PI;
            if (Percent >= 0.5)
            {
                var g = new StreamGeometry();
                using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(0, -54), false, false); c.ArcTo(new Point(54 * Math.Sin(a), -54 * Math.Cos(a)), new Size(54, 54), 0, a > Math.PI, SweepDirection.Clockwise, true, false); }
                dc.DrawGeometry(null, new Pen(Ui.Good, 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
            }
            double turn = t * 360 / 2.8;
            dc.PushTransform(new RotateTransform(turn % 360)); Cat(dc, t, false); dc.Pop();
            dc.PushTransform(new RotateTransform((turn + 180) % 360)); Cat(dc, t + 0.13, true); dc.Pop();
            dc.Pop();
        }
    }

    public partial class Ui
    {
        public static bool JustUpdated, Intro = true;

        // Los gatos al abrir. Dura poco, no frena la revision del PC y se salta con un clic.
        void ShowIntro()
        {
            if (!Intro) return;
            ImageSource eye = Icon; var frame = Icon as BitmapFrame;
            if (frame != null && frame.Decoder != null) eye = frame.Decoder.Frames.OrderByDescending(x => x.PixelWidth).First();
            var logo = new Image { Source = eye, Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var middle = new Grid(); middle.Children.Add(new Cats()); middle.Children.Add(logo);
            TextBlock name = Text("Optimizador Midori", 24, Brushes.White, true); name.HorizontalAlignment = HorizontalAlignment.Center; name.Margin = new Thickness(0, 14, 0, 0);
            var cover = new Border { Background = Hex("#000000"), Child = Stack(new Viewbox { Width = 380, Height = 380, Child = middle }, name) };
            Grid.SetColumnSpan(cover, 2); ((Grid)root).Children.Add(cover);
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(350)) { BeginTime = TimeSpan.FromMilliseconds(2300) };
            fade.Completed += (s, e) => ((Grid)root).Children.Remove(cover);
            cover.BeginAnimation(OpacityProperty, fade);
            cover.MouseLeftButtonDown += (s, e) => ((Grid)root).Children.Remove(cover);
        }

        bool updating;

        async Task LookForUpdate()
        {
            Label("VersionText").Text = "Versión " + Updater.Current;
            if (JustUpdated) await Ask("Actualización lista", "Ya tienes la versión " + Updater.Current + ". Tus ajustes siguen igual.", "Entendido", false);
            Release r = await Task.Run(() => Updater.Check());
            if (r == null) return;
            Border row = Row(Glyph("\uE896", Good), "Hay una versión nueva: " + r.Version, r.News == "" ? "Se descarga y se abre sola. Tus ajustes no cambian." : r.News, null, Make("Actualizar", true, async () => await Update(r)));
            row.BorderBrush = Good; row.BorderThickness = new Thickness(1); row.Margin = new Thickness(0, 0, 0, 16);
            Get<StackPanel>("PInicio").Children.Insert(0, row);
        }

        async Task Update(Release r)
        {
            if (updating) return;
            updating = true;
            var cats = new Cats();
            TextBlock number = Text("0 %", 24, Brushes.White, true), title = Text("Actualizando a la versión " + r.Version, 20, Brushes.White, true), state = Text("Descargando…", 14, Muted, false);
            number.HorizontalAlignment = title.HorizontalAlignment = state.HorizontalAlignment = HorizontalAlignment.Center;
            number.VerticalAlignment = VerticalAlignment.Center; title.Margin = new Thickness(0, 14, 0, 4);
            var middle = new Grid(); middle.Children.Add(cats); middle.Children.Add(number);
            var cover = new Border { Background = Hex("#F2000000"), Child = Stack(new Viewbox { Width = 380, Height = 380, Child = middle }, title, state) };
            Grid.SetColumnSpan(cover, 2); ((Grid)root).Children.Add(cover);

            double real = 0; string error = null, exe = null;
            Task<byte[]> work = Task.Run(() => Updater.Download(r, p => real = p));
            // La descarga es muy corta: el numero nunca se adelanta a ella, pero sube suave para que se alcance a ver.
            Stopwatch clock = Stopwatch.StartNew();
            double shown = 0;
            while (shown < 100 && !work.IsFaulted)
            {
                await Task.Delay(30);
                shown = Math.Max(shown, Math.Min(work.IsCompleted ? 100 : Math.Min(real, 99), clock.Elapsed.TotalSeconds / 4 * 100));
                cats.Percent = shown; number.Text = Math.Floor(shown) + " %";
            }
            try
            {
                byte[] data = await work;
                state.Text = "Instalando…";
                exe = await Task.Run(() => Updater.Replace(data));
                state.Text = "¡Listo! Abriendo la versión nueva…";
                await Task.Delay(900);
                Process.Start(new ProcessStartInfo(exe, "--actualizado " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            }
            catch (UnauthorizedAccessException) { error = "Windows no deja cambiar archivos en esta carpeta. Mueve la app al Escritorio y prueba otra vez."; }
            catch (WebException) { error = "Se cortó la descarga. Revisa tu internet y prueba otra vez."; }
            catch (Exception ex) { error = ex.Message; }
            if (error == null) { Close(); return; }
            ((Grid)root).Children.Remove(cover); updating = false;
            await Ask(exe == null ? "No se pudo actualizar" : "Ya está instalada", exe == null ? error + "\n\nTu versión actual sigue funcionando." : "Cierra la app y ábrela otra vez para usar la versión nueva.", "Entendido", false);
        }
    }
}
