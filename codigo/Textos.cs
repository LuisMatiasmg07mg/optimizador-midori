// Que gana cada opcion: resumen, antes y despues.
using System.Collections.Generic;

namespace OptimizadorPC
{
    public static class Texts
    {
        public static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
        {
            // Juegos
            { "modojuego", new[] { "El juego va primero", "Windows puede instalar drivers o pedirte reiniciar en plena partida.", "El juego tiene prioridad y Windows deja esas tareas para después." } },
            { "grabacion", new[] { "Sin grabación oculta", "Windows puede grabar tus partidas de fondo y usar tu tarjeta de video y tu disco.", "Esa grabación no corre. OBS sigue funcionando igual." } },
            { "mouse", new[] { "Mira siempre pareja", "Si mueves la mano rápido, el cursor avanza más de la cuenta.", "La misma distancia con la mano siempre mueve lo mismo la mira." } },
            { "transparencia", new[] { "Sin efecto vidrio", "La tarjeta de video dibuja el fondo borroso de la barra y los menús.", "Usan un color sólido y la tarjeta se ahorra ese trabajo." } },
            { "gpu", new[] { "Menos carga al procesador", "El procesador organiza la fila de trabajo de la tarjeta de video.", "La tarjeta organiza su propia fila y el procesador queda más libre para el juego." } },
            { "prioridad", new[] { "Reserva de fondo: 20 % → 10 %", "Windows guarda un 20 % del procesador para tareas de fondo.", "Guarda solo un 10 %, y el resto queda para el juego." } },
            { "energia", new[] { "Discord y OBS sin freno", "Windows les baja la velocidad a los programas de fondo para ahorrar luz.", "Siguen a velocidad normal mientras juegas." } },
            { "animaciones", new[] { "Ventanas al instante", "Cada ventana hace una animación al abrir, cerrar o minimizar.", "Aparecen y desaparecen de inmediato." } },
            // Segundo plano
            { "promos", new[] { "Cero apps de regalo", "Windows puede instalar juegos y programas promocionados sin preguntarte.", "Solo tienes lo que tú instalas." } },
            { "appsfondo", new[] { "Apps de la Store dormidas", "Algunas siguen corriendo aunque las cierres.", "Solo gastan recursos cuando las abres." } },
            { "arranque", new[] { "Sin pausa al iniciar", "Windows espera unos segundos antes de abrir tus programas de inicio.", "Parten apenas aparece el escritorio." } },
            { "menus", new[] { "Submenús: 0,4 s → 0 s", "Un submenú demora 0,4 segundos en abrirse.", "Se abre al instante." } },
            { "mapas", new[] { "1 servicio menos al prender", "El servicio de mapas parte con Windows, aunque nunca lo uses.", "Parte solo si abres un mapa." } },
            { "errores", new[] { "Sin reportes en el disco", "Cuando un programa se cae, Windows junta sus datos y los envía.", "No guarda ni envía esos informes." } },
            { "widgets", new[] { "Procesos de widgets fuera", "El panel de noticias y clima queda cargado de fondo.", "No se carga, y desaparece el clima de la barra." } },
            { "impresora", new[] { "Impresi\u00F3n fuera del arranque", "El servicio de impresión está siempre activo.", "Queda apagado y no puedes imprimir." } },
            { "hibernar", new[] { "Varios GB libres en C:", "Un archivo oculto ocupa varios GB de tu disco, aunque nunca hibernes.", "Ese espacio queda libre para juegos y archivos." } },
            { "iniciorapido", new[] { "Cada apagado limpia todo", "Al apagar, Windows guarda parte del sistema y arrastra fallas de días.", "Cada vez que lo prendes parte de cero." } },
            { "edge", new[] { "Edge fuera de la RAM", "Edge queda cargado de fondo aunque no lo uses.", "Solo gasta memoria cuando lo abres." } },
            { "entrega", new[] { "Tu internet, solo para ti", "Windows puede usar tu conexión para mandar actualizaciones a otros PC.", "No envía nada. Tus actualizaciones llegan igual." } },
            // Privacidad
            { "telemetria", new[] { "1 servicio menos y menos datos", "Un servicio junta datos de cómo usas el PC y los envía a Microsoft.", "El servicio queda apagado y Windows envía solo lo mínimo que permite." } },
            { "actividad", new[] { "Sin historial guardado", "Windows anota qué apps y archivos abres, y puede subirlo a tu cuenta.", "Deja de anotarlo y de subirlo." } },
            { "ia", new[] { "Sin capturas de tu pantalla", "En PC compatibles, Recall puede guardar imágenes de lo que haces.", "Esa función queda bloqueada, igual que el Copilot de Windows." } },
            { "escritura", new[] { "Tu teclado no se registra", "Windows aprende de lo que escribes para darte sugerencias.", "Deja de guardar esos datos." } },
            { "ubicacion", new[] { "Ubicación oculta", "Las apps con permiso pueden saber dónde estás.", "Ninguna app recibe tu ubicación." } },
            { "publicidad", new[] { "Sin número de publicidad", "Las apps usan un número tuyo para mostrarte anuncios según lo que haces.", "Ese número queda apagado." } },
            { "sugerencias", new[] { "Menos avisos y promociones", "Windows muestra consejos, promociones y apps recomendadas.", "Esos avisos dejan de aparecer." } },
            { "bing", new[] { "Busca solo en tu PC", "Lo que escribes en el menú inicio se envía a Bing.", "Solo muestra tus programas y archivos, sin enviar nada." } },
            // Energia
            { "plan1", new[] { "Más fresco y silencioso", "", "El procesador descansa cuando no haces nada y sube solo al jugar." } },
            { "plan2", new[] { "Responde más rápido", "En Equilibrado, el procesador baja la velocidad en los ratos tranquilos.", "Se mantiene rápido casi siempre, listo para el juego." } },
            { "plan3", new[] { "Sin pausas por ahorro", "Los otros planes dejan descansar algunas piezas por momentos.", "Casi nada descansa: todo queda listo para responder." } },
            { "usb", new[] { "Sin cortes en mouse y micrófono", "Windows puede dormir un puerto USB y tarda un instante en despertarlo.", "Los puertos quedan siempre despiertos." } },
            { "pcie", new[] { "Tarjeta y disco siempre listos", "La conexión de esas piezas baja la velocidad en reposo.", "Queda siempre a velocidad completa." } },
            { "cpumax", new[] { "Procesador sin tope", "Algo limitó la fuerza de tu procesador.", "Puede usar el 100 % cuando el juego lo pida." } },
            { "cpumin", new[] { "Velocidad alta todo el tiempo", "El procesador baja la velocidad cuando no hay trabajo.", "Se mantiene arriba, con más calor y gasto de luz." } },
            { "suspender", new[] { "Descargas sin interrupción", "El PC se duerme tras un rato sin uso y corta lo que esté haciendo.", "Sigue prendido hasta que tú lo apagues." } }
        };
    }
}
