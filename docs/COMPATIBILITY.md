# Compatibilidad — hakchi-mac

## Plataformas

| Consola | Estado | Notas |
|---|---|---|
| NES Classic (USA/EUR) | ✅ Sync NES validado en hardware | 30 originales + juegos añadidos en lista única o carpetas opcionales |
| Famicom / NES Japón | 🟡 Originales incluidos (`nes-jpn`/`hvcj-jpn`) | Sync NES usa la misma lógica; falta validación en hardware JP |
| SNES Classic | 🟡 Implementado (Canoe/SFROM), pendiente validar en hardware | Convierte `.sfc/.smc/.sfrom` a SFROM con cabeceras de hakchi2 CE; dry-run y tests en verde; RetroArch cores pendientes |

## ROMs NES

- Formato aceptado por el sync: `.nes` (iNES) con cabecera válida.
- Mappers soportados por la UI/biblioteca: **0, 1, 2, 3, 4, 5, 7, 9, 10, 86,
  87, 184**.
- `.fds`: soporte básico implementado (quita cabecera `FDS` de 16 bytes, CRC
  tras cabecera, código `CLV-D-…`, `.desktop` con Kachikachi y
  `--fds-auto-disk-side-switch-on-keypress`). Parches IPS de FDS pendientes.
- Los juegos marcados por la biblioteca como **PAL** o mapper no soportado no
  se pueden seleccionar en la UI y el sync los omitiría.

| Mapper | Nombre | Ejemplos en la biblioteca |
|---|---|---|
| 0 | NROM | juegos tempranos de 16/32 KB |
| 1 | MMC1 | Teenage Mutant Ninja Turtles, Chip 'n Dale, R.C. Pro-Am, Baseball Stars |
| 2 | UxROM | Mega Man, Castlevania (algunos) |
| 3 | CNROM | juegos con CHR bank switching |
| 4 | MMC3 | TMNT II/III, TMNT Tournament Fighters, Super Mario Bros. 3 |
| 5 | MMC5 | Castlevania III (U), Just Breed |
| 7 | AxROM | R.C. Pro-Am II, Battletoads |
| 9 / 10 | MMC2 / MMC4 | Punch-Out!!, Fire Emblem (J) |
| 86 / 87 / 184 | Mapper 86/87/184 | juegos específicos de la biblioteca |

## Capacidad y límites

- Partición de datos (`nandc`): ~384 MB; el sync consulta `df -k` real y
  reserva **2 MB** de margen, además de la estimación de la UI (384 MB − 30 MB).
- **Límite visual NES**: ~30 carátulas por pantalla. Por defecto el sync usa
  lista única (`--folders none`); con `--folders auto --max-per-folder 30` se
  generan páginas con carpeta "Más juegos" y "Volver".
- **Saves**: viven en `clover/profiles/0/<code>` y no se tocan al sincronizar;
  se pueden respaldar con `hakchi saves backup` / `restore`.
- **Carátulas**: se convierten a PNG (máx. 512 px) con `sips`; si faltan, el
  juego se instala igualmente y la UI muestra un monograma.

## Compatibilidad de títulos

- El título visible elimina `(...)`/`[...]` del nombre del archivo y normaliza
  `_` y espacios; un apóstrofo seguido de dígito se sustituye por backtick
  (`'1` → `` `1 ``) porque hakchi2 CE documenta que rompe el menú de la consola.
- Códigos de juego: `CLV-{prefix}-{5 letras del CRC32}` (`H` para NES); el
  CRC32 se calcula sobre el contenido de la ROM.

## SNES / SFROM

- Entrada: `.sfc`, `.smc` (cabecera copiadora de 512 bytes se elimina si el
  tamaño no es múltiplo de 1024) y `.sfrom` ya convertido.
- Detección LoROM/HiROM por checksum/complemento, título y heurística de
  caracteres imprimibles; se rechazan ROMs sin título ni checksum válidos.
- Presets conocidos (Super Mario World, F-Zero, Super Metroid, etc.), chips
  SFX (`0x0C`), DSP1 y SA1; `SfromHeader1` (48 bytes) + ROM + `SfromHeader2`
  (48 bytes).
- `.desktop`: `Exec=/bin/clover-canoe-shvc-wr -rom /var/games/<code>/<code>.sfrom
  --volume 100 -rollback-snapshot-period 600`, código `CLV-U-…`,
  `SaveCount=3` si la ROM tiene SRAM.
- RetroArch/cores adicionales: pendientes.

## Pendiente de validar en hardware

- Sync SNES/Canoe en SNES Classic y arranque real de cada juego.
- `.fds` en NES Classic.
- Pruebas de carpetas en pantalla y del sync real desde la UI.
- Ver [docs/CONSOLE_TESTS.md](CONSOLE_TESTS.md) para el plan completo.
