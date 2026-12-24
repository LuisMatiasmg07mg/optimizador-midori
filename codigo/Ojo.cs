// Un ojo de gato que se abre, mira a los lados, pestañea y se cierra. De el sale humo negro que se traga la luz. Todo en blanco y negro.
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace OptimizadorPC
{
    public class Eye : FrameworkElement
    {
        const double Iris = 92, Ring = 215;
        readonly Stopwatch clock = Stopwatch.StartNew();
        TimeSpan last;
        double shown, leaveAt = -1;
        public double Percent = -1;  // desde 0: dibuja alrededor el circulo de avance
        public double? Time;         // solo para pruebas
        public double Skip;          // parte con el ojo ya abierto
        public bool Leaving;         // al cerrar: el ojo se cierra

        static T Freeze<T>(T x) where T : Freezable { x.Freeze(); return x; }
        static Color C(string c) { return (Color)ColorConverter.ConvertFromString(c); }
        static Pen Line(string color, double width) { return Freeze(new Pen(Ui.Hex(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }); }
        static readonly Brush Deep = Ui.Hex("#0A0A0A"), Snow = Ui.Hex("#FFFFFF");
        static readonly Brush IrisFill = Freeze(new RadialGradientBrush { GradientStops = { new GradientStop(C("#FFFFFF"), 0), new GradientStop(C("#F2F2F2"), 0.5), new GradientStop(C("#A6A6A6"), 0.86), new GradientStop(C("#3A3A3A"), 1) } });
        static readonly Pen Fiber = Line("#38000000", 1.3), Shade = Line("#58000000", 26), Shade2 = Line("#58000000", 58), Track = Line("#2A2A2A", 6), Done = Line("#FFFFFF", 6);
        static readonly Pen Under = Line("#8A8A8A", 2.5);
        const int Levels = 24; // brochas suaves ya hechas, de transparente a fuerte
        static readonly Brush[] Dark = Soft(0, 1), Mist = Soft(190, 0.8), Wave = Soft(0, 0.95, true);
        static Brush[] Soft(byte gray, double max, bool ring = false)
        {
            var all = new Brush[Levels + 1];
            for (int i = 0; i <= Levels; i++)
            {
                var g = new RadialGradientBrush(); double a = 255 * max * i / Levels;
                for (int k = 0; k <= 8; k++)
                {
                    double r = k / 8.0, f = ring ? Math.Pow(Math.Sin(Math.PI * r), 2) * r : (1 - r) * (1 - r) * (1 + 2 * r);
                    g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a * f), gray, gray, gray), r));
                }
                all[i] = Freeze(g);
            }
            return all;
        }
        static void Puff(DrawingContext dc, Brush[] b, double force, double x, double y, double rx, double ry)
        {
            int i = (int)Math.Round(Math.Max(0, Math.Min(1, force)) * Levels);
            if (i > 0) dc.DrawEllipse(b[i], null, new Point(x, y), rx, ry);
        }
        static double Rand(int i, int k) { double v = Math.Sin(i * 127.1 + k * 311.7) * 43758.5453; return v - Math.Floor(v); }

        // Niebla palida y humo negro que sale del ojo girando y se la va tragando.
        static void Darkness(DrawingContext dc, double t, double open, double power, double x, double y)
        {
            Puff(dc, Mist, power * (0.35 + 0.65 * open) * (0.94 + 0.06 * Math.Sin(t * 1.9)), x * 26, y * 10, 430, 330);
            for (int i = 0; i < 44; i++)
            {
                double p = t / (3.2 + 1.6 * Rand(i, 1)) + Rand(i, 2); p -= Math.Floor(p);
                double a = i * 2.399 + p * 1.3, far = 60 + 330 * p, size = 55 + 120 * p, force = Math.Sin(Math.PI * p) * power;
                Puff(dc, i % 4 == 0 ? Mist : Dark, force * (i % 4 == 0 ? 0.4 : 0.75), far * 1.25 * Math.Cos(a), far * 0.85 * Math.Sin(a) - 30 * p, size * 1.2, size);
            }
            Puff(dc, Dark, power, 0, 0, 250, 165); // cuenca del ojo
            Puff(dc, Dark, power, 0, 0, 210, 130);
        }

        static readonly Geometry Fibers = MakeFibers();
        public static readonly Brush Night = Freeze(new RadialGradientBrush { Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.7, RadiusY = 0.7, GradientStops = { new GradientStop(C("#0A0A0A"), 0), new GradientStop(C("#000000"), 1) } });

        static Geometry MakeFibers()
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
                for (int i = 0; i < 64; i++)
                {
                    double a = i * Math.PI / 32, from = 34 + i * 7 % 5 * 6, to = Iris - 6 - i * 5 % 3 * 5;
                    c.BeginFigure(new Point(from * Math.Cos(a), from * Math.Sin(a)), false, false);
                    c.LineTo(new Point(to * Math.Cos(a), to * Math.Sin(a)), true, false);
                }
            return Freeze(g);
        }

        public Eye()
        {
            Width = Height = 500;
            Loaded += (s, e) => CompositionTarget.Rendering += Tick;
            Unloaded += (s, e) => CompositionTarget.Rendering -= Tick;
        }
        // En pantallas de 240 Hz basta con 120 dibujos por segundo.
        void Tick(object s, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if ((now - last).TotalMilliseconds < 7.5) return;
            last = now; InvalidateVisual();
        }

        static double Mix(double a, double b, double k) { return a + (b - a) * k; }
        static double Smooth(double x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * x * (x * (6 * x - 15) + 10); }
        static double Bell(double x, double at, double wide) { double d = (x - at) / wide; return Math.Exp(-d * d); }
        static double Step(double t, double at, double time) { return Smooth((t - at) / time); }

        // Parpado: con open = 0 los dos caen en la misma curva.
        static Geometry Lids(double open, bool upper, bool lower)
        {
            Point l = new Point(-165, 34), r = new Point(165, -34);
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(upper ? l : r, true, upper && lower);
                if (upper) c.BezierTo(new Point(-80, Mix(66, -92, open)), new Point(50, Mix(50, -132, open)), r, true, true);
                if (lower) c.BezierTo(new Point(72, Mix(50, 76, open)), new Point(-76, Mix(66, 114, open)), l, true, true);
            }
            return Freeze(g);
        }

        // Borde del parpado: fino en las puntas y grueso al centro, como pincelada.
        static Geometry Lash(double open)
        {
            Point l = new Point(-165, 34), r = new Point(165, -34); double up = 13;
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(l, true, true);
                c.BezierTo(new Point(-80, Mix(66, -92, open)), new Point(50, Mix(50, -132, open)), r, true, true);
                c.BezierTo(new Point(54, Mix(50, -132, open) - up), new Point(-84, Mix(66, -92, open) - up), l, true, true);
            }
            return Freeze(g);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double t = Time ?? clock.Elapsed.TotalSeconds + Skip;
            shown = Time != null ? Percent : shown + (Math.Max(0, Percent) - shown) * 0.2;
            dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));

            // Mirada: izquierda, derecha, al frente, arriba y otra vez al frente; se repite cada 6 segundos.
            double u = t % 6;
            double x = -Step(u, 1.25, 0.34) + 2 * Step(u, 1.95, 0.42) - Step(u, 2.65, 0.34) - 0.5 * Step(u, 4.1, 0.34) + 0.5 * Step(u, 5.0, 0.34);
            double y = 0.25 * Step(u, 1.25, 0.34) - 0.25 * Step(u, 1.95, 0.42) - 0.9 * Step(u, 4.1, 0.34) + 0.9 * Step(u, 5.0, 0.34);
            double blink = Bell(u, 3.12, 0.075) + Bell(u, 5.5, 0.075);
            double line = Step(t, 0, 0.4), open = Step(t, 0.35, 0.75);
            if (Leaving)
            {
                if (leaveAt < 0) leaveAt = t;
                double k = t - leaveAt; open *= 1 - Step(k, 0, 0.6); line *= 1 - Step(k, 0.55, 0.5);
            }
            double power = Step(t, 0.3, 1.3) * line;
            open *= (1 - 0.97 * Math.Min(1, blink)) * (1 + 0.06 * y * -1);
            Darkness(dc, t, Math.Min(1, open), power, x, y);
            foreach (double at in new[] { 0.75, 3.15 }) // onda oscura al abrirse y despues del pestañeo
            {
                double k = ((at < 1 ? t : u) - at) / 1.1;
                if (k > 0 && k < 1) Puff(dc, Wave, (1 - k) * power * 1.3, 0, 0, 120 + 520 * k, 80 + 420 * k);
            }
            if (Percent >= 0)
            {
                dc.DrawEllipse(null, Track, new Point(), Ring, Ring);
                double a = Math.Min(shown, 99.99) / 100 * 2 * Math.PI;
                if (shown >= 0.5)
                {
                    var g = new StreamGeometry();
                    using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(0, -Ring), false, false); c.ArcTo(new Point(Ring * Math.Sin(a), -Ring * Math.Cos(a)), new Size(Ring, Ring), 0, a > Math.PI, SweepDirection.Clockwise, true, false); }
                    dc.DrawGeometry(null, Done, g);
                }
            }

            if (line > 0.002)
            {
                dc.PushTransform(new ScaleTransform(line, 1));
                Geometry eye = Lids(open, true, true);
                dc.PushClip(eye);
                dc.DrawGeometry(Deep, null, eye);
                dc.PushTransform(new TranslateTransform(x * 58, -8 + y * 16));
                dc.PushTransform(new ScaleTransform(1 - 0.1 * Math.Abs(x), 1)); // de lado se ve mas angosto
                dc.DrawEllipse(IrisFill, null, new Point(), Iris, Iris);
                dc.DrawGeometry(null, Fiber, Fibers);
                // La pupila llega dilatada y se cierra con la luz
                double wide = Mix(56, 13, Step(t, 0.8, 0.5)) + 13 * Bell(u, 3.42, 0.2) + 5 * Math.Abs(x) + 1.5 * Math.Sin(t * 2), tall = 76;
                var slit = new StreamGeometry();
                using (StreamGeometryContext c = slit.Open())
                {
                    c.BeginFigure(new Point(0, -tall), true, true);
                    c.BezierTo(new Point(wide * 1.33, -tall * 0.45), new Point(wide * 1.33, tall * 0.45), new Point(0, tall), true, true);
                    c.BezierTo(new Point(-wide * 1.33, tall * 0.45), new Point(-wide * 1.33, -tall * 0.45), new Point(0, -tall), true, true);
                }
                dc.DrawGeometry(Deep, null, slit);
                dc.Pop(); dc.Pop();
                dc.DrawEllipse(Snow, null, new Point(x * 50 + 9, -38 + y * 13), 9, 11); // brillo
                dc.DrawGeometry(null, Shade2, Lids(open, true, false)); dc.DrawGeometry(null, Shade, Lids(open, true, false));              // sombra del parpado
                dc.Pop();
                dc.DrawGeometry(null, Under, Lids(open, false, true)); dc.DrawGeometry(Snow, null, Lash(open));
                dc.Pop();
            }
            dc.Pop();
        }
    }
}
