# Auditoría funcional y de seguridad — 2026-12-27

## Funcionalidad por área

| Área | Estado | Estimación |
|---|---|---|
| USB + FEL + verificación + backup | Probado en hardware real | 100 % |
| Memboot + Clovershell + exec/upload | Probado en hardware real + tests con transporte falso | 100 % |
| Instalación hakchi (hmods + boot) | Instalación persistente validada en consola; falta validar el flujo desde la app | 95 % |
| Grow / restore / verify / backup2 | CLI implementado (`restore`, `backup2`, `grow`, `verify`); restore/grow/backup2 sin ensayar en hardware | 75 % |
| Sincronización de juegos (F2) | NES validado en hardware; SNES/SFROM y FDS implementados con tests/dry-run; carpetas y SNES/FDS pendientes de pantalla/hardware; RetroArch pendiente | 90 % |
| App (UI, estados, modal, sync, instalación) | Biblioteca/modal/sync/install demo probados en navegador; sync e instalación reales pendientes de hardware | 88 % |
| Seguridad y higiene | Host/Origin/CSP + token + manifiesto SHA-256; notarización preparada, falta ejecutarla con credenciales Apple | 88 % |
| QA / CI / distribución | Tests + smoke CLI/servidor/UI (incluye SNES/FDS y backup→install→sync demo) + CI + zip + plan de pruebas de consola; falta notarización | 82 % |

**Global: ~91 %** para un producto completo que instale hakchi y añada juegos.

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

## Tercera pasada sin consola (2026-12-27) y auditoría

Implementado: SNES/SFROM (Canoe), FDS, reintentos/backoff y errores NAND,
`clover backup2`, flujo demo de instalación, `scripts/notarize.sh`,
`docs/CONSOLE_TESTS.md`, smoke tests ampliados.

Hallazgos de auditoría y correcciones:

1. **SNES corrupta aceptada** — una ROM de 64 KB a ceros pasaba la heurística
   `titleLo == titleHi && (RomMakeup & 1) == 0`. Corregido: se rechaza si no
   hay título ni checksum válido en LoROM/HiROM. Test de regresión añadido.
2. **CLI no listaba juegos añadidos SNES/FDS** — `PrintSyncSummary` filtraba
   solo códigos `CLV-H-`. Corregido para incluir `CLV-U-` y `CLV-D-`.
3. **Cabecera FDS de exactamente 16 bytes** — el chequeo usaba `> 16` y no
   quitaba la cabecera en ese borde. Corregido a `>= 16` (y `.fds` vacío se
   omite).
4. **Tamaño de `SfromHeader2`** — verificado contra el struct `Pack=1` de
   hakchi2 CE: 48 bytes (no 52); tests comprueban offsets y tamaño total
   `ROM + 96`.
5. **Presets SNES** — comparados automáticamente con `SnesGame.cs`: 40 activos,
   0 diferencias (los 6 ausentes están comentados en hakchi CE).
6. **`smoke-server` usaba binario viejo** tras cambiar el flujo demo: se
   corrigió el orden de verificación (build server antes del smoke) y CI
   compila servidor antes de ejecutarlo.

Auditoría verificada con: `Clover.Tests`, `Sync.Tests` (incluye SNES/FDS/SHA),
`smoke-cli.sh` (9 checks), `smoke-server.sh` (backup→install→sync demo),
`check-ui.sh`, Playwright (flujo demo completo, 0 errores de consola),
`payload verify`, `package-release.sh` y CI en GitHub.

## Marca propia: splash de arranque (2026-12-27)

- `ui/splash.png` 1280×720 con logo hakchi-mac intacto, crédito `developed by Retsel` (sin `@`) y URL
  `https://retselfernandez.github.io/hakchi-mac/`.
- `SplashImage` + CLI `hakchi splash set|reset` copian a
  `nandc:hakchi/rootfs/etc/boot.png` (override que el preinit muestra antes de
  `hakchi.png`), sin modificar `hakchi.hmod` ni el kernel; validación PNG
  1280×720, comprobación de tamaño remoto, `sync`+`umount`, `--reboot`.
- Tests unitarios de validación PNG y smoke CLI `splash set --dry-run`.
  **Aplicado y confirmado visualmente en la NES Classic (T16 ✅, 2026-12-27)**:
  logo original intacto, crédito “developed by Retsel”, sin subtítulo, URL de
  la landing; `reboot -f` devolvió la consola a `04e8:6863 classic`. Queda
  pendiente probar `splash reset` en consola.

## Plan para cerrar el ~9 % restante

1. ~~Validación F1 en hardware~~ ✅ hecho (instalación persistente).
2. ~~F2 NES~~ ✅ validado en hardware; **SNES/SFROM + FDS implementados**.
   Pendiente: ejecutar `docs/CONSOLE_TESTS.md` (T1–T15): sync real desde UI,
   carpetas en pantalla, SNES Classic, FDS, saves, restore, grow, backup2 y
   errores/retries. RetroArch cores y parches IPS FDS siguen pendientes.
3. **Pendientes de F1**: grow, restaurar kernel stock (`hakchi restore`) en
   ensayo real, verify final y validación de la instalación desde la app.
4. **App**: estados de error, reconexión y refresco tras sync.
5. **Tests/CI**: GitHub Actions (build + tests + smoke) ✅; falta notarizar con
   credenciales Apple.
6. **Docs**: guía de usuario, recuperación, compatibilidad y plan de pruebas de
   consola ✅.
