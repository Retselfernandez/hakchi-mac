# Plan de pruebas con consola — NES Classic

Objetivo: validar en hardware real todo lo implementado sin consola y cerrar
los huecos que quedan. Cada prueba tiene pasos, resultado esperado y un hueco
para evidencia/incidencias. **No ejecutar T10/T11 sin backup verificado.**

## Preparación

- [ ] Backup del kernel en `~/Documents/hakchi/dumps/kernel-*.bin` (4 MB) y copia
      fuera del Mac. Verificar hash:
      `shasum -a 256 ~/Documents/hakchi/dumps/kernel-*.bin`.
- [ ] Hub Ugreen en el puerto USB-C que funcionó (bus 1) y cable micro-USB en
      USB-A del hub; LED de la consola enciende.
- [ ] `./hakchi payload verify` en verde.
- [ ] App reconstruida: `./scripts/build-app.sh` y reiniciada
      (`./scripts/run-app.sh`).
- [ ] Guardar selección actual de 9 juegos (TTY: `selection.json`).
- [ ] TV encendida y mando de la consola a mano.

Secuencia FEL estándar: consola apagada → **Reset** pulsado → **Power ON** →
esperar 3 s → soltar **Reset**. Si no aparece `1f3a:efe8`, quitar/reconectar
hub Ugreen y repetir.

## Matriz de pruebas

| ID | Prueba | Requiere | Estado |
|---|---|---|---|
| T1 | Detección FEL/Clovershell/hakchi + verificar board | NES Classic | ☐ |
| T2 | Backup de kernel desde la app | NES Classic | ☐ |
| T3 | Instalación completa desde la app (modal → flash → reinicio) | NES Classic | ☐ |
| T4 | Sync real desde la app (lista única, 39 juegos) | NES Classic | ☐ |
| T5 | Incremental desde CLI/UI (0 archivos subidos) | Clovershell | ☐ |
| T6 | Quitar un juego y conservar saves | NES Classic | ☐ |
| T7 | Carpetas opcionales (`--folders auto`) en pantalla | NES Classic | ☐ |
| T8 | SNES/SFROM en SNES Classic (Canoe) | SNES Classic | ☐ |
| T9 | FDS en NES Classic | NES Classic | ☐ |
| T10 | Saves backup/restore (incluye save-states) | NES Classic | ☐ |
| T11 | Restaurar kernel stock y reinstalar hakchi | NES Classic | ☐ |
| T12 | `sunxi-part grow` + `verify` | NES Classic | ☐ |
| T13 | `clover backup2` (getBackup2) | Clovershell | ☐ |
| T14 | Errores/retries: cancelar, desconectar, timeout | NES Classic | ☐ |
| T15 | Carpetas + sync real desde UI (combinado) | NES Classic | ☐ |
| T16 | Splash propio (set/reset) y arranque visual | NES Classic | ✅ |

---

## T1 · Detección y verificación

1. Con la consola apagada, conectar cable/hub. Abrir app.
2. Encender en FEL.
3. **Esperado**: estado “FEL detectado” → pulsar **Verificar consola** →
   “Consola conectada”, board `0x00166700`, LED verde.
4. Apagar y encender normal con hakchi: **Esperado** `04e8:6863 classic`,
   estado “Consola encendida”.
5. Entrar en FEL, `./scripts/memboot.sh`, esperar ~7 s.
   **Esperado**: `1f3a:efe8` high-speed; app muestra “Consola en modo RAM”.

Evidencia/incidencias: ______________________________________________

## T2 · Backup de kernel desde la app

1. FEL verificado → pulsar **Hacer backup**.
2. **Esperado**: progreso 32 bloques, archivo nuevo
   `kernel-AAAAMMDD-HHMMSS.bin` de 4 MB en dumps; registro “CRC32 … ok”.
3. Comprobar tamaño y SHA-256 en Mac.

Evidencia/incidencias: ______________________________________________

## T3 · Instalación completa desde la app

1. Tras T2 (estado done parcial), pulsar **Instalar hakchi** → modal →
   confirmar.
2. **Esperado**: steps 1–3 en ✓, paso 4 activo; logs de memboot, Clovershell,
   basehmods, hakchi.hmod, `boot`; la consola se reinicia sola.
3. Tras reiniciar: splash hakchi y 30 juegos originales.
4. `./scripts/memboot.sh` + `./hakchi clover verify`.

Evidencia/incidencias: ______________________________________________

## T4 · Sync real desde la app

1. Biblioteca → seleccionar 9 juegos (o los actuales) → **Sincronizar consola**
   → modal con **carpetas desmarcadas** → confirmar.
2. Si la consola está en hakchi normal, apagarla y entrar en FEL cuando la app
   lo pida (tiene 120 s de espera).
3. **Esperado**: pasos “Conectar USB / Detectar FEL / Kernel de RAM /
   Sincronizar juegos”; logs de montaje `/dev/nandc`, plan (9 añadidos, 30
   originales), subida, `sync` + `umount`, reinicio `reboot -f`; estado final
   “Juegos sincronizados”.
4. En la TV: 39 juegos en una lista única (30 originales + los 9 añadidos).
5. Anotar tiempo total y si el reinicio automático deja la consola en hakchi
   (`04e8:6863`).

Evidencia/incidencias: ______________________________________________

## T5 · Incremental

1. Repetir el sync sin cambiar la selección (CLI con Clovershell o app).
2. **Esperado**: `0` archivos subidos, `57` sin cambios; no se reescriben ROMs.
3. Verificar en el log de la app el mensaje equivalente.

Evidencia/incidencias: ______________________________________________

## T6 · Quitar un juego y conservar saves

1. Crear una partida/save en un juego añadido (p. ej. TMNT).
2. Deseleccionarlo en Biblioteca y sincronizar.
3. **Esperado**: desaparece del menú; ya no está su carpeta `CLV-H-*` en
   `hakchi/games/nes-usa`.
4. Volver a seleccionarlo y sincronizar; abrir el juego.
   **Esperado**: la partida guardada sigue ahí (perfil `clover/profiles/0`).

Evidencia/incidencias: ______________________________________________

## T7 · Carpetas opcionales

1. Con >30 juegos, `./hakchi sync --folders auto --max-per-folder 30` (desde
   Clovershell) o marcar la casilla de carpetas en el modal.
2. **Esperado**: raíz con 29 juegos + carpeta “Más juegos” (30 entradas);
   dentro 10 juegos + “Volver”; entrar/salir funciona; reiniciar mantiene el
   comportamiento.
3. Volver a `--folders none` y verificar que se eliminan `CLV-S-*` y `001/`
   y reaparecen los 39 juegos en lista única.

Evidencia/incidencias: ______________________________________________

## T8 · SNES/SFROM (requiere SNES Classic)

1. En una SNES Classic (región `snes-usa`), seleccionar 4 ROMs SNES de prueba:
   Killer Instinct (USA) (Rev 1), N-Warp Daisakusen, Skipp and Friends
   (Astrohawk sin cabecera válida debe omitirse con aviso).
2. `./hakchi sync --dry-run --region snes-usa --folders none` → 3 añadidos,
   21 originales, códigos `CLV-U-*`.
3. Memboot + sync real → reiniciar.
4. **Esperado**: 24 juegos (21 originales + 3), cada uno arranca con Canoe.
5. Anotar cualquier juego que no arranque o con problemas (Killer Instinct
   puede requerir chip especial).

Evidencia/incidencias: ______________________________________________

## T9 · FDS (NES Classic)

1. Preparar una ROM `.fds` de prueba (con o sin cabecera `FDS`).
2. `./hakchi sync --dry-run --folders none` → código `CLV-D-*`, `.fds` sin
   cabecera, desktop con `--fds-auto-disk-side-switch-on-keypress`.
3. Sync real y probar arranque/cambio de cara.
4. **Esperado**: el juego aparece y arranca con Kachikachi. Anotar si algún
   juego necesita parche IPS (no portado aún).

Evidencia/incidencias: ______________________________________________

## T10 · Saves backup/restore

1. Con Clovershell activo: `./hakchi saves backup --out /tmp/saves.tar`.
2. Verificar que el tar tiene contenido (`tar -tf /tmp/saves.tar | head`).
3. Borrar/alterar una partida dentro del juego, reiniciar.
4. `./hakchi saves restore /tmp/saves.tar --yes`, reiniciar y abrir el juego.
5. **Esperado**: la partida/save-state vuelve.

Evidencia/incidencias: ______________________________________________

## T11 · Restaurar kernel stock y reinstalar

1. Backup verificado (preparación).
2. Con Clovershell: `./hakchi restore --list` → `./hakchi restore --yes`.
3. Reiniciar: **Esperado** firmware stock (`057e:2041`), sin splash hakchi.
4. Reinstalar hakchi desde la app (T3) o CLI (`./hakchi install --yes`).
5. **Esperado**: hakchi vuelve a arrancar; juegos originales intactos.

Evidencia/incidencias: ______________________________________________

## T12 · Grow y verify

1. Con Clovershell: `./hakchi clover verify` (anotar uname/df/versión).
2. `./hakchi clover grow` (dry-run) → anotar salida.
3. Solo si hace falta capacidad: `./hakchi clover grow --yes`, reiniciar,
   entrar en FEL, memboot, `verify` (df debe reflejar la partición ampliada).

Evidencia/incidencias: ______________________________________________

## T13 · clover backup2

1. Con Clovershell: `./hakchi clover backup2 --out /tmp/backup2.img`.
2. **Esperado**: archivo Android bootimg (`ANDROID!`, ~4 MB) guardado;
   `haveBackup2` exit 0 (o fallback a boot2 actual si no hay backup).
3. Comprobar SHA-256 y tamaño en Mac.

Evidencia/incidencias: ______________________________________________

## T14 · Errores, cancelación y reintentos

1. Iniciar sync y cancelar con **Cancelar** a mitad: estado “Sincronización
   cancelada” sin dejar la partición montada.
2. Iniciar sync sin consola en FEL y esperar 120 s: estado de error con
   **Reintentar**; entrar en FEL y pulsar Reintentar.
3. Desconectar cable durante una subida (si se puede reproducir): comprobar
   error claro y reintento posterior sin corrupción (manifest se guarda solo
   tras `umount`).
4. **Esperado**: todos los errores son visibles, reintentables y no dejan el
   menú a medias.

Evidencia/incidencias: ______________________________________________

## T15 · Carpetas + sync real desde la UI

1. Marcar la casilla de carpetas en el modal (con >30 juegos) y sincronizar
   desde la app con FEL.
2. **Esperado**: flujo completo UI → FEL → memboot → sync con `CLV-S-*`/`001/`
   → `reboot -f`; en TV 29 juegos + carpeta “Más juegos”.
3. Repetir sin carpetas para dejar la lista única de 39.

Evidencia/incidencias: ______________________________________________

---

## T16 · Splash propio (set/reset)

1. Con Clovershell activo: `./hakchi splash set --dry-run` (debe validar
   `ui/splash.png` 1280×720 sin tocar la consola).
2. `./hakchi splash set --reboot`.
   **Esperado**: se copia `hakchi/rootfs/etc/boot.png`, `wc -c` coincide,
   `sync` + `umount`, reinicio; al arrancar se ve el logo **hakchi-mac**,
   “developed by Retsel” y la URL de nuestra landing.
3. Comprobar que los juegos y el menú siguen intactos.
4. `./hakchi splash reset --reboot` → vuelve el splash original de hakchi
   (`hakchi.png`); repetir `set --reboot` para dejar la marca propia.
5. Si el splash se ve mal (colores/tamaño), anotar y revisar
   `ui/splash.png` (1280×720 PNG RGB).

Evidencia/incidencias: **Validado 2026-12-27.** `hakchi splash set --reboot`
aplicó `ui/splash.png` (1280×720, 376 KB, logo original intacto, “developed by
Retsel”, sin subtítulo, URL de la landing); `wc -c` coincidió, reinicio y
vuelta a `04e8:6863 classic` en ~12 s; confirmado visualmente por @Retsel.
Pendiente únicamente probar `splash reset` en una pasada futura.

## Registro de incidencias y correcciones

| Fecha | Prueba | Síntoma | Causa raíz | Corrección | Commit |
|---|---|---|---|---|---|
| | | | | | |

## Criterio de cierre

- T1–T7, T9–T15 en verde en la NES Classic del usuario.
- T8 en verde si hay SNES Classic disponible; si no, queda documentado como
  pendiente de hardware.
- Cualquier fallo se corrige, se añade test/regresión si aplica y se repite la
  prueba afectada.
