# AnisonIdle — Windows 11

Aplicación WPF (.NET 8, x64) con LibVLC nativo para reproducir WebM. Los vídeos mantienen su relación de aspecto con fondo negro. La interfaz incluye ajustes, audio silenciado por defecto y overlay con desvanecimiento. No requiere instalar VLC por separado.


## Descargar la aplicación

Descarga **AnisonIdle-win-x64.zip** desde [Releases](https://github.com/jotapriet/AnisonIdle/releases/latest), extrae toda la carpeta y abre **AnisonIdle.exe**. El paquete es autocontenido: no requiere instalar el SDK de .NET ni VLC. Al guardar ajustes queda activo en la bandeja; para terminar, elige Salir desde su icono junto al reloj. No muevas el EXE separado de sus DLL y plugins.

El ZIP no contiene claves, cuentas, configuración personal ni vídeos de anime. Los vídeos se descargan de AnimeThemes al usar la app. Cada publicación incluye SHA256SUMS.txt para comprobar la integridad. El ejecutable no tiene firma digital.
## Arquitectura y módulos

```text
src/AnimeScreenSaver/
  App.xaml, App.xaml.cs    inicio /c, /s, /p, --test y --background; bandeja
  Native.cs               GetLastInputInfo, entrada global y tiempo de inactividad
  Settings.cs             configuración JSON validada y selección sin repeticiones
  ThemeService.cs         GraphQL, catálogo semanal, descargas y caché LRU
  SaverWindow.cs          reproducción, precarga, overlay y cancelación
  SettingsWindow.cs       panel de configuración
  GlobalUsings.cs         importaciones comunes
  app.manifest            DPI
scripts/
  publish.ps1             publicación autocontenida y copia .scr
  install-screensaver.ps1 registro HKCU y copia de valores previos
  uninstall-screensaver.ps1 restauración de valores previos
tests/                    pruebas de selección, JSON y configuración sin WPF
```

La aplicación descarga completos los vídeos antes de reproducirlos para evitar cortes de red durante la reproducción. Precarga uno adicional. El catálogo consulta `animethemeShuffle(first: 100, spoiler: false)` en GraphQL y conserva sus entradas con vídeos compatibles. La selección se realiza dentro de ese catálogo aleatorio semanal. Se guarda durante siete días; si falla la actualización, usa el catálogo anterior. Cada descarga tiene límite de 250 MB y se elimina su archivo parcial al fallar. Los reintentos cambian de tema, con espera progresiva. La caché se recorta entre reproducciones; puede superar temporalmente el límite por los vídeos actual y siguiente. Se excluyen entradas marcadas como spoiler o NSFW; no es una garantía de clasificación del contenido.

API oficial vigente: [GraphQL](https://graphql.animethemes.moe/) y [documentación](https://api-docs.animethemes.moe/graphql/intro/). El cliente utiliza POST, consulta títulos multilingües, artistas mediante `performances.artist` y vídeos mediante `videos.nodes`. Comprueba errores GraphQL incluso con HTTP 200. No usa el antiguo endpoint REST `api.animethemes.moe`. Respeta las condiciones de uso de AnimeThemes y los derechos de los vídeos.
## Dependencias y ejecución

Instala el SDK .NET 8 x64 (no solo el runtime), por ejemplo en PowerShell:

```powershell
winget install Microsoft.DotNet.SDK.8
# Abre otra consola tras instalar.
dotnet restore .\src\AnimeScreenSaver\AnimeScreenSaver.csproj
dotnet run --project .\src\AnimeScreenSaver\AnimeScreenSaver.csproj -- /c
dotnet run --project .\src\AnimeScreenSaver\AnimeScreenSaver.csproj -- --test
dotnet run --project .\src\AnimeScreenSaver\AnimeScreenSaver.csproj -- --background
```

`/c` abre ajustes. Al pulsar **Guardar ajustes**, el panel se cierra y AnisonIdle sigue activo en la bandeja, con detección de inactividad. Cerrar el panel con la X antes de guardar no inicia el modo bandeja. Para terminar la aplicación residente, elige **Salir** en su icono junto al reloj (puede estar en iconos ocultos). `/s` y `--test` abren el reproductor. `--background` crea un icono de bandeja: Ajustes, Probar y Salir. Para iniciarlo al entrar en Windows, crea un acceso directo al EXE con argumento `--background` en `shell:startup`. Usa una sola instancia en bandeja. No combines inicio en bandeja con el protector registrado para evitar dos activaciones.

Los ajustes se guardan en `%LOCALAPPDATA%\AnimeScreenSaver\settings.json`, los metadatos en `catalog-graphql-v1.json` y los vídeos en `videos`. El panel permite configurar minutos, OP/ED/ambos, volumen, silencio, cambio periódico o tema completo, historial y límite de caché. Para forzar un catálogo nuevo, cierra la aplicación y elimina `catalog-graphql-v1.json`.

## Publicación y registro como protector

```powershell
.\scripts\publish.ps1
.\scripts\install-screensaver.ps1 -TimeoutSeconds 300
```

Conserva **toda** la carpeta `publish` en una ubicación estable; el `.scr` necesita sus DLL y la carpeta de plugins de VLC. El instalador no copia a System32 ni requiere administrador. En el diálogo de Windows selecciona el protector, fija el tiempo de espera, comprueba Vista previa y pulsa Aplicar. También puedes pulsar con el botón derecho sobre `publish\AnisonIdle.scr` y elegir Instalar. El tiempo de espera del protector registrado se controla en Windows; los minutos de la app se usan en modo bandeja.

`/p <HWND>` sale sin abrir una ventana: el recuadro pequeño de vista previa queda vacío. Usa el botón **Test Screen Saver** de Ajustes o la vista previa a pantalla completa de Windows. La reproducción usa el monitor principal. No implementa bloqueo ni autenticación: la opción de Windows de mostrar inicio de sesión al reanudar debe gestionarse en Windows. El protector no sustituye la configuración de seguridad del sistema.

Para restaurar la configuración previa:

```powershell
.\scripts\uninstall-screensaver.ps1
```

Aplica el diálogo de Windows. Si registraste el protector manualmente, selecciona otro en ese diálogo. Elimina el acceso directo de inicio si lo creaste. Después puedes borrar `publish` y los datos locales.

## Pruebas y estado de validación

```powershell
dotnet run --project .\tests\SmokeTests.csproj
dotnet build .\src\AnimeScreenSaver\AnimeScreenSaver.csproj -c Release
```

Las pruebas comprueban historial y agotamiento del catálogo, análisis de relaciones, exclusión de spoilers/URLs ajenas y normalización de ajustes. No requieren red.

Verificación manual en Windows 11:

1. Abre Ajustes, guarda, reinicia y verifica persistencia; prueba OP, ED y ambos.
2. Prueba reproducción: aspecto, silencio, volumen y overlay que desaparece a los nueve segundos.
3. Durante los primeros 1,5 segundos mueve el ratón; después vuelve a moverlo o pulsa una tecla: debe cerrar. Se consulta entrada global, incluso sobre el vídeo nativo.
4. Configura 0,1 minutos en bandeja y espera sin entrada; comprueba salida y nueva activación tras otra espera.
5. Prueba cambio cada 15 segundos y tema completo; desconecta Internet tras precargar, vuelve a conectarlo y verifica recuperación sin bloqueo de la interfaz.
6. Cierra durante una descarga; prueba limpiar caché sin reproducción activa. Verifica registro `/s`, ajustes `/c` y restauración.

## Validación de GraphQL

Compilación Release y pruebas de consola verificadas con SDK 8.0.428. Prueba real realizada el 8 de diciembre de 2026: 115 entradas utilizables y descarga de un vídeo de 42.153.825 bytes con firma WebM válida. Falta validar visualmente la reproducción en WPF.

```powershell
dotnet run --project .\tests\SmokeTests.csproj -- --live
```

La prueba `--live` consulta la API y descarga un vídeo en memoria; requiere red. El overlay muestra los errores de conexión y reintenta cada 30 segundos. Los detalles se guardan en `%LOCALAPPDATA%\AnimeScreenSaver\errors.log` (rotación a 1 MB). El catálogo tiene un nombre nuevo para evitar reutilizar datos del cliente REST anterior. No necesitas eliminar los ajustes ni la caché de vídeos.

El ejecutable publicado es `AnisonIdle.exe` y el protector es `AnisonIdle.scr`. La carpeta de datos conserva el nombre histórico `AnimeScreenSaver` para mantener los ajustes y vídeos existentes.


## Interfaz de ajustes

Los ajustes de AnisonIdle utilizan una paleta lavanda y rosa, tarjetas redondeadas, la mascota de la aplicación y selección directa OP/ED. La ventana se puede redimensionar y tiene desplazamiento; los botones principales permanecen visibles. Los errores aparecen dentro del panel y llevan el foco al campo correspondiente. El diseño vive en `SettingsWindow.xaml` y la lógica de carga, validación y guardado en `SettingsWindow.cs`.


