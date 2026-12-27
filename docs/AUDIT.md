# Auditoría funcional y de seguridad — 2026-12-27

## Funcionalidad por área

| Área | Estado | Estimación |
|---|---|---|
| USB + FEL + verificación + backup | Probado en hardware real | 100 % |
| Memboot + Clovershell + exec/upload | Probado en hardware real + tests con transporte falso | 100 % |
| Instalación hakchi (hmods + boot) | Instalación persistente validada en consola; falta validar el flujo desde la app | 95 % |
| Grow / restore / verify | CLI implementado; `hakchi restore` añadido; grow y restore sin ensayar en la consola ya instalada | 65 % |
| Sincronización de juegos (F2) | Sync NES validado en hardware: 39 juegos, incremental, limpieza, capacidad, reinicio y app; carpetas opcionales no probadas en pantalla; SNES pendiente | 85 % |
| App (UI, estados, modal, sync, instalación) | Biblioteca/modal/sync integrados y probados en navegador; sync real desde la UI e instalación desde UI pendientes de ensayo en hardware | 85 % |
| Seguridad y higiene | Host/Origin/CSP + token de sesión + manifiesto SHA-256; falta notarización | 85 % |
| QA / CI / distribución | Clover.Tests + Sync.Tests + smoke CLI/servidor/UI + CI verde + zip release; falta notarización | 75 % |

**Global: ~87 %** para un producto completo que instale hakchi y añada juegos.

## Validación en hardware (2026-12-27)

- **Instalación persistente**: `./hakchi clover install --yes --hmod
  vendor/hakchi.hmod` desde el kernel de RAM (Clovershell), seguida de un ciclo
  de corriente. Tras reiniciar, la consola muestra el splash de hakchi y la UI
  con los 30 juegos originales; el USB reenumera como `04e8:6863` (shell
  RNDIS de hakchi, no accesible por red en macOS).
- **Sync de juegos (MVP NES)**: `scripts/sync-games.py` subió por Clovershell,
  a la partición de datos (`nandc`) montada en `/tmp/nandc`, los 3 juegos
  seleccionados —**Circus Charlie**, **M.C. Kids**, **Little Nemo - The Dream
  Master**— y los 30 `.desktop` originales. Tras reiniciar aparecen los 33
  juegos en el menú.
- **Formato por juego**: `hakchi/games/<sftype>-<sfregion>/<code>/` con
  `<code>.desktop`, `<code>.nes` y `<code>.png`; `code` se deriva del CRC32
  (`CLV-H-XXXXX`); `Exec=/bin/clover-kachikachi-wr /var/games/<code>/<code>.nes
  ... --initial-fadein-durations 3,2 ...`; `Path=/var/saves/<code>`;
  `Icon=/var/games/<code>/<code>.png`.
- **Hallazgos**:
  - Un `boot.img` con ramdisk parcheado no pasa `sntool check -f` y
    `flashBoot2` devuelve error sin flashear. Para el sistema instalado se usa
    el `hakchi.hmod` **original**; `boot-clover.img` (con Clovershell forzado
    en la cmdline) se usa solo en el memboot de RAM.
  - Al montar `/var/games` sobre `hakchi/games/<region>`, la UI deja de ver el
    squashfs original (`/usr/share/games/nes/kachikachi`); hay que incluir los
    `.desktop` originales en la misma carpeta de juegos.
  - El shell de la consola trunca líneas muy largas; los `mkdir` se envían en
    lotes de 8 rutas.

## Segunda validación en hardware (2026-12-27)

- **Segunda tanda de juegos**: se actualizó la selección a 9 juegos añadidos
  (Circus Charlie, M.C. Kids, Little Nemo, Teenage Mutant Ninja Turtles I–III
  y Tournament Fighters, R.C. Pro-Am y Baseball Stars) y se sincronizó con
  `./hakchi sync --folders none`. Resultado en la tele: **39 juegos en una sola
  lista** (30 originales + 9 añadidos), sin carpetas.
- **Primera pasada**: 57 archivos (5,34 MB) en 2 tandas tar Ustar por stdin
  sobre Clovershell; `sync` + `umount` y manifiesto local guardado.
- **Segunda pasada incremental**: `0` archivos subidos, `57` sin cambios
  (marca remota `.hakchi-mac.sync` + SHA-256 del manifiesto).
- **Reinicio automático**: `reboot` normal no reiniciaba porque `/init` del
  kernel de RAM no lo atiende; `reboot -f` sí y la consola volvió a hakchi
  instalado (`04e8:6863 classic`). El motor usa `reboot -f`.
- **Región**: las variables `$sftype`/`$sfregion` no están exportadas en la
  sesión Clovershell (`hakchi eval` devolvía `-`); se añadió lectura directa de
  `/newroot/etc/clover/boardtype` y `REGION` (`dp-nes` + `EUR_USA` → `nes-usa`).
- **UI**: en navegador real (Playwright) la Biblioteca muestra 607 juegos y 9
  seleccionados; el modal de sync muestra 9 juegos, la casilla de carpetas está
  desmarcada por defecto y no hay errores de consola.
- **Implementado pendiente de ensayo**: carpetas (`--folders auto`), sync real
  desde la UI (endpoint `/api/sync` + FEL → memboot → sync → `reboot -f`) y
  restauración `hakchi restore --yes` (probado solo `--list` y la negativa sin
  `--yes`).

## Seguridad

Corregido en esta auditoría:

- **Host allowlist** (`localhost;127.0.0.1`): antes `Host: evil.com` devolvía 200
  (riesgo de DNS rebinding contra la API local y el endpoint destructivo).
- **Validación de `Origin` en POST**: un origen cruzado recibe 403.
- **Cabeceras**: CSP, X-Content-Type-Options, X-Frame-Options, Referrer-Policy.

Verificado sin cambios:

- El servidor solo escucha en `127.0.0.1`.
- `/api/cover` resuelve por diccionario de IDs escaneados (sin traversal).
- `/api/install` exige `confirm: true`; la instalación exige backup previo.
- CLI destructiva exige `--yes`; el texto de logs y títulos se escapa en la UI.
- Sin secretos ni credenciales en el repositorio.
- Sin ROMs, carátulas ni dumps en el repositorio (`.gitignore` + biblioteca local).

Implementado en la pasada sin consola:

- [x] **Token de sesión** aleatorio por proceso (16 bytes) inyectado en
      `app.html` al servir `/`; todo POST `/api/*` exige `X-Hakchi-Token`
      (comparación en tiempo constante). Sin token/incorrecto → 403.
- [x] **Manifiesto SHA-256** de los 6 payloads (`PayloadManifest`) verificado
      antes de instalar/sincronizar y comprobable con `hakchi payload verify`.
- [x] **Smoke tests**: `scripts/smoke-server.sh` (token, Origin, CSP, confirm,
      selección vacía, sync demo con HOME aislado), `scripts/smoke-cli.sh`
      y `scripts/check-ui.sh`; integrados en CI.

Pendiente (defensa en profundidad):

- [ ] Firma Developer ID + notarización de la app; hoy es ad-hoc.
- [ ] Revisión de dependencias/actualizaciones de GitHub Actions (Dependabot).

## Pasada sin consola (2026-12-27)

- Token de sesión + manifiesto SHA-256 de payloads integrados y probados.
- Estado de error con reintento, validación de selección vacía y flujo demo de
  sync en la UI; Playwright verificó biblioteca (607 juegos, 9 seleccionados),
  modal (carpetas desmarcadas) y sync demo hasta `done` sin errores de consola.
- Scripts de humo CLI/servidor/UI y CI ampliada; ejecución local y en GitHub
  Actions en verde.
- Documentación nueva: guía de usuario, recuperación, compatibilidad y
  actualización de desarrollo; script de release `.zip` + SHA-256.

## Plan para cerrar el ~13 % restante

1. ~~Validación F1 en hardware~~ ✅ hecho (instalación persistente).
2. ~~F2 NES~~ ✅ validado en hardware (39 juegos, incremental, limpieza,
   capacidad, reinicio, app integrada). Pendiente:
   - Probar el **sync real desde la UI** con la consola en FEL y las **carpetas**
     en pantalla (el usuario prefiere lista única).
   - **SNES/cores**: Canoe/SFROM o RetroArch; hoy SNES se omite con aviso.
   - Save-states: exportar/importar (los saves ya se preservan en el sync).
3. **Pendientes de F1**: grow, restaurar kernel stock (`hakchi restore`) en
   ensayo real, verify final y validación de la instalación desde la app.
4. **App**: estados de error, reconexión y refresco tras sync.
5. **Tests/CI**: GitHub Actions (build + Clover.Tests + Sync.Tests), tests de
   endpoints y release firmada/notarizada.
6. **Docs**: guía de usuario, recuperación (brick → reflashear), matriz de
   compatibilidad de mappers/regiones.
