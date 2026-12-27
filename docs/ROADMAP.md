# Roadmap de desarrollo

Objetivo: port nativo a macOS de hakchi2 CE, con UI propia y flujo guiado.

Estado 2026-12-27: F0/F0.5 validados en hardware real; F1 validado con una
instalación persistente de hakchi en una NES Classic; F2 NES validado en
hardware con **39 juegos** (30 originales + 9 añadidos) en lista única, sync
incremental (segunda pasada 0 archivos subidos), limpieza, control de capacidad
y reinicio automático (`reboot -f`). Carpetas opcionales implementadas;
SNES/cores y validación de la instalación desde la app pendientes.

Leyenda: `[x]` hecho y probado · `[~]` implementado, sin probar en hardware · `[ ]` pendiente.

## Hecho

- [x] **F0 · USB + FEL nativo** en Apple Silicon (libusb, sin kext ni VM).
- [x] Verificación de board `0x00166700` en hardware real.
- [x] Backup del kernel original (4 MB, Android bootimg, SHA-256 registrado).
- [x] CLI `hakchi usb|fel` y app nativa (WKWebView + SSE).
- [x] Biblioteca con 607 juegos, carátulas, paginación y selección.
- [x] Icono, crédito, LED reactivo al estado FEL.
- [x] **F0.5 · Vigilante USB en vivo** y botón "Verificar consola"
      (detecta FEL/normal/sin consola sin pulsar nada; verificación sin escritura).
- [x] **F1 · Instalación persistente** en hardware: `./hakchi clover install --yes
      --hmod vendor/hakchi.hmod` con el `hakchi.hmod` **original** (flashea boot2); tras reiniciar aparece el
      splash de hakchi y los 30 juegos originales.
- [x] **Hallazgo clave**: un `boot.img` con ramdisk parcheado no pasa
      `sntool check -f` y `flashBoot2` falla en silencio (exit 1). Para el
      sistema instalado se usa el hmod original; el boot parcheado
      (`boot-clover.img`) solo se usa en el memboot de RAM.
- [x] **F2 · MVP NES** (`scripts/sync-games.py`): empaqueta `.desktop` + ROM +
      carátula PNG, calcula el código `CLV-H-XXXXX` desde el CRC32 y sube por
      Clovershell a `hakchi/games/<sftype>-<sfregion>/`. Incluye los 30
      `.desktop` originales para que la UI no los oculte.
- [x] Validado en la NES Classic del usuario con **Circus Charlie**, **M.C. Kids**
      y **Little Nemo - The Dream Master**: los 3 nuevos + los 30 originales
      aparecen en el menú tras reiniciar.
- [x] **F2 · Motor C# compartido** (`src/HakchiMac.Sync`): empaquetado NES,
      `vendor/originals.tar` (490 `.desktop` + iconos de carpeta), planificador
      de menú/carpetas, manifiesto incremental con token remoto, diff/limpieza,
      comprobación de capacidad (`df -k`) y tests (`tests/Sync.Tests`).
- [x] **CLI `hakchi sync`** con `--dry-run`, `--folders none|auto`,
      `--max-per-folder`, `--only-originals`, `--region`, `--no-prune`,
      `--reboot`. `scripts/sync-games.py` queda como wrapper de compatibilidad.
- [x] **Validación en hardware de segunda tanda**: 9 juegos añadidos
      (Circus Charlie, M.C. Kids, Little Nemo, los 4 Ninja Turtles, R.C. Pro-Am
      y Baseball Stars) + 30 originales visibles en una sola lista (39 juegos).
      Primera pasada: 57 archivos / 5,34 MB por tar sobre Clovershell; segunda
      pasada incremental: 0 subidos / 57 sin cambios; `reboot -f` devuelve la
      consola a hakchi instalado (`04e8:6863 classic`).
- [x] **Región sin variables de entorno**: si `hakchi eval` no devuelve
      `$sftype-$sfregion`, se lee `/newroot/etc/clover/{boardtype,REGION}`
      (`dp-nes` + `EUR_USA` → `nes-usa`).
- [x] **App**: endpoint `/api/sync`, modal y botón "Sincronizar consola",
      estados de flujo (`flowMode`), detección de Clovershell high-speed
      (`1f3a:efe8` → `clover`) y de hakchi instalado (`04e8:6863` → `normal`).
      UI del modal y biblioteca probada en navegador (sin errores de consola).
- [~] **`hakchi restore`**: restaura el kernel stock desde el último backup
      (`--list`, `--dump`, exige `--yes`). Implementado; no ensayado en la
      consola instalada para no revertir hakchi sin pedirlo.

- [x] **Seguridad (sin consola)**: token de sesión aleatorio por proceso
      (`X-Hakchi-Token` en todo POST `/api/*`), validación de Origin/Host,
      cabeceras CSP, y manifiesto SHA-256 de payloads
      (`PayloadManifest`, `hakchi payload verify`, verificado antes de
      instalar/sincronizar).
- [x] **UI sin consola**: estado de error con botón "Reintentar", validación de
      selección vacía, `flowMode` sync, flujo demo de sync (`--demo`) y prueba
      Playwright del modal + sync demo sin errores de consola.
- [x] **Tests/CI**: `tests/Sync.Tests` ampliado (payloads), `scripts/smoke-cli.sh`,
      `scripts/smoke-server.sh` (token/Origin/CSP/confirm/selección vacía/sync
      demo, HOME aislado), `scripts/check-ui.sh`; CI macOS con build, tests y
      smoke checks en verde.
- [x] **Documentación**: `docs/USER_GUIDE.md`, `docs/RECOVERY.md`,
      `docs/COMPATIBILITY.md` y `docs/DEVELOPMENT.md` actualizado.
- [x] **Distribución**: `scripts/package-release.sh` (verifica payloads, compila
      la app, crea `dist/hakchi-mac-<version>.zip` + SHA-256 con `ditto`).

- [~] **SNES/SFROM (Canoe)** (`SnesSfrom.cs`): detección LoROM/HiROM,
      cabecera copiadora de 512 bytes, 40 presets de hakchi2 CE, chips
      SFX/DSP1/SA1, `SfromHeader1/2` (48+48 bytes), `.desktop` Canoe `CLV-U-…`,
      `SaveCount=3` con SRAM. Tests unitarios y dry-run con 3/4 ROMs SNES de la
      biblioteca (Astrohawk sin cabecera válida se omite con aviso). Pendiente
      validar en SNES Classic.
- [~] **FDS**: quita cabecera `FDS` de 16 bytes, CRC tras cabecera, código
      `CLV-D-…`, `.desktop` Kachikachi con
      `--fds-auto-disk-side-switch-on-keypress`. Tests y dry-run; pendiente
      probar en NES Classic y parches IPS.
- [~] **Robustez NAND/USB**: `ExecuteRetry` con backoff en SyncEngine (mount,
      mkdir, ls, rm, tar, fallback cat, marker, umount con reintento en
      exit!=0) y mensajes de error por etapa. Pendiente prueba real de fallos.
- [~] **`hakchi clover backup2`**: lee `hakchi haveBackup2` + `hakchi getBackup2`
      y guarda/valida un Android bootimg (`ANDROID!`). Pendiente hardware.
- [x] **Flujo demo de instalación**: `RunDemo` termina en backup parcial y
      `Install()` en `--demo` simula memboot/Clovershell/módulos/boot; smoke
      server y Playwright validan backup → modal → instalación → done.
- [x] **Plan de pruebas de consola**: `docs/CONSOLE_TESTS.md` (T1–T15 con pasos,
      resultados esperados, evidencia y criterio de cierre).
- [x] **Splash de arranque propio**: `ui/splash.png` (1280×720, logo
      hakchi-mac intacto + “developed by Retsel” + URL de la landing) y CLI
      `hakchi splash set [archivo] [--dry-run] [--reboot]` / `reset`
      (`SplashImage.cs`, validación PNG 1280×720, copia a
      `nandc:hakchi/rootfs/etc/boot.png`, `wc -c`, `sync`+`umount`). No toca el
      hmod ni el kernel; reversible. Tests + dry-run en smoke CLI.
- [~] **Notarización preparada**: `scripts/notarize.sh` (Developer ID +
      hardened runtime + notarytool + staple); requiere credenciales Apple.

## F1 · Instalación (validado en hardware; pendientes menores)

- [x] `memboot`: subir `boot-clover.img` a RAM (`transfer_base_m`) y ejecutar
      `boota` con U-Boot (sin escribir flash). CLI + `scripts/memboot.sh`.
      `BootImage.ForceClovershell` parchea la cmdline (ventana de 512 bytes en
      offset 64) para habilitar Clovershell en el kernel de RAM.
- [x] Port de **Clovershell**: cliente (connect, ping, exec, stdin/upload con
      control de flujo) en `HakchiMac.Clovershell`; validado con transporte
      falso (`tests/Clover.Tests`) y en hardware.
- [x] Backup rápido en la app: un solo comando de U-Boot y progreso por bytes
      (antes: 32 comandos, ~3 min).
- [~] Backup en consola: `hakchi clover backup2 [--out archivo]` implementado
      (`haveBackup2`/`getBackup2`, validación `ANDROID!`); pendiente hardware.
- [x] Escritura/validación de kernel: `hakchi clover check-kernel` y
      `flash-kernel --yes` (`sntool` + `hakchi flashBoot2`).
- [x] Instalación completa: `hakchi install [--yes]` orquesta
      FEL → memboot → Clovershell → config + basehmods + hakchi.hmod → `boot`
      (el script del hmod flashea uboot y boot2). Validada de forma persistente
      con `hakchi clover install --yes --hmod vendor/hakchi.hmod`.
- [~] `sunxi-part grow` (GrowTask): `hakchi clover grow [--yes]` (dry-run por
      defecto; exige un ciclo de reboot y volver a memboot). No ejecutado aún.
- [~] Integración en la app: `/api/install` orquesta memboot → Clovershell →
      hmods → boot, con progreso/logs; paso 4 y modal de confirmación en la UI.
      Payloads (`boot-clover.img` como `boot.img` + `hakchi.hmod` original)
      incluidos en el bundle. La instalación real se validó por CLI, no aún
      desde la app.
- [~] Verificación post-install: `hakchi clover verify` (uname, df, versión).
- [~] Restauración del kernel original desde el dump (`hakchi restore [--yes]`):
      implementado con `--list`/`--dump`; no ejecutado sobre la consola instalada.
- [~] Manejo de reintentos/backoff y errores por etapa en SyncEngine; pendiente
      probar desconexiones reales en hardware.
- [x] Prueba completa en consola real (NES Classic del usuario): instalación
      persistente, reinicio y biblioteca completa visible.

## F2 · Sincronización de juegos (MVP NES validado)

- [x] Empaquetado de ROMs al formato de la consola:
      `hakchi/games/<sftype>-<sfregion>/<code>/<code>.desktop` +
      `<code>.nes` + `<code>.png` (carátula 512 px);
      `Exec=/bin/clover-kachikachi-wr /var/games/<code>/<code>.nes ...`,
      `Path=/var/saves/<code>`, `Icon=/var/games/<code>/<code>.png`.
- [x] Subida por Clovershell montando `/dev/nandc` en `/tmp/nandc`
      (`mkdir` en lotes por el límite de línea del shell), `sync` y `umount`.
- [x] Incluir los 30 `.desktop` originales (`/var/squashfs/...`) en la misma
      carpeta, porque el bind mount de `/var/games` oculta el squashfs original.
- [x] Código de juego derivado del CRC32 (`CLV-H-XXXXX`, patrón de hakchi2 CE).
- [x] Subida eficiente por tandas: tar Ustar por stdin (hasta 3 MB / 40 archivos)
      con fallback automático a `cat > archivo` por archivo.
- [x] Sync incremental y limpieza: manifiesto local + marca remota
      `.hakchi-mac.sync`; se saltan archivos sin cambios, se borran juegos
      quitados (por manifiesto y por inspección de la carpeta remota) y se
      escribe el manifiesto solo tras `sync` + `umount`.
- [x] Control de capacidad: `df -k` sobre `/tmp/nandc` con reserva de 2 MB;
      aborta antes de subir si no cabe.
- [x] Saves preservados: el sync solo toca `hakchi/games/<region>`; los perfiles
      (`/var/lib/clover/profiles/0/<code>`, en nandc `clover/profiles/0`) no se
      modifican al quitar/volver a añadir juegos.
- [~] Carpetas opcionales (`--folders auto --max-per-folder 30`): páginas
      `001/`, `002/` con `Exec=/bin/chmenu 00N /var/games`, `TestID=777`,
      iconos `folder.png`/`folder_back.png` y `CLV-S-0000N`; plan y tests
      validados, **no probadas en pantalla** (el usuario eligió `--folders none`).
- [~] Integración en la app (botón Sync, modal, progreso, selección → consola,
      flujo FEL → memboot → sync → `reboot -f`): implementada y UI probada en
      navegador; falta ejecutar el sync real desde la UI con la consola en FEL.
- [~] Soporte SNES Canoe/SFROM implementado (ver HECHO); pendiente validación
      en SNES Classic. RetroArch/cores adicionales: pendientes.
- [~] Soporte FDS implementado; pendiente hardware y parches IPS.
- [x] Backup/restauración de saves y save-states: `hakchi saves backup
      [--out archivo.tar]` y `hakchi saves restore archivo.tar --yes`
      (tar de `clover/profiles/0` en nandc; restore exige `--yes`).

## F3 · Producto (pendiente)

- [~] Flujo real completo en la UI: detectar → verificar → backup → instalar → sync.
      Implementado; backup/instalación real hechos por CLI y sync por CLI;
      falta prueba end-to-end desde la UI.
- [ ] Estados de error visibles (sin cable, board inesperado, desconexión).
- [~] Empaquetado `.zip` + SHA-256 listo (`scripts/package-release.sh`);
      falta firma Developer ID + notarización (requiere credenciales Apple).
- [x] Tests: transporte falso para framing FEL y Clovershell (`tests/Clover.Tests`)
      y motor de sync (`tests/Sync.Tests`).
- [x] CI (`.github/workflows/ci.yml`: macOS + .NET 11 + Node + libusb, build,
      Clover.Tests, Sync.Tests, smoke CLI/servidor y check UI).
- [x] Documentación de recuperación (brick → reflashear) y guía de usuario.

## Reglas de seguridad

1. Antes de cualquier flash debe existir el backup del kernel original.
2. El backup del kernel se copia fuera del Mac antes de cualquier flash.
3. Toda operación destructiva pide confirmación explícita en la UI / `--yes`.
4. Si falla un flasheo, el dispositivo queda en FEL y se puede reintentar.
5. El `hakchi.hmod` que se instala es el original; el boot parcheado es solo
   para el kernel de RAM (no se flashea).

## Notas técnicas para F1

- **Clovershell**: el kernel de RAM reenumera como `1f3a:efe8` con endpoints
  `0x81` (IN) y `0x01` (OUT). Tramas: `cmd(1) + arg(1) + len(2, LE) + payload`.
  Comandos: `PING/PONG`, `SHELL_NEW_REQ/RESP/IN/OUT/CLOSED`, `EXEC_*`.
  Fuente de referencia: `Hakchi2-CE/hakchi_gui/Clovershell/`.
- **Memboot**: subir `boot.img` a `transfer_base_m` (0x47400000) y ejecutar
  `boota 0x47400000` con U-Boot. No persiste en flash; un corte de corriente
  vuelve al estado original.
- **Escritura**: `hakchi flashBoot2 /kernel.img` desde el shell de la consola,
  tras el memboot. Requiere subida de archivo por sesión shell.
