# Optimizador Midori

**App gratuita para optimizar PC de toda gama, pensada especialmente para los de gama baja.**

Libera memoria y espacio, apaga lo que Windows deja corriendo de fondo y ajusta el sistema para jugar. Todo en español, con explicaciones simples.

### [⬇ Descargar Optimizador Midori](https://github.com/LuisMatiasmg07mg/optimizador-midori/raw/main/Optimizador-Midori.exe)

Es un solo archivo de unos 200 KB. No se instala: lo descargas y lo abres.

![Perfiles de la app](capturas/perfiles.png)

## Qué hace

- **Perfiles:** Básico, Equilibrado y Experto. Eliges uno y la app aplica todo junto.
- **Liberar recursos:** cierra programas de fondo y borra archivos temporales.
- **Juegos:** Modo Juego, grabación oculta, mouse sin aceleración, animaciones y más.
- **Energía:** planes de Windows, incluido Máximo rendimiento.
- **Espacio:** muestra qué carpetas y archivos ocupan más.
- **Quitar programas:** desinstala lo que no usas, incluidas apps que trae Windows.
- **Privacidad:** reduce la telemetría, la publicidad y las sugerencias.
- **Mi PC:** reconoce tus piezas y te dice cómo están.

Cada opción explica qué cambia. Pasa el mouse por encima para ver el antes y el después.

![Sección Energía](capturas/energia.png)

## ¿Sirve para un PC de gama baja?

Es donde más puede ayudar: con poca RAM, un disco casi lleno o un procesador justo, quitar trabajo de fondo se nota más. El resultado depende de cada PC. La app no promete una cantidad de FPS ni reemplaza una pieza que se quedó corta.

## ¿Es segura?

- No toca Windows Defender, las actualizaciones ni la seguridad de Windows.
- Guarda el valor original de los ajustes y de la energía. Se deshacen con **Volver a lo original**.
- **No se deshacen:** los archivos que borras y los programas que desinstalas.
- No instala drivers ni deja nada corriendo cuando la cierras.
- Al abrirla, consulta en GitHub si hay una versión nueva. No envía datos tuyos y solo se actualiza si tocas **Actualizar**.
- El código completo está en este repositorio.

Antes de aplicar un perfil, te recomiendo crear un punto de restauración de Windows.

### "Windows protegió su PC"

Puede aparecer porque la app no tiene firma digital, que es de pago. Si la descargaste desde esta página, toca **Más información → Ejecutar de todas formas**.

## Requisitos y límites

- Windows 11, donde fue probada. Debería funcionar en Windows 10 actualizado, pero todavía no se ha probado.
- El uso y la temperatura de la tarjeta de video aparecen solo con NVIDIA.
- La temperatura del procesador necesita MSI Afterburner abierto.

Es una versión nueva y se ha probado en pocos equipos. Si algo falla, cuéntalo en [Issues](https://github.com/LuisMatiasmg07mg/optimizador-midori/issues) con tu versión de Windows y las piezas de tu PC.

## Compilarla tú mismo

No necesitas instalar nada: usa el compilador que ya trae Windows.

```powershell
powershell -ExecutionPolicy Bypass -File compilar.ps1
```
