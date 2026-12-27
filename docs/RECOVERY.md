# Recuperación — hakchi-mac

Guía para recuperar una NES Classic si algo va mal (brick aparente, boot loop,
corte de luz durante un flasheo o vuelta a stock). **No entres en pánico**: FEL
está en el boot ROM de Allwinner y no depende del kernel ni de NAND.

## Antes de tocar nada

1. Localiza tu backup del kernel original:
   `~/Documents/hakchi/dumps/kernel-*.bin` (4 MB, Android bootimg).
2. Comprueba que el archivo es válido y que tienes copia fuera del Mac:

   ```bash
   ./hakchi restore --list
   shasum -a 256 ~/Documents/hakchi/dumps/kernel-*.bin
   ```

3. Si la consola está en **FEL** no toques nada mientras no sepas qué vas a
   hacer. FEL es volátil: apagar la consola no escribe nada.

## Caso 1: la consola no arranca (pantalla negra, boot loop)

1. Desconecta el hub Ugreen y reconéctalo; idealmente en el **otro puerto
   USB-C** del Mac. Conecta el micro-USB de la consola a un USB-A del hub y
   comprueba que el LED enciende.
2. Entra en **FEL**: consola apagada, **Reset** pulsado → **Power ON** → esperar
   3 s → soltar Reset.
3. Verifica que el Mac la ve y que el board es el esperado:

   ```bash
   ./hakchi usb list      # debe aparecer 1f3a:efe8 full-speed
   ./hakchi fel info      # board 0x00166700
   ```

4. Arranca el kernel de RAM con Clovershell (no escribe flash):

   ```bash
   ./scripts/memboot.sh
   # espera ~7 s; comprueba:
   ./hakchi clover ping
   ```

5. Escribe el kernel original (esto **sí** escribe NAND):

   ```bash
   ./hakchi clover check-kernel ~/Documents/hakchi/dumps/kernel-XXXX.bin
   ./hakchi clover flash-kernel ~/Documents/hakchi/dumps/kernel-XXXX.bin --yes
   ```

   También puedes usar `./hakchi restore --dump <dump> --yes` (hace lo mismo
   sobre el último backup o el indicado).

6. Desconecta y reconecta la consola. Debe arrancar el firmware stock
   (`057e:2041 CLV-S-NESY`).

## Caso 2: hakchi arranca pero quiero volver al firmware original

Con la consola en kernel de RAM (Clovershell):

```bash
./hakchi restore --list
./hakchi restore --yes
```

No hace falta desinstalar nada más: `flashBoot2` sobrescribe la partición de
arranque; los datos de juegos en `hakchi/games` quedan en NAND pero el firmware
stock los ignora.

## Caso 3: se cortó la corriente mientras flasheaba

- Si el flasheo de uboot/boot2 se interrumpió, la consola puede no arrancar.
  Repite el **Caso 1** desde FEL: el boot ROM de Allwinner sigue respondiendo.
- Si `sntool check` falla con tu dump, **no insistas con `flash-kernel`**:
  prueba otro backup o vuelve a leer la partición con
  `./scripts/dump-kernel.sh` si aún hubiera stock accesible, y verifica el
  SHA-256 antes de flashear.
- Nunca desconectes durante `flashBoot2`.

## Caso 4: la app no ve la consola / errores de USB

- `./hakchi usb list` debe mostrar tres cosas: hub, consola (`1f3a`/`057e`/
  `04e8`) y adaptador. Si solo salen hub y adaptador:
  - LED apagado → cable/puerto de alimentación;
  - LED encendido → cambia el hub de puerto USB-C, reconecta el micro-USB y
    repite la secuencia FEL.
- Si la consola está en hakchi instalado aparece `04e8:6863 classic` (shell
  RNDIS; macOS no expone su red). Para tareas de mantenimiento entra en FEL.
- Si un comando devuelve `LIBUSB_ERROR_PIPE` justo al entrar en FEL, espera
  2 s y reintenta (el script espera automáticamente).

## Verificación de que todo volvió a la normalidad

```bash
./hakchi usb list                  # 057e:2041 stock o 04e8:6863 hakchi
./hakchi clover verify             # si estás en kernel de RAM
./hakchi payload verify            # integridad de los payloads locales
```

Recuerda: los backups de kernel y saves viven fuera de la consola; no los
borres. Para volver a instalar hakchi tras un restore, sigue
[USER_GUIDE.md](USER_GUIDE.md#3-instalación-de-hakchi-f1).
