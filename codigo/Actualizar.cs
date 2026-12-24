// Aviso de version nueva, descarga y pantallas con el ojo de gato.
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

    public partial class Ui
    {
        public static bool JustUpdated, Intro = true;

        bool leaving;

        Border EyeCover(Eye eye, UIElement center, params UIElement[] below)
        {
            double h = ActualHeight > 0 ? ActualHeight : Height, w = ActualWidth > 0 ? ActualWidth : Width, size = Math.Max(340, Math.Min(h - 180, w - 60));
            var middle = new Grid(); middle.Children.Add(eye); if (center != null) middle.Children.Add(center);
            var all = new UIElement[] { new Viewbox { Width = size, Height = size, Child = middle } }.Concat(below).ToArray();
            foreach (UIElement e in below) { ((FrameworkElement)e).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)e).TextAlignment = TextAlignment.Center; }
            var cover = new Border { Background = Eye.Night, Child = Stack(all) };
            Grid.SetColumnSpan(cover, 2); ((Grid)root).Children.Add(cover);
            return cover;
        }

        // El ojo se abre al iniciar. No frena la revision del PC y se salta con un clic.
        void ShowIntro()
        {
            if (!Intro) return;
            Border cover = EyeCover(new Eye(), null, Text("Optimizador Midori", 26, Brushes.White, true));
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(500)) { BeginTime = TimeSpan.FromMilliseconds(3300), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
            fade.Completed += (s, e) => ((Grid)root).Children.Remove(cover);
            cover.BeginAnimation(OpacityProperty, fade);
            cover.MouseLeftButtonDown += (s, e) => ((Grid)root).Children.Remove(cover);
        }

        // Al salir, el ojo se cierra. Si cierras otra vez, sale al tiro.
        async void SayBye(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (leaving || updating || !Intro || WindowState == WindowState.Minimized) return;
            e.Cancel = leaving = true;
            var eye = new Eye { Skip = 3.3 };
            Border cover = EyeCover(eye, null, Text("Hasta pronto", 22, Brushes.White, true));
            cover.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            await Task.Delay(650); eye.Leaving = true;
            await Task.Delay(1400); Close();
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
            var eye = new Eye { Percent = 0 };
            TextBlock number = Text("0 %", 34, Brushes.White, true), title = Text("Actualizando a la versión " + r.Version, 20, Brushes.White, true), state = Text("Descargando…", 14, Muted, false);
            number.HorizontalAlignment = HorizontalAlignment.Center; number.VerticalAlignment = VerticalAlignment.Center; number.Margin = new Thickness(0, 270, 0, 0); title.Margin = new Thickness(0, 0, 0, 4);
            Border cover = EyeCover(eye, number, title, state);

            double real = 0; string error = null, exe = null;
            Task<byte[]> work = Task.Run(() => Updater.Download(r, p => real = p));
            // La descarga es muy corta: el numero nunca se adelanta a ella, pero sube suave para que se alcance a ver.
            Stopwatch clock = Stopwatch.StartNew();
            double shown = 0;
            while (shown < 100 && !work.IsFaulted)
            {
                await Task.Delay(30);
                shown = Math.Max(shown, Math.Min(work.IsCompleted ? 100 : Math.Min(real, 99), clock.Elapsed.TotalSeconds / 4 * 100));
                eye.Percent = shown; number.Text = Math.Floor(shown) + " %";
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
