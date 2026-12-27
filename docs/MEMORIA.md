# Memoria del proyecto — hakchi-mac

Bitácora viva del desarrollo. Última actualización: **2026-12-27**.

## Resumen

Port nativo a macOS de hakchi2 CE (CLI + app Swift/WKWebView + servidor .NET
local + biblioteca de juegos + sync por Clovershell). Desarrollado por
**@Retsel** · GPL-3.0 · landing: https://retselfernandez.github.io/hakchi-mac/

## Estado actual (validado en hardware)

- **Consola**: NES Classic del usuario con hakchi instalado de forma
  persistente (hmod original, `04e8:6863 classic`).
- **Juegos en consola**: **39** visibles en una sola lista (`--folders none`):
  - 30 originales;
  - 9 añadidos: Circus Charlie, M.C. Kids, Little Nemo - The Dream Master,
    Teenage Mutant Ninja Turtles I–III y Tournament Fighters, R.C. Pro-Am
    (PRG1) y Baseball Stars.
- **Sync F2 NES validado en hardware**:
  - primera pasada: 57 archivos / 5,34 MB por tar sobre Clovershell;
  - segunda pasada incremental: **0 subidos / 57 sin cambios**;
  - limpieza de juegos quitados, comprobación de capacidad y `sync` + `umount`;
  - reinicio automático con `reboot -f` (la consola vuelve a hakchi instalado).
- **Splash propio validado (T16)**: `ui/splash.png` 1280×720 con el logo
  original intacto, crédito **“developed by Retsel”** (sin `@`), sin subtítulo
  y URL `https://retselfernandez.github.io/hakchi-mac/`. Se aplica como
  `nandc:hakchi/rootfs/etc/boot.png`; reiniciado y confirmado visualmente por
  @Retsel. No toca el hmod ni el kernel.
- **Seguridad**: servidor solo `127.0.0.1`, Host allowlist, Origin check,
  token de sesión `X-Hakchi-Token` en todo POST `/api/*`, CSP/nosniff/frame-deny,
  manifiesto SHA-256 de los 6 payloads (`hakchi payload verify`).
- **CI**: GitHub Actions en macOS (build CLI + servidor, Clover.Tests,
  Sync.Tests, smoke CLI/servidor/UI) en verde.

## Implementado fuera de la consola

- **Motor de sync C#** (`src/HakchiMac.Sync`): empaquetado NES/FDS/SNES,
  originales (`.desktop`), planificador de menú/carpetas, manifiesto
  incremental con token remoto, diff/limpieza, capacidad, reintentos/backoff,
  `reboot -f`.
- **SNES/SFROM (Canoe)**: detección LoROM/HiROM, cabecera copiadora de 512 B,
  40 presets, chips SFX/DSP1/SA1, `SfromHeader1/2` (48+48 B), `.desktop`
  `CLV-U-…`, `SaveCount=3` con SRAM. Probado con tests y dry-run de la
  biblioteca (3 ROMs convertidas; Astrohawk sin cabecera válida se omite).
  **Pendiente validar en SNES Classic.**
- **FDS**: quita cabecera `FDS` de 16 B, CRC tras cabecera, `CLV-D-…`,
  `.desktop` Kachikachi con `--fds-auto-disk-side-switch-on-keypress`.
  **Pendiente probar en NES Classic** y parches IPS.
- **CLI**: `usb`, `fel`, `clover` (`ping/exec/upload/check-kernel/flash-kernel/
  install/grow/verify/backup2`), `install`, `sync`, `restore`, `saves
  backup|restore`, `payload verify`, `splash set|reset`.
- **App**: Biblioteca + selección, modal de sync (carpetas desmarcadas por
  defecto), `/api/sync`, `/api/install`, estados de error con reintento,
  detecta FEL / normal / Clovershell / hakchi instalado, flujo demo completo
  backup → instalación → sync probado con Playwright sin errores de consola.
- **Distribución**: `scripts/package-release.sh` genera
  `dist/hakchi-mac-<version>.zip` + SHA-256; `scripts/notarize.sh` preparado
  (requiere credenciales Apple).
- **Tests**: `tests/Clover.Tests`, `tests/Sync.Tests`, `scripts/smoke-cli.sh`,
  `scripts/smoke-server.sh`, `scripts/check-ui.sh`.

## Documentación

- [README.md](../README.md) / [README.es.md](../README.es.md)
- [USER_GUIDE.md](USER_GUIDE.md) — uso de app y CLI
- [RECOVERY.md](RECOVERY.md) — recuperación y vuelta a stock
- [COMPATIBILITY.md](COMPATIBILITY.md) — mappers, regiones, límites
- [CONSOLE_TESTS.md](CONSOLE_TESTS.md) — plan de pruebas en hardware (T1–T16)
- [ROADMAP.md](ROADMAP.md) — fases y checklist
- [AUDIT.md](AUDIT.md) — auditoría, bugs corregidos y porcentaje (~91 %)
- [DEVELOPMENT.md](DEVELOPMENT.md) — arquitectura y referencia técnica
- Landing: [index.html](index.html)

## Próximos pasos: pruebas con consola

1. **T3** — instalación completa desde la app (modal → flash → reinicio).
2. **T4 / T15** — sync real desde la UI, con y sin carpetas en pantalla.
3. **T6** — quitar un juego y comprobar que los saves se conservan.
4. **T7** — carpetas opcionales (`--folders auto`) visibles en la TV.
5. **T8 / T9** — SNES/SFROM en SNES Classic y FDS en NES Classic.
6. **T10** — `saves backup` / `saves restore` (incluye save-states).
7. **T11** — `restore --yes` a stock y reinstalación de hakchi.
8. **T12 / T13** — `grow`, `verify` final y `clover backup2`.
9. **T14** — cancelación, desconexión y reintentos reales.
10. **`splash reset`** — probar el retorno al splash original de hakchi.
11. **Notarización** — ejecutar `scripts/notarize.sh` con credenciales Apple.
12. **RetroArch cores / parches IPS FDS** — bloques pendientes.

Cada prueba tiene pasos, resultado esperado y hueco de evidencia en
[CONSOLE_TESTS.md](CONSOLE_TESTS.md); cualquier fallo se corrige y se registra
en la tabla de incidencias.

## Datos útiles

- Biblioteca local: `~/Documents/hakchi/roms` (no se sube al repo).
- Selección: `~/Library/Application Support/hakchi/selection.json`.
- Manifiesto sync: `~/Library/Application Support/hakchi/sync-manifest.json`.
- Backup kernel: `~/Documents/hakchi/dumps/kernel-*.bin`
  (stock: `kernel-20261211-104853.bin`, 4 MB).
- Repo: https://github.com/Retselfernandez/hakchi-mac (privado).
- Landing: https://retselfernandez.github.io/hakchi-mac/
