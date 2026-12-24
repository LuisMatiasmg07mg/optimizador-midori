// Ajustes de Windows para juegos y privacidad. Cada uno guarda el valor original y se puede deshacer.
// No toca Defender, Windows Update ni el aislamiento del nucleo.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;

namespace OptimizadorPC
{
    public class RegValue
    {
        public bool Machine;
        public string Path, Name;
        public object On, Default; // Default null = el valor no existe en un Windows normal
        public RegValue(bool machine, string path, string name, object on, object def) { Machine = machine; Path = path; Name = name; On = on; Default = def; }
    }

    public class Tweak
    {
        public string Id, Icon, Group, Name, Detail, Service, Area, Effect;
        public int Tier; // perfil: 1 basico, 2 equilibrado, 3 experto, 0 solo a mano
        public int Fps, Level; // estimacion: 0 no cambia, 1 poco, 2 medio, 3 alto
        public bool Recommended, Admin;
        public RegValue[] Values;
    }

    public static class Tweaks
    {
        const string CV = @"Software\Microsoft\Windows\CurrentVersion\";
        const string BackupRoot = @"Software\OptimizadorPC\Respaldo\";
        public static string TestRoot; // solo para pruebas: redirige todo a una clave aparte

        static RegValue User(string path, string name, object on, object def) { return new RegValue(false, path, name, on, def); }
        static RegValue Pc(string path, string name, object on, object def) { return new RegValue(true, path, name, on, def); }

        public static readonly Tweak[] All =
        {
            new Tweak { Id = "modojuego", Tier = 1, Fps = 1, Area = "Fluidez", Level = 1, Effect = "Se nota si juegas con Discord, Brave o streams abiertos: menos tirones. Windows suele traerlo prendido; esto lo deja fijo.", Icon = "\uE7FC", Group = "Juegos", Recommended = true, Name = "Activar el Modo de juego", Detail = "Windows le da prioridad al juego y frena tareas de fondo mientras juegas.",
                Values = new[] { User(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, null), User(@"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, null) } },
            new Tweak { Id = "grabacion", Tier = 1, Fps = 1, Area = "Fluidez", Level = 1, Effect = "Solo ganas FPS si Windows estaba grabando de fondo. Si no grababa, no notarás diferencia.", Icon = "\uE714", Group = "Juegos", Recommended = true, Name = "Apagar la grabación de Xbox Game Bar", Detail = "Evita que Windows grabe tus partidas. No afecta a OBS, pero ya no podrás grabar con Win + G.",
                Values = new[] { User(@"System\GameConfigStore", "GameDVR_Enabled", 0, 1), User(CV + "GameDVR", "AppCaptureEnabled", 0, 1) } },
            new Tweak { Id = "mouse", Tier = 3, Fps = 0, Area = "Puntería", Level = 2, Effect = "Se nota en juegos de disparos: el mismo movimiento de la mano siempre mueve lo mismo la mira.", Icon = "\uE962", Group = "Juegos", Name = "Quitar la aceleración del mouse", Detail = "El cursor se mueve siempre igual. Ayuda a apuntar, pero al principio se siente distinto.",
                Values = new[] { User(@"Control Panel\Mouse", "MouseSpeed", "0", "1"), User(@"Control Panel\Mouse", "MouseThreshold1", "0", "6"), User(@"Control Panel\Mouse", "MouseThreshold2", "0", "10") } },
            new Tweak { Id = "transparencia", Tier = 3, Fps = 1, Area = "Escritorio", Level = 1, Effect = "Ayuda más si juegas en modo ventana o con varias ventanas abiertas.", Icon = "\uE790", Group = "Juegos", Name = "Quitar las transparencias de Windows", Detail = "Alivia un poco la tarjeta de video. La barra y los menús quedan de color sólido.",
                Values = new[] { User(CV + @"Themes\Personalize", "EnableTransparency", 0, 1) } },

            new Tweak { Id = "gpu", Tier = 2, Fps = 1, Area = "Fluidez", Level = 1, Effect = "En tarjetas RTX suele ayudar un poco cuando el procesador está exigido. Necesita reiniciar.", Icon = "\uE7F8", Group = "Juegos", Recommended = true, Admin = true, Name = "Que la tarjeta de video organice su trabajo", Detail = "Es la programación de GPU por hardware: le quita esa tarea al procesador.",
                Values = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, null) } },
            new Tweak { Id = "prioridad", Tier = 3, Fps = 1, Area = "Fluidez", Level = 1, Effect = "Puede quitar algún tirón. Si transmites con OBS y notas cortes, desactívalo.", Icon = "\uE945", Group = "Juegos", Admin = true, Name = "Más procesador para el juego", Detail = "Windows reserva la mitad de lo normal para tareas de fondo mientras juegas.",
                Values = new[] { Pc(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 10, 20) } },
            new Tweak { Id = "energia", Tier = 3, Fps = 1, Area = "Fluidez", Level = 1, Effect = "Sirve más si juegas con Discord, OBS y el navegador abiertos. Gasta un poco más de luz.", Icon = "\uE945", Group = "Juegos", Admin = true, Name = "No frenar programas para ahorrar energía", Detail = "Windows deja de bajarle la velocidad a lo que está de fondo, como Discord u OBS.",
                Values = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1, null) } },
            new Tweak { Id = "animaciones", Tier = 3, Fps = 0, Area = "Rapidez", Level = 2, Effect = "Las ventanas aparecen al tiro. No cambia los FPS. Se nota al cerrar sesión o reiniciar.", Icon = "\uE8A9", Group = "Juegos", Name = "Quitar animaciones de ventanas y barra", Detail = "Abrir, cerrar y minimizar pasa sin efecto de movimiento.",
                Values = new[] { User(@"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "1"), User(CV + @"Explorer\Advanced", "TaskbarAnimations", 0, 1) } },

            new Tweak { Id = "promos", Tier = 1, Fps = 0, Area = "Menos molestias", Level = 2, Effect = "Evita que vuelvan apps que nunca pediste después de una actualización.", Icon = "\uE74D", Group = "Segundo plano", Recommended = true, Admin = true, Name = "Que Windows no instale apps promocionadas", Detail = "Sin juegos ni programas de regalo en el menú inicio.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1, null) } },
            new Tweak { Id = "appsfondo", Tier = 2, Fps = 0, Area = "RAM", Level = 1, Effect = "Libera algo de RAM. Algunas apps de Microsoft Store avisarán solo si están abiertas.", Icon = "\uE71D", Group = "Segundo plano", Recommended = true, Name = "Frenar apps de la Store en segundo plano", Detail = "No afecta a Discord, Steam ni a tus programas normales.",
                Values = new[] { User(CV + "BackgroundAccessApplications", "GlobalUserDisabled", 1, null) } },
            new Tweak { Id = "arranque", Tier = 2, Fps = 0, Area = "Arranque", Level = 1, Effect = "Tus programas abren unos segundos antes al prender el PC.", Icon = "\uE7E8", Group = "Segundo plano", Recommended = true, Name = "Quitar la espera al iniciar", Detail = "Windows retrasa a propósito los programas de inicio. Esto elimina esa pausa.",
                Values = new[] { User(CV + @"Explorer\Serialize", "StartupDelayInMSec", 0, null) } },
            new Tweak { Id = "menus", Tier = 2, Fps = 0, Area = "Rapidez", Level = 2, Effect = "Los submenús se abren sin espera al pasar el mouse.", Icon = "\uE700", Group = "Segundo plano", Recommended = true, Name = "Menús instantáneos", Detail = "Windows espera casi medio segundo antes de abrir un submenú.",
                Values = new[] { User(@"Control Panel\Desktop", "MenuShowDelay", "0", "400") } },
            new Tweak { Id = "mapas", Tier = 2, Fps = 0, Area = "RAM", Level = 1, Effect = "Un proceso menos al prender. La app de mapas sigue funcionando si la abres.", Icon = "\uE707", Group = "Segundo plano", Recommended = true, Admin = true, Name = "Mapas solo cuando se usen", Detail = "El servicio de mapas descargados deja de partir con Windows.",
                Values = new[] { Pc(@"SYSTEM\CurrentControlSet\Services\MapsBroker", "Start", 3, 2) } },
            new Tweak { Id = "errores", Tier = 3, Fps = 0, Area = "Disco", Level = 1, Effect = "Menos escritura en disco cuando un programa falla. Pierdes datos que ayudan a saber por qué falló.", Icon = "\uE7BA", Group = "Segundo plano", Admin = true, Name = "No enviar informes de errores", Detail = "Windows deja de juntar y enviar datos cuando un programa se cae.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled", 1, null) } },
            new Tweak { Id = "widgets", Fps = 0, Area = "RAM", Level = 1, Effect = "Ojo: también quita el clima de la barra. Por eso no está en ningún perfil.", Icon = "\uE706", Group = "Segundo plano", Admin = true, Name = "Quitar los widgets", Detail = "Apaga el panel de noticias y clima, y sus procesos de fondo.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, null) } },
            new Tweak { Id = "impresora", Service = "Spooler", Fps = 0, Area = "RAM", Level = 1, Effect = "Ojo: no podrás imprimir ni guardar como PDF desde Imprimir. Por eso no está en ningún perfil.", Icon = "\uE749", Group = "Segundo plano", Admin = true, Name = "Apagar el servicio de impresión", Detail = "Solo si nunca imprimes desde este PC.",
                Values = new[] { Pc(@"SYSTEM\CurrentControlSet\Services\Spooler", "Start", 4, 2) } },
            new Tweak { Id = "hibernar", Tier = 2, Fps = 0, Area = "Espacio", Level = 3, Effect = "Suspender sigue funcionando; hibernar no.", Icon = "\uEDA2", Group = "Segundo plano", Recommended = true, Admin = true, Name = "Apagar la hibernación", Detail = "Borra el archivo donde Windows guarda la RAM al hibernar. También apaga el Inicio rápido.",
                Values = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", 0, 1) } },
            new Tweak { Id = "iniciorapido", Tier = 2, Fps = 0, Area = "Estabilidad", Level = 2, Effect = "Se nota si el PC se pone lento tras varios días: cada vez que lo apagas, parte de cero.", Icon = "\uE7E8", Group = "Segundo plano", Recommended = true, Admin = true, Name = "Apagar el Inicio rápido", Detail = "Al apagar el PC se apaga de verdad y parte limpio. Puede demorar unos segundos más en prender.",
                Values = new[] { Pc(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, 1) } },
            new Tweak { Id = "edge", Tier = 2, Fps = 0, Area = "RAM", Level = 1, Effect = "Si no usas Edge, no pierdes nada.", Icon = "\uE774", Group = "Segundo plano", Recommended = true, Admin = true, Name = "Que Edge no quede abierto de fondo", Detail = "Edge deja de precargarse. En su configuración dirá que lo administra una organización: es por esto.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, null), Pc(@"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, null) } },
            new Tweak { Id = "entrega", Tier = 1, Fps = 0, Area = "Internet", Level = 1, Effect = "Evita alzas de ping si Windows estaba enviando actualizaciones mientras juegas en línea.", Icon = "\uE896", Group = "Segundo plano", Recommended = true, Admin = true, Name = "No compartir actualizaciones con otros PC", Detail = "Windows deja de usar tu internet para enviar actualizaciones. Las tuyas siguen llegando.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, null) } },

            new Tweak { Id = "telemetria", Tier = 1, Fps = 0, Area = "Privacidad", Level = 3, Effect = "Es el ajuste de privacidad que más cambia. No afecta a tus programas.", Icon = "\uE9D9", Group = "Privacidad", Recommended = true, Admin = true, Service = "DiagTrack", Name = "Reducir la telemetría al mínimo", Detail = "Apaga el servicio que envía datos de uso a Microsoft y deja solo lo obligatorio.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, null), Pc(@"SYSTEM\CurrentControlSet\Services\DiagTrack", "Start", 4, 2) } },
            new Tweak { Id = "actividad", Tier = 2, Fps = 0, Area = "Privacidad", Level = 2, Effect = "Tu historial de apps y archivos deja de guardarse. No cambia el rendimiento.", Icon = "\uE81C", Group = "Privacidad", Recommended = true, Admin = true, Name = "Apagar el historial de actividad", Detail = "Windows deja de guardar y subir qué aplicaciones y archivos abres.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0, null), Pc(@"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0, null), Pc(@"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0, null) } },
            new Tweak { Id = "ia", Tier = 2, Fps = 0, Area = "Privacidad", Level = 3, Effect = "Windows no guardará capturas de lo que haces. Copilot en el navegador sigue funcionando.", Icon = "\uE7B3", Group = "Privacidad", Recommended = true, Admin = true, Name = "Apagar Recall y Copilot de Windows", Detail = "Bloquea la función que guarda imágenes de tu pantalla y el asistente integrado.",
                Values = new[] { Pc(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1, null), Pc(@"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, null) } },
            new Tweak { Id = "escritura", Tier = 2, Fps = 0, Area = "Privacidad", Level = 2, Effect = "Las sugerencias al escribir pueden acertar menos. No cambia el rendimiento.", Icon = "\uE765", Group = "Privacidad", Recommended = true, Name = "No recopilar lo que escribes", Detail = "Windows deja de aprender de tu teclado y tu lápiz.",
                Values = new[] { User(@"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1, 0), User(@"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1, 0), User(@"Software\Microsoft\Input\TIPC", "Enabled", 0, null) } },
            new Tweak { Id = "ubicacion", Fps = 0, Area = "Privacidad", Level = 2, Effect = "Ojo: el clima de la barra puede mostrar otra ciudad. Por eso no está en ningún perfil.", Icon = "\uE707", Group = "Privacidad", Admin = true, Name = "Apagar la ubicación", Detail = "Ninguna app podrá saber dónde estás.",
                Values = new[] { Pc(CV + @"CapabilityAccessManager\ConsentStore\location", "Value", "Deny", "Allow") } },
            new Tweak { Id = "publicidad", Tier = 1, Fps = 0, Area = "Privacidad", Level = 2, Effect = "Verás los mismos anuncios, pero no basados en lo que haces. No cambia el rendimiento.", Icon = "\uE789", Group = "Privacidad", Recommended = true, Name = "Apagar los anuncios personalizados", Detail = "Las apps dejan de usar tu identificador de publicidad.",
                Values = new[] { User(CV + "AdvertisingInfo", "Enabled", 0, 1), User(CV + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, 1) } },
            new Tweak { Id = "sugerencias", Tier = 1, Fps = 0, Area = "Menos molestias", Level = 2, Effect = "Menos avisos, y evita que se instalen apps que ocupan disco sin que las pidas.", Icon = "\uE82F", Group = "Privacidad", Recommended = true, Name = "Quitar sugerencias y apps que se instalan solas", Detail = "Sin consejos, promociones ni apps recomendadas de Microsoft.",
                Values = new[] { User(CV + "ContentDeliveryManager", "SilentInstalledAppsEnabled", 0, 1), User(CV + "ContentDeliveryManager", "SoftLandingEnabled", 0, 1), User(CV + "ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0, 1), User(CV + "ContentDeliveryManager", "SubscribedContent-338388Enabled", 0, 1), User(CV + "ContentDeliveryManager", "SubscribedContent-338389Enabled", 0, 1), User(CV + "ContentDeliveryManager", "SubscribedContent-353694Enabled", 0, 1), User(CV + "ContentDeliveryManager", "SubscribedContent-353696Enabled", 0, 1) } },
            new Tweak { Id = "bing", Tier = 2, Fps = 0, Area = "Privacidad", Level = 2, Effect = "Además, el buscador del menú inicio puede responder más rápido.", Icon = "\uE721", Group = "Privacidad", Recommended = true, Admin = true, Name = "Quitar resultados web del buscador de Windows", Detail = "El menú inicio busca solo en tu PC, sin enviar lo que escribes a Bing.",
                Values = new[] { User(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, null) } }
        };

        static RegistryKey Hive(bool machine)
        {
            return RegistryKey.OpenBaseKey(machine && TestRoot == null ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
        }
        static string Real(bool machine, string path) { return TestRoot == null ? path : TestRoot + (machine ? @"\PC\" : @"\Usuario\") + path; }
        static string BackupPath(Tweak t) { return Real(t.Values[0].Machine, BackupRoot + t.Id); }

        public static object Read(RegValue v)
        {
            using (RegistryKey h = Hive(v.Machine)) using (RegistryKey k = h.OpenSubKey(Real(v.Machine, v.Path))) return k == null ? null : k.GetValue(v.Name);
        }

        static void Write(RegValue v, object value)
        {
            using (RegistryKey h = Hive(v.Machine))
            {
                if (value == null)
                {
                    using (RegistryKey k = h.OpenSubKey(Real(v.Machine, v.Path), true)) if (k != null) k.DeleteValue(v.Name, false);
                }
                else using (RegistryKey k = h.CreateSubKey(Real(v.Machine, v.Path))) k.SetValue(v.Name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
            }
        }

        public static bool IsOn(Tweak t) { return t.Values.All(v => Equals(Read(v), v.On)); }

        public static bool HasBackup(Tweak t)
        {
            using (RegistryKey h = Hive(t.Values[0].Machine)) using (RegistryKey k = h.OpenSubKey(BackupPath(t))) return k != null;
        }

        public static void Apply(Tweak t)
        {
            if (IsOn(t)) return;
            if (!HasBackup(t))
                using (RegistryKey h = Hive(t.Values[0].Machine)) using (RegistryKey k = h.CreateSubKey(BackupPath(t)))
                    for (int i = 0; i < t.Values.Length; i++)
                    {
                        object old = Read(t.Values[i]);
                        k.SetValue(i + ".existe", old == null ? 0 : 1, RegistryValueKind.DWord);
                        if (old != null) k.SetValue(i + ".valor", old, old is int ? RegistryValueKind.DWord : RegistryValueKind.String);
                    }
            foreach (RegValue v in t.Values) Write(v, v.On);
            After(t);
        }

        public static void Revert(Tweak t)
        {
            var old = t.Values.Select(v => v.Default).ToArray();
            bool backup = HasBackup(t);
            using (RegistryKey h = Hive(t.Values[0].Machine))
            {
                using (RegistryKey k = h.OpenSubKey(BackupPath(t)))
                    if (k != null) for (int i = 0; i < old.Length; i++) old[i] = Equals(k.GetValue(i + ".existe"), 1) ? k.GetValue(i + ".valor") : null;
                for (int i = 0; i < old.Length; i++) Write(t.Values[i], old[i]);
                if (backup) h.DeleteSubKeyTree(BackupPath(t), false);
            }
            After(t);
        }

        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint p, int[] v, uint flags);

        static void After(Tweak t)
        {
            if (TestRoot != null) return;
            if (t.Id == "mouse")
                SystemParametersInfo(4, 0, new[] { Num(t.Values[1]), Num(t.Values[2]), Num(t.Values[0]) }, 0);
            if (t.Id == "hibernar") Hardware.Run("powercfg.exe", IsOn(t) ? "/hibernate off" : "/hibernate on");
            if (t.Service != null)
                try
                {
                    using (var s = new ServiceController(t.Service))
                    {
                        if (IsOn(t)) { if (s.CanStop) { s.Stop(); s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); } }
                        else if (s.Status == ServiceControllerStatus.Stopped) s.Start();
                    }
                }
                catch { } // al reiniciar queda como corresponde
        }

        static int Num(RegValue v) { int n; return int.TryParse(Convert.ToString(Read(v)), out n) ? n : 0; }

        // Argumento: +id activa, -id deshace. Solo acepta los ajustes de esta lista.
        public static int RunList(string list)
        {
            int failed = 0;
            foreach (string item in list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Tweak t = All.FirstOrDefault(x => x.Id == item.Substring(1));
                if (t == null) { failed++; continue; }
                try { if (item[0] == '+') Apply(t); else Revert(t); } catch { failed++; }
            }
            return failed;
        }

        // Los que necesitan administrador van juntos, en un solo aviso de Windows.
        public static string Change(List<Tweak> on, List<Tweak> off)
        {
            Func<bool, string> build = admin => string.Join(",", on.Where(t => t.Admin == admin).Select(t => "+" + t.Id).Concat(off.Where(t => t.Admin == admin).Select(t => "-" + t.Id)));
            string note = "", elevated = build(true);
            if (elevated != "")
                try
                {
                    using (Process p = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--ajustes " + elevated) { Verb = "runas", UseShellExecute = true })) p.WaitForExit();
                }
                catch (Win32Exception) { note = "\n\nNo diste el permiso de administrador, así que algunos quedaron igual."; }
            RunList(build(false));
            var lines = on.Select(t => (IsOn(t) ? "✓  " : "✗  ") + t.Name).Concat(off.Select(t => (IsOn(t) ? "✗  " : "✓  Deshecho: ") + t.Name));
            return string.Join("\n", lines) + note + "\n\nReinicia el PC para que todo haga efecto.";
        }
    }
}
