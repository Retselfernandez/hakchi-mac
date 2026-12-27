# hakchi-mac

Port nativo a macOS del núcleo de [hakchi2 CE](https://github.com/TeamShinkansen/Hakchi2-CE),
la herramienta que añade juegos a la NES/SNES Classic Mini.

desarrollado por **@Retsel**

Estado 2026-12-27: **F0/F0.5/F1/F2 NES validados en hardware real** (NES Classic
del usuario): instalación persistente de hakchi, memboot con Clovershell, sync
de 39 juegos (30 originales + 9 añadidos), incremental, limpieza, capacidad,
reinicio automático, app con `/api/sync` y CLI `sync`/`restore`/`saves`.
Pendiente: validación final de la UI con consola, SNES/cores, grow/restore real
e instalación desde la app.

---

## Requisitos

```sh
brew install dotnet libusb
```

- macOS 13+ (probado en macOS 26.6.1, Apple M2)
- .NET 11 SDK
- libusb 1.0.30

No hace falta kext, driver ni VM: libusb accede al dispositivo por IOKit.

## Compilar y ejecutar

```sh
./build.sh
./hakchi usb list
./hakchi fel info
```

## Comandos

| Comando | Qué hace |
|---|---|
| `./hakchi usb list` | Enumera dispositivos USB y marca el `1f3a:efe8` |
| `./hakchi usb watch` | Espera y avisa cuando aparece la consola en modo FEL |
| `./hakchi fel info` | Abre la consola, verifica el board ID y muestra el resultado |
| `./hakchi fel dump --fes F --uboot U --out X` | Lee la flash (solo lectura) |
| `./scripts/dump-kernel.sh` | Atajo: vuelca la partición de kernel con los payloads correctos |

## Checklist para la primera conexión

1. Consola **apagada**, cable micro-USB de datos directo al Mac (sin hub).
2. `./hakchi usb watch`
3. Mantener pulsado **Reset** y encender la consola.
4. Esperar `FEL detectado`.
5. `./hakchi fel info` → debe imprimir `Board ID: 0x00166700`.
6. `./scripts/dump-kernel.sh` → backup del kernel original (solo lectura).
7. **No escribir nada** hasta validar el dump y tener copia fuera del Mac.

Si el paso 5 falla:

- `error: bulk read (...) LIBUSB_ERROR_TIMEOUT` → el dispositivo no está en FEL;
  repite el encendido con Reset.
- `LIBUSB_ERROR_ACCESS` → otro proceso tiene el dispositivo; cierra hakchi y
  prueba de nuevo (o `sudo` como último recurso).
- Endpoints distintos de `0x82/0x01` → la consola está en modo burn, no FEL.

## Arquitectura

```
src/HakchiMac.Usb/    P/Invoke a libusb-1.0 + enumeración + transporte bulk
src/HakchiMac.Fel/    FelLib portado (FEL: verify, read/write memory, uboot cmds)
src/hakchi-server/    servidor local (HTTP + SSE) y flujo de instalación
src/hakchi-cli/       CLI (usb / fel / clover / install)
src/HakchiMac.Clovershell/  cliente Clovershell (exec, stdin, upload)
tests/                tests con transporte USB falso
vendor/               payloads GPL (fes1, uboot, boot.img, hmods)
Hakchi2-CE/, FelLib/  clones upstream de referencia (NO incluidos en el repo)
```

El único cambio respecto a FelLib es la capa USB: `LibUsbDotNet` (Windows) se
sustituye por `HakchiMac.Usb.IUsbTransport` sobre libusb-1.0.

## Biblioteca de ROMs

La app no descarga ni incluye ROMs. Indexa los archivos que tú aportas:

```
~/Documents/hakchi/roms/nes/    .nes · .fds
~/Documents/hakchi/roms/snes/   .sfc · .smc
```

Desde la pestaña **Biblioteca**:

- **Escanear** relee las carpetas y detecta juegos.
- Vista de **carátulas** (por defecto) o de lista.
- Carátulas: se buscan en `roms/covers/<nombre-del-rom>.png` (también `.jpg/.webp/.gif`)
  o junto al propio ROM. Si no hay imagen, se genera una portada con el monograma.
- **Abrir carpeta** abre Finder en la raíz de ROMs.
- Filtros por plataforma, búsqueda y "solo compatibles".
- Para NES se lee la cabecera iNES y se valida el **mapper** (0,1,2,3,4,5,7,9,10,86,87,184 y FDS).
- Las ROMs PAL se marcan como no recomendadas.
- La barra de capacidad usa 384 MB menos 30 MB reservados para save-states.
- La selección se guarda en `~/Library/Application Support/hakchi/selection.json`
  y queda lista para el sync de F2.

Solo es legítimo usar volcados de cartuchos que poseas, o ROMs homebrew /
de dominio público (itch.io, nesdev, romhacking). No se incluye ninguna ROM
en el repositorio ni en la app.

### Contenido de prueba (homebrew / PD)

La biblioteca local se pobló con 7 ROMs legales de [PDRoms](https://pdroms.de):

| Plataforma | Juego | Autor | Tamaño |
|---|---|---|---|
| NES | 2048 | tsone | 16 KB |
| NES | Alter Ego | Shiru | 40 KB |
| NES | Blade Buster | High Level Challenge | 384 KB |
| NES | Streemerz | Faux Game Company | 128 KB |
| SNES | Astrohawk | — | 768 KB |
| SNES | N-Warp Daisakusen | d4s | 2,0 MB |
| SNES | Skipp and Friends | — | 1,0 MB |

No son juegos comerciales y **no deben commitearse** en el repositorio; viven
solo en `~/Documents/hakchi/roms`. Cada autor conserva su licencia.

Ojo: las ROMs de SNES están validadas como archivo, pero en una **NES Classic**
necesitan un core de RetroArch para arrancar. El flag "compatible" tendrá que
ser consciente del modelo de consola en F2.


### Set curado importado

Desde `~/Downloads/roms` (volcado completo de 2,19 GB) se filtró a
`roms/nes/us-curated/`:

- 598 juegos tras limpieza · ~125 MB
- NES válido, mapper soportado, región US
- sin bad dumps, overdumps, alternates, prototipos, hacks, traducciones ni unlicensed
- deduplicado por SHA1 + título

Total en la biblioteca: 605 (598 + 7 homebrew), sin títulos repetidos.
Los 76 descartes (bad dumps, traducciones y revisiones duplicadas) están en
`roms/_cuarentena/` con `_informe.csv`; se pueden restaurar moviéndolos de vuelta.

Limpieza reproducible: `python3 scripts/dedupe-roms.py --dry-run` / sin flag. La galería pagina de 120 en 120
y tiene "Seleccionar todo" sobre el filtro activo. Seleccionar los 674 + los 4
homebrew deja 678 juegos, dentro del límite práctico del shell (~700).


### Icono y marca

`ui/logo.png` (pixel art de @Retsel) se usa en tres sitios:

- Icono de la app: `scripts/build-app.sh` genera `AppIcon.iconset` + `AppIcon.icns`
  y lo declara en `Info.plist` (`CFBundleIconFile`).
- Bloque de crédito del rail (38 px).
- Estado vacío de la Biblioteca (92 px, `image-rendering: pixelated`).
- Favicon de la versión web.

El PNG original es 570×580; el slot de 1024 px del icono se escala, así que si
alguna vez hay un master de 1024 se cambia solo `ui/logo.png` y se recompila.

## Hallazgos técnicos

- FEL: `VID 0x1F3A / PID 0xEFE8`, endpoints `0x82` (IN) y `0x01` (OUT).
- Board ID esperado: `0x00166700` (Allwinner R16 de la NES/SNES Classic).
- El modo "burn" usa endpoints `0x81/0x02`.
- La sincronización de juegos va por **USB bulk crudo** (`ClovershellConnection.cs`),
  no por red. Sin driver ni RNDIS.
- Memboot: sube `boot.img` a `0x7400000` y ejecuta `boota`; para escribir en DRAM
  hace falta `fes1.bin` (está en el repo) y `uboot.bin` (está en el hmod).
- `fes1.bin` → `vendor/fes1.bin`
- `uboot.bin` y `boot.img` → `vendor/hmod/boot/` (extraídos del hmod de hakchi)

## Licencia

El proyecto completo se distribuye bajo **GPL-3.0** (ver `LICENSE` y `NOTICE`).
El código portado deriva de FelLib / hakchi2 CE, que son **GPL-3.0**. Cualquier
distribución de este port debe ser GPL-3.0 y publicar el código. Ver `LICENSE`
del upstream antes de decidir el modelo de producto.

## Roadmap

- [x] **F0** USB + FEL verify (pendiente hardware)
- [ ] **F1** dump del kernel original + memboot + escritura de NAND (probar en consola de repuesto)
- [x] **F2 (base)** biblioteca, validación de mappers y selección de juegos
- [ ] **F2 (resto)** Clovershell + sincronización real de la selección
- [x] **F3 (base)** UI híbrida webview + progreso en vivo + cascarón nativo
- [ ] **F3 (resto)** icono, firma Developer ID, notarización, estados de error

## Pendiente / deuda

- Consolidar el binding de libusb (se usó un `felprobe` temporal, ya retirado).
- Manejo de reconexión tras `RunUbootCmd` (el dispositivo reenumera).
- Tests con un transporte falso para el framing FEL.

## UI

La app es un híbrido: el core .NET sirve la interfaz y emite eventos por SSE,
y un cascarón Swift (WKWebView) la muestra en una ventana nativa.

```
ui/HakchiShell.swift     ventana nativa + lanzador del core
ui/app.html              interfaz real (data-driven, sin valores hardcodeados)
ui/mockup.html           prototipo de diseño con estados de demo
src/hakchi-server/       HTTP + SSE + flujo de instalación
```

### Ejecutar

```sh
./scripts/build-app.sh       # compila shell + publica el core self-contained
./scripts/run-app.sh --demo  # abre la app con el flujo simulado
./scripts/run-app.sh         # modo real (requiere consola)
```

También se puede abrir la UI en el navegador, sin cascarón:

```sh
dotnet run --project src/hakchi-server -c Release -- --demo
open http://127.0.0.1:4789
```

### Protocolo de eventos

`GET /events` (SSE) emite JSON con `type`:

| Tipo | Payload |
|---|---|
| `snapshot` | estado completo al conectar (steps, progreso, logs) |
| `state` | `waiting` / `running` / `done` |
| `step` | `index`, `status` (`pending`/`active`/`done`) |
| `progress` | `percent`, `title`, `desc`, `chips[]` |
| `log` | `level`, `tag`, `message`, `time` |
| `device` | `board` |
| `done` | `summary`, `detail` |

Acciones: `POST /api/start`, `POST /api/cancel`, `GET /api/snapshot`.

Las capturas de pantalla son artefactos locales de desarrollo y no se incluyen
en el repositorio.


---

## Actualización de arquitectura (F1/F2)

```
src/HakchiMac.Usb/          libusb P/Invoke, enumeración, bulk
src/HakchiMac.Fel/          FEL, U-Boot, BootImage.ForceClovershell
src/HakchiMac.Clovershell/  CloverClient (exec/stdin/upload, flow control)
src/HakchiMac.Sync/         Motor F2 compartido:
  SyncCatalog.cs            selección + resolución de ROM/carátula
  GamePackager.cs           .desktop + ROM + PNG (sips) + CRC32 (NES/FDS/SNES)
  SnesSfrom.cs              conversión Canoe SFROM (LoROM/HiRom, presets, chips)
  DesktopBuilder.cs         formato .desktop de juego/carpeta/volver
  OriginalsBundle.cs        vendor/originals.tar (.desktop originales + iconos)
  SyncPlanner.cs            páginas de menú y carpetas opcionales
  SyncManifest.cs           manifiesto local JSON (token + SHA-256)
  SyncDiff.cs               incremental, borrado y limpieza segura
  SyncEngine.cs             plan → mount nandc → df → tar upload → prune → umount
  SaveArchive.cs            backup/restore de clover/profiles/0
  PayloadManifest.cs        SHA-256 esperado de los payloads GPL
  SaveArchive.cs            backup/restore clover/profiles/0
  SyncEngine.cs             reintentos/backoff Clover, NAND errors, reboot -f
src/hakchi-server/          HTTP + SSE, token de sesión, Flow install/sync/demo
src/hakchi-cli/             usb · fel · clover · install · sync · restore · saves · payload
```

### Esquema de seguridad del servidor

- Bind `127.0.0.1`; `AllowedHosts=localhost;127.0.0.1`.
- Middleware: cabeceras CSP/nosniff/frame-deny/referrer-policy.
- POST `/api/*`: valida `Origin` (si viene) y exige `X-Hakchi-Token`.
- El token es aleatorio por proceso (16 bytes, 32 hex) y se inyecta en
  `app.html` sustituyendo `__HAKCHI_TOKEN__` al servir `/`.
- `/api/install` y `/api/sync` exigen `{ "confirm": true }`; sync exige
  selección no vacía.
- Payloads verificados con SHA-256 (`PayloadManifest`) antes de instalar/sync.
- La UI traduce errores a estado `error` con botón **Reintentar**.

### Sync F2 (flujo real)

1. Resolver región: `hakchi eval 'echo "$sftype-$sfregion"'` o fallback
   `/newroot/etc/clover/{boardtype,REGION}` (`dp-nes` + `EUR_USA` → `nes-usa`).
2. Construir plan local: originales de `vendor/originals.tar` + selección
   empaquetada (`CLV-H-XXXXX`, `.desktop`, `.nes`, `.png`).
3. Montar `/dev/nandc` en `/tmp/nandc`; `df -k` con reserva de 2 MB.
4. Leer marca remota `.hakchi-mac.sync` y manifiesto local; calcular diff:
   - saltar archivos con mismo SHA-256 si el token remoto coincide,
   - borrar juegos/carpetas obsoletos (manifiesto + `ls` de la carpeta remota).
5. Crear directorios por lotes (`mkdir -p` ≤ ~500 chars).
6. Subir tandas en tar Ustar por stdin (`tar -x -C storage`, ≤3 MB/40 archivos)
   con fallback `cat > archivo` por archivo.
7. Escribir marca, `sync`, `umount`, guardar manifiesto.
8. `reboot -f` opcional (en kernel de RAM `reboot` normal no reinicia porque
   `/init` no lo atiende).

Detalles de formato:

- Juego: `Exec=/bin/clover-kachikachi-wr /var/games/<code>/<code>.nes
  --guest-overscan-dimensions 0,0,9,3 --initial-fadein-durations 3,2
  --volume 75 --enable-armet`, `Path=/var/saves/<code>`,
  `Icon=/var/games/<code>/<code>.png`.
- Carpetas: código `CLV-S-0000N`, `TestID=777`, `Exec=/bin/chmenu 00N
  /var/games`, iconos `folder.png`/`folder_back.png`; páginas en `001/`, `002/`.
- Saves: `Path=/var/saves/<code>` apunta a `/var/lib/clover/profiles/0/<code>`
  (nandc `clover/profiles/0`). El sync nunca toca esa ruta.

## Tests, smoke tests y CI

```bash
export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
./build.sh
dotnet run --project tests/Clover.Tests -c Release
dotnet run --project tests/Sync.Tests -c Release
./scripts/smoke-cli.sh      # payloads, dry-run none/carpetas, restore, saves, ayuda
./scripts/smoke-server.sh   # token, Origin, CSP, confirm, selección vacía, sync demo
./scripts/check-ui.sh       # estructura + node --check del JS
```

CI (`.github/workflows/ci.yml`): macOS + .NET 11 + Node 20 + libusb, build CLI
y servidor, Clover.Tests, Sync.Tests y los tres smoke checks.

## Distribución

`./scripts/notarize.sh` prepara firma Developer ID + hardened runtime +
notarytool + staple; requiere credenciales Apple (`SIGN_IDENTITY`, `APPLE_ID`,
`APPLE_TEAM_ID`, `APPLE_APP_PASSWORD`) y no se ejecuta en CI.

`./scripts/package-release.sh [version]` compila `HakchiMac.app`, verifica los
payloads, crea `dist/hakchi-mac-<version>.zip` con `ditto` y genera su SHA-256.
La app va firmada ad-hoc; Developer ID + notarización requieren credenciales
Apple y quedan pendientes.
