# Roadmap de desarrollo

Objetivo: port nativo a macOS de hakchi2 CE, con UI propia y flujo guiado.
La consola no se toca (ni se escribe) hasta que el desarrollo esté completo y
probado.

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

## F1 · Instalación (pendiente)

- [~] `memboot`: subir `boot.img` a RAM (`transfer_base_m`) y ejecutar
      `boota` con U-Boot (sin escribir flash). CLI + `scripts/memboot.sh`.
- [~] Port de **Clovershell**: cliente mínimo (connect, ping, exec, stdin/upload)
      en `HakchiMac.Clovershell`, validado con transporte falso
      (`tests/Clover.Tests`). CLI: `hakchi clover ping|exec|upload`.
- [~] Backup rápido en la app: un solo comando de U-Boot y progreso por bytes
      (antes: 32 comandos, ~3 min).
- [ ] Backup en consola (`hakchi getBackup2`) y partición de respaldo.
- [~] Escritura/validación de kernel: `hakchi clover check-kernel` (sube y valida,
      sin escribir) y `flash-kernel --yes` (`sntool` + `hakchi flashBoot2`).
- [~] Instalación completa: `hakchi install [--yes]` orquesta
      FEL → memboot → Clovershell → config + basehmods + hakchi.hmod → `boot`
      (el script del hmod flashea uboot y boot2).
- [~] `sunxi-part grow` (GrowTask): `hakchi clover grow [--yes]` (dry-run por
      defecto; exige un ciclo de reboot y volver a memboot).
- [~] Integración en la app: `/api/install` orquesta memboot → Clovershell →
      hmods → boot, con progreso/logs; paso 4 y modal de confirmación en la UI.
      Payloads (basehmods, hakchi.hmod, boot.img) incluidos en el bundle.
- [~] Verificación post-install: `hakchi clover verify` (uname, df, versión).
- [ ] Restauración del kernel original desde el dump.
- [ ] Manejo de reconexión/reintentos y errores de NAND.
- [ ] Prueba completa en consola de repuesto antes de la del usuario.

## F2 · Sincronización de juegos (pendiente)

- [ ] Empaquetado de ROMs al formato de la consola (`.desktop`, ROM, carátula).
- [ ] Carpetas (límite ~30/pantalla) y estructura configurable.
- [ ] Saves y save-states; control de capacidad (384 MB − reserva).
- [ ] Sync incremental y verificación de integridad.

## F3 · Producto (pendiente)

- [ ] Flujo real completo en la UI: detectar → verificar → backup → instalar.
- [ ] Estados de error visibles (sin cable, board inesperado, desconexión).
- [ ] Firma Developer ID + notarización; icono final.
- [ ] Tests: transporte falso para framing FEL y Clovershell.
- [ ] Documentación de usuario y de recuperación (brick → reflash).

## Reglas de seguridad

1. Nada de escrituras hasta que F1 esté implementado y probado en repuesto.
2. El backup del kernel se copia fuera del Mac antes de cualquier flash.
3. Toda operación destructiva pide confirmación explícita en la UI.
4. Si falla un flasheo, el dispositivo queda en FEL y se puede reintentar.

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
