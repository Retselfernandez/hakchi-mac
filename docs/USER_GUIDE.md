# Guía de usuario — hakchi-mac

Guía práctica para usar **hakchi-mac** con una NES Classic (SNES Classic pendiente
de soporte de sync). Todo el proceso es local: la app escucha solo en
`127.0.0.1`, no hay telemetría ni llamadas salientes.

## 1. Requisitos

- macOS 13+ (Apple Silicon; probado en macOS 26, M2)
- Conexión USB-C con hub/adaptador que tenga **puertos USB-A de datos**
- Cable **micro-USB de datos** (no solo carga)
- Alimentación de 5 V para la consola (el hub Ugreen suele darla; el cargador de
  1 A sirve para comprobar que la consola enciende)
- Un **backup del kernel original** en `~/Documents/hakchi/dumps/kernel-*.bin`
  antes de cualquier escritura de kernel

Para compilar/ejecutar desde el repositorio:

```bash
brew install dotnet libusb
./build.sh
./scripts/build-app.sh
./scripts/run-app.sh          # app nativa (modo real)
./scripts/run-app.sh --demo   # simulación sin consola
```

## 2. Estados de la consola en la app

| Estado | Qué significa | Qué hacer |
|---|---|---|
| **Esperando consola** | No hay dispositivo USB | Conecta el cable al hub; revisa que el LED encienda |
| **FEL detectado** | Consola en modo boot ROM (`1f3a:efe8`, full-speed) | Pulsa **Verificar consola** antes de continuar |
| **Consola verificada** | Board `0x00166700` comprobado | Ya puedes hacer backup o instalar |
| **Consola en modo normal** | Consola encendida con stock (`057e:2041`) o hakchi (`04e8:6863`) | Apágala y enciende con **Reset** pulsado para FEL |
| **Consola en modo RAM** | Kernel de RAM con Clovershell (`1f3a:efe8`, high-speed) | Lista para sincronizar juegos (o cancelar y reiniciar) |

### Entrar en modo FEL

1. Con la consola apagada, mantén pulsado **Reset**.
2. Enciende (**Power ON**) y espera **3 segundos**.
3. Suelta **Reset**.
4. Si el Mac no la ve: desconecta y reconecta el hub Ugreen, o cambia el hub al
   otro puerto USB-C del Mac, y repite.

Si el **LED no enciende**, no le llega corriente: revisa que el cable micro-USB
esté bien metido en la consola y en un puerto USB-A del hub; prueba el otro
puerto del hub o el cargador de 1 A para descartar cable/conector.

## 3. Instalación de hakchi (F1)

1. Entra en **modo FEL** y pulsa **Verificar consola**.
2. Pulsa **Hacer backup**: se lee la partición de arranque y se guarda en
   `~/Documents/hakchi/dumps/kernel-AAAAMMDD-HHMMSS.bin` (4 MB).
3. Pulsa **Instalar hakchi** y confirma el modal. La app:
   - sube `boot-clover.img` a RAM (memboot, no escribe flash),
   - espera Clovershell,
   - transfiere `basehmods` + `hakchi.hmod` original,
   - ejecuta `boot` para flashear uboot/boot2.
4. No desconectes ni apagues durante el flasheo. Al terminar, la consola se
   reinicia en hakchi y aparece el splash + los 30 juegos originales.

> El `hakchi.hmod` original es el que se instala. Un boot con ramdisk parcheado
> no pasa `sntool check` y `flashBoot2` falla sin flashear; por eso el boot
> parcheado solo se usa en el kernel de RAM.

## 4. Biblioteca y selección

- ROMs: `~/Documents/hakchi/roms/nes` (y `snes`, pendiente de soporte de sync).
- Carátulas: `~/Documents/hakchi/roms/covers/<nombre-del-rom>.jpg|png`.
- Abre **Biblioteca**, busca/filtra, selecciona juegos compatibles y pulsa
  **Guardar selección**. La selección se guarda en
  `~/Library/Application Support/hakchi/selection.json`.
- No se incluyen ROMs, carátulas ni dumps en el repositorio.

## 5. Sincronizar juegos (F2)

1. Elige los juegos en **Biblioteca**.
2. Pulsa **Sincronizar consola** y confirma. Por defecto la casilla de carpetas
   está **desmarcada**: todos los juegos van en una sola lista.
3. Si la consola está en hakchi normal, apágala y entra en **FEL** (Reset +
   encender). La app espera a FEL, hace memboot, sincroniza y reinicia sola
   (`reboot -f`). Si ya está en kernel de RAM (Clovershell), lo usa directo.
4. Mira la tele: aparecen los originales (30) + los juegos seleccionados.

Qué hace el sync por dentro:

- Genera `<code>.desktop` + ROM + `<code>.png` (carátula 512 px) en
  `hakchi/games/<sftype>-<sfregion>/<code>/`:
  - NES `.nes` → Kachikachi, código `CLV-H-…`;
  - FDS `.fds` → Kachikachi (quita cabecera FDS), código `CLV-D-…`;
  - SNES `.sfc/.smc/.sfrom` → Canoe/SFROM, código `CLV-U-…` (validar en hardware).
- Incluye los 30 `.desktop` originales para que la UI no los oculte.
- **Incremental**: si repites el sync sin cambios, no vuelve a subir archivos
  (segunda pasada: 0 subidos / N sin cambios).
- **Limpieza**: los juegos que quites de la selección se borran de la consola.
- **Capacidad**: comprueba `df -k` antes de subir y reserva 2 MB de margen.
- **Saves preservados**: solo toca la carpeta de juegos; los perfiles/saves en
  `clover/profiles/0` no se borran al quitar o volver a añadir un juego.
- **Carpetas opcionales**: si marcas la casilla (o `--folders auto`), los juegos
  se reparten en páginas de ~30 con una carpeta "Más juegos" y "Volver".

### CLI equivalente

```bash
./hakchi sync --dry-run --folders none   # previsualiza sin consola
./hakchi sync --folders none             # requiere Clovershell activo
./hakchi sync --folders none --reboot    # sincroniza y reinicia
./hakchi sync --folders auto --max-per-folder 30
./hakchi sync --only-originals           # solo los 30 originales
```

## 6. Saves y save-states

Con la consola en kernel de RAM (Clovershell):

```bash
# Backup de todo el perfil (saves + save-states) en un tar
./hakchi saves backup
./hakchi saves backup --out ~/Documents/hakchi/saves-2026.tar

# Restaurar (sobrescribe/añade saves; exige --yes)
./hakchi saves restore ~/Documents/hakchi/saves-2026.tar --yes
```

Los backups de saves no se borran al sincronizar juegos.

## 6b. Backup2 de la consola

Con Clovershell activo:

```bash
./hakchi clover backup2 --out ~/Documents/hakchi/dumps/backup2.img
```

Guarda la imagen de backup2 (Android bootimg) que mantiene el hmod de hakchi.

## 6c. Splash de arranque propio

El splash de arranque (imagen 1280×720 con el logo original intacto, crédito
**developed by Retsel** y URL `https://retselfernandez.github.io/hakchi-mac/`) está en `ui/splash.png`.

```bash
./hakchi splash set --dry-run       # valida el PNG sin consola
./hakchi splash set --reboot        # lo aplica y reinicia (requiere Clovershell)
./hakchi splash set otro.png --dry-run
./hakchi splash reset --reboot      # vuelve al splash original de hakchi
```

Cómo funciona: se copia a `hakchi/rootfs/etc/boot.png` en la partición de
datos (`nandc`); el `preinit` de hakchi muestra `boot.png` antes que
`hakchi.png`, así que **no se modifica el hmod ni el kernel** y es reversible
borrando `boot.png`. La imagen original de hakchi (`hakchi.png`) queda intacta.

## 7. Restaurar el kernel original (volver a stock)

> Operación destructiva: quita hakchi del arranque. Hazlo solo si quieres
> volver al firmware original o recuperar una consola.

```bash
./hakchi restore --list          # ver backups disponibles
./hakchi restore                 # muestra el más reciente y pide --yes
./hakchi restore --yes           # flashea el kernel stock
./hakchi restore --dump ~/Documents/hakchi/dumps/kernel-XXX.bin --yes
```

Requiere Clovershell activo (kernel de RAM). Si la consola no arranca, sigue
[docs/RECOVERY.md](RECOVERY.md).

## 8. Seguridad

- La app escucha solo en `127.0.0.1`, valida `Host` y `Origin` en POST.
- Cada arranque genera un **token de sesión** embebido en la página; todos los
  POST a `/api/*` exigen `X-Hakchi-Token` (sin él: `403`).
- Los payloads (`fes1.bin`, `uboot.bin`, `boot.img`, `basehmods.tar`,
  `hakchi.hmod`, `originals.tar`) se verifican contra su **SHA-256** antes de
  usarse. Puedes comprobarlos a mano:
  `./hakchi payload verify`.
- Las acciones destructivas exigen confirmación en la UI o `--yes` en CLI.

## 9. Problemas frecuentes

| Síntoma | Causa probable | Solución |
|---|---|---|
| LED apagado | Micro-USB flojo / puerto del hub | Reasienta cable, prueba otro USB-A del hub o el cargador de 1 A |
| FEL no aparece | Hub en puerto USB-C “malo” / secuencia | Cambia el hub al otro USB-C del Mac, quita/reconecta hub, repite Reset+Power |
| “Tiempo agotado esperando FEL” | No se entró en FEL a tiempo | Entra en FEL y pulsa **Reintentar** o sincroniza de nuevo |
| “La consola no volvió como Clovershell” | Cable desconectado o memboot falló | Revisa cable/alimentación, vuelve a FEL y reintenta |
| No aparecen los originales | Faltan sus `.desktop` en la carpeta de juegos | Usa `./hakchi sync` (siempre sube los 30 originales) |
| “El servidor rechazó la petición (403)” | Token de sesión caducado tras reiniciar la app | Recarga la ventana/app |
| Saves no aparecen tras restaurar | La consola no se reinició | Reinicia la consola |

Para desarrollo y pruebas sin consola: `./scripts/run-app.sh --demo`,
`dotnet run --project tests/Sync.Tests -c Release`, `./scripts/smoke-server.sh`,
`./scripts/smoke-cli.sh` y `./scripts/check-ui.sh`.
