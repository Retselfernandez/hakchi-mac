# Roadmap de desarrollo

Objetivo: port nativo a macOS de hakchi2 CE, con UI propia y flujo guiado.

Estado 2026-12-27: F0/F0.5 validados en hardware real; F1 validado con una
instalación persistente de hakchi en una NES Classic; F2 validado en su MVP NES
(3 juegos añadidos + 30 originales visibles) mediante `scripts/sync-games.py`.

Leyenda: `[x]` hecho y probado · `[~]` implementado, sin probar en hardware · `[ ]` pendiente.

## Hecho

- [x] **F0 · USB + FEL nativo** en Apple Silicon (libusb, sin kext ni VM).
- [x] Verificación de board `0x00166700` en hardware real.
- [x] Backup del kernel original (4 MB, Android bootimg, SHA-256 registrado).
- [x] CLI `hakchi usb|fel` y app nativa (WKWebView + SSE).
- [x] Biblioteca con 605 juegos, carátulas, paginación y selección.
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
- [ ] Backup en consola (`hakchi getBackup2`) y partición de respaldo.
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
- [ ] Restauración del kernel original desde el dump (comando existente, no
      ensayado sobre la consola ya instalada).
- [ ] Manejo de reconexión/reintentos y errores de NAND.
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
- [ ] Carpetas (límite ~30/pantalla) y estructura configurable.
- [ ] Saves y save-states; control de capacidad (384 MB − reserva).
- [ ] Sync incremental y verificación de integridad (hoy re-sube los archivos).
- [ ] Integración en la app (botón Sync, progreso, selección → consola) y
      soporte SNES/cores.

## F3 · Producto (pendiente)

- [ ] Flujo real completo en la UI: detectar → verificar → backup → instalar → sync.
- [ ] Estados de error visibles (sin cable, board inesperado, desconexión).
- [ ] Firma Developer ID + notarización; icono final.
- [ ] Tests: transporte falso para framing FEL y Clovershell.
- [ ] Documentación de usuario y de recuperación (brick → reflash).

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
