# Auditoría funcional y de seguridad — 2026-12-27

## Funcionalidad por área

| Área | Estado | Estimación |
|---|---|---|
| USB + FEL + verificación + backup | Probado en hardware real | 100 % |
| Memboot + Clovershell + exec/upload | Probado en hardware real + tests con transporte falso | 100 % |
| Instalación hakchi (hmods + boot) | Instalación persistente validada en consola; falta validar el flujo desde la app | 95 % |
| Grow / restore / verify | CLI implementado; grow y restore sin ensayar en la consola ya instalada | 50 % |
| Sincronización de juegos (F2) | MVP NES validado por CLI (3 juegos + 30 originales); faltan carpetas, saves, capacidad, SNES y app | 60 % |
| App (UI, estados, modal, instalación) | Implementada; instalación real hecha por CLI, sync aún no integrado | 80 % |
| Seguridad y higiene | Host/Origin/CSP corregidos; faltan checksums y firma | 60 % |
| QA / CI / distribución | Solo tests fake; sin CI ni notarización | 35 % |

**Global: ~75 %** para un producto completo que instale hakchi y añada juegos.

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

Pendiente (defensa en profundidad):

- [ ] Token de sesión aleatorio para POST destructivos (además de Host/Origin).
- [ ] Manifiesto SHA-256 de los payloads (boot.img, boot-clover.img, hmods, fes1,
      uboot) y verificación antes de instalar.
- [ ] Firma Developer ID + notarización de la app; hoy es ad-hoc.

## Plan para cerrar el 25 % restante

1. ~~Validación F1 en hardware~~ ✅ hecho (instalación persistente en consola).
2. ~~F2 MVP NES~~ ✅ hecho (3 juegos + 30 originales por CLI). Pendiente:
   - Carpetas (límite ~30/pantalla) y estructura configurable.
   - Saves y save-states; control de capacidad (384 MB − reserva).
   - Sync incremental, verificación de integridad y limpieza de juegos quitados.
   - Integración en la app (botón Sync, progreso, selección → consola) y
     soporte SNES/cores.
3. **Pendientes de F1**: grow, restore del kernel stock, verify final y
   validación del flujo de instalación desde la app (hoy validado por CLI).
4. **App**: estados de error, reconexión, confirmaciones y refresco tras sync.
5. **Tests/CI**: tests de framing FEL y endpoints del servidor, GitHub Actions
   (build + tests), y release firmada/notarizada.
6. **Docs**: guía de usuario, recuperación (brick → reflashear), matriz de
   compatibilidad de mappers/regiones.
