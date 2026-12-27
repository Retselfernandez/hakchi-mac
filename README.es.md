<div align="center">

[English](README.md) · [Español](README.es.md)

<img src="docs/assets/logo.png" alt="hakchi-mac" width="150" />

# hakchi-mac

### Port nativo a macOS de hakchi2 CE — FEL, Clovershell y una app guiada

Conecta una **NES Classic / SNES Classic** a tu Mac por USB, verifícala, haz
backup de su kernel e instala hakchi — **sin VM, sin Windows y sin extensiones
de kernel**.

🌐 **Página oficial:** https://retselfernandez.github.io/hakchi-mac/

[![Licencia](https://img.shields.io/badge/licencia-GPL--3.0-F0565C)](LICENSE)
[![Plataforma](https://img.shields.io/badge/macOS%2013%2B-Apple%20Silicon-0A0B0E?logo=apple&logoColor=white)](#-requisitos)
[![.NET](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)](#-requisitos)
[![USB](https://img.shields.io/badge/USB%20FEL-1F3A%3AEFE8-F0565C)](#-cómo-funciona)
[![Tests](https://img.shields.io/badge/tests-suite%20fake%20de%20Clover-3FD68C)](#-tests)
[![Estado](https://img.shields.io/badge/estado-F1%20%2B%20F2%20NES%20validado-3FD68C)](#-estado)
[![Web](https://img.shields.io/badge/web-landing-3FD68C)](https://retselfernandez.github.io/hakchi-mac/)

<img src="docs/assets/nes-front.png" alt="NES Classic" width="420" />

</div>

---

## 📖 ¿Qué es hakchi-mac?

[hakchi2 CE](https://github.com/TeamShinkansen/Hakchi2-CE) es la herramienta de
referencia para añadir juegos a la NES/SNES Classic Mini, pero es **solo para
Windows** (WinForms + LibUsbDotNet). En Apple Silicon el apaño habitual es una VM
con Windows x86 lenta.

**hakchi-mac** es un port nativo a macOS del núcleo, más una app guiada:

- **FEL sobre libusb** — el protocolo del boot ROM de Allwinner, directo desde macOS.
- **Backup del kernel** — lee la imagen de arranque Android de la NAND (solo lectura).
- **Clovershell** — el shell que expone el kernel de RAM de hakchi, por USB bulk.
- **App guiada** — shell Swift/WKWebView con un servidor .NET local (eventos SSE):
  estado en vivo de la consola, LED reactivo, biblioteca con carátulas y modal de
  confirmación.

> ✅ **Validado en hardware real.** F0 (USB/FEL/verificación/backup), F1
> (instalación persistente de hakchi) y F2 NES funcionan en una NES Classic.
> Hay **39 juegos** visibles en una sola lista: 30 originales y 9 añadidos
> (Circus Charlie, M.C. Kids, Little Nemo, los 4 Ninja Turtles, R.C. Pro-Am y
> Baseball Stars). Se validaron el sync incremental (segunda pasada: 0 archivos
> subidos), el control de capacidad, la limpieza de juegos quitados y el
> reinicio automático. Las carpetas opcionales (`--folders auto`), el
> empaquetado **SNES/SFROM (Canoe)** y **FDS** están implementados y cubiertos
> por tests/dry-run; faltan su validación en hardware, la instalación desde la
> app y los cores RetroArch. Mira [docs/CONSOLE_TESTS.md](docs/CONSOLE_TESTS.md)
> y [docs/AUDIT.md](docs/AUDIT.md).

---

## 🚦 Estado

| Fase | Qué | Estado |
|---|---|---|
| **F0** | USB + FEL + verificación de board + backup del kernel | ✅ Validado en hardware (`0x00166700`) |
| **F0.5** | Estado USB en vivo (FEL / normal / ninguna) + botón Verificar | ✅ Validado en hardware |
| **F1** | Memboot, Clovershell, transferencia de hmods, `boot`, restore, grow, verify | ✅ Instalación persistente validada en hardware · grow/restore/instalación desde app pendientes |
| **F2** | Sincronización de juegos (`.desktop`, carátulas, carpetas, saves, capacidad) | ✅ NES validado en hardware (39 juegos, incremental, reinicio; app + CLI) · 🟡 SNES/SFROM + FDS implementados (pendiente hardware) · RetroArch pendiente |
| **F3** | QA/CI, firma y notarización, documentación | 🟡 Parcial |

Plan completo: [docs/ROADMAP.md](docs/ROADMAP.md) · Auditoría y trabajo restante:
[docs/AUDIT.md](docs/AUDIT.md).

---

## ✨ Características

| | Característica | Detalle |
|---|---|---|
| 🔌 | **FEL nativo** | libusb + IOKit, sin kext ni VM; nativo en Apple Silicon |
| 🧪 | **Verificación de board** | Lee `0x00166700` antes de tocar nada |
| 💾 | **Backup del kernel** | 4 MB de Android bootimg con un solo comando de U-Boot y progreso por bytes |
| 🐚 | **Cliente Clovershell** | `ping`, `exec`, `stdin` con control de flujo y subida de archivos |
| 🧩 | **Cadena de instalación** | FEL → memboot → Clovershell → basehmods + `hakchi.hmod` → `boot` |
| 🛟 | **Protecciones** | Backup obligatorio, confirmación explícita / `--yes`, restauración del kernel stock (`hakchi restore`) |
| 📚 | **Biblioteca** | Galería de carátulas, paginación de 120, validación de mapper/región, selección |
| 🎮 | **Sync de juegos** | NES/FDS/SNES (Canoe SFROM), `.desktop` + carátula, código CRC32, subida tar por Clovershell, manifiesto incremental, limpieza, capacidad, carpetas opcionales, reintentos/backoff |
| 🖥️ | **App nativa** | Shell Swift WKWebView + servidor .NET local, actualizaciones SSE |
| 💡 | **LED reactivo** | El LED frontal de la NES se pone verde solo tras verificar FEL |
| 🎨 | **Splash de arranque propio** | Imagen 1280×720 con logo hakchi-mac intacto, crédito “developed by Retsel” y URL de la landing (`hakchi splash set/reset`) |
| 🧪 | **Tests** | Transporte USB falso que valida el framing de Clovershell sin hardware |

---

## 🧠 Cómo funciona

```mermaid
graph LR
  APP["App Swift<br/>(WKWebView)"] -->|"SSE + HTTP 127.0.0.1"| SRV["Servidor .NET 11"]
  CLI["CLI hakchi"] --> SRV
  SRV --> FEL["Port de FelLib<br/>(FEL)"]
  SRV --> CLV["Cliente Clovershell"]
  SRV --> LIB["Biblioteca ROMs + carátulas"]
  FEL --> USB["libusb 1.0"]
  CLV --> USB
  USB --> CONSOLE["NES / SNES Classic<br/>1f3a:efe8"]
```

<details>
<summary><b>Estructura del proyecto</b></summary>

```
src/HakchiMac.Usb/          P/Invoke a libusb, enumeración y transporte bulk
src/HakchiMac.Fel/          Port de FEL (verify, read/write memory, comandos U-Boot)
src/HakchiMac.Clovershell/  Cliente Clovershell (exec, stdin, control de flujo)
src/HakchiMac.Sync/         Motor F2: empaquetado, originales, carpetas, diff, capacidad
src/hakchi-server/          Servidor HTTP + SSE, flujo de instalación/sync, biblioteca
src/hakchi-cli/             CLI: usb · fel · clover · install · sync · restore
ui/                         Shell Swift, app.html, logo, render de la NES
scripts/sync-games.py       Wrapper de compatibilidad para `./hakchi sync`
tests/Clover.Tests/         Tests con transporte falso
tests/Sync.Tests/           Tests de empaquetado, carpetas, diff incremental, capacidad
vendor/                     Payloads GPL (fes1, uboot, boot.img, boot-clover.img, hmods)
docs/                       Landing, roadmap, auditoría, notas de desarrollo
```

</details>

---

## 📋 Requisitos

- **macOS 13+** (desarrollado y probado en macOS 26, Apple Silicon M2)
- **.NET 11 SDK** y **libusb 1.0** (`brew install dotnet libusb`)
- **Xcode Command Line Tools** (para compilar el shell Swift)
- Un **hub/adaptador USB-C con puertos USB-A de datos** si tu Mac no tiene USB-A
- Un **cable micro-USB de datos** (no solo carga) y alimentación de 5 V
- Un **backup del kernel original** antes de cualquier escritura

---

## 🚀 Empezar

```bash
brew install dotnet libusb

# Compilar la CLI y pasar los tests
./build.sh
dotnet run --project tests/Clover.Tests -c Release

# Detectar la consola (FEL: Reset pulsado, encender, soltar)
./hakchi usb list
./hakchi fel info

# Backup del kernel original (solo lectura)
./scripts/dump-kernel.sh
```

App nativa:

```bash
./scripts/build-app.sh      # shell Swift + core .NET self-contained + icono
./scripts/run-app.sh        # modo real (requiere consola)
./scripts/run-app.sh --demo # flujo simulado, sin consola
```

---

## 🛠️ CLI

| Comando | Qué hace |
|---|---|
| `hakchi usb list` / `watch` | Enumera dispositivos USB / espera FEL |
| `hakchi fel info` | Verifica el board ID (solo lectura) |
| `hakchi fel dump --fes F --uboot U --out file` | Lee la partición del kernel |
| `hakchi fel memboot --boot B --fes F --uboot U` | Arranca un kernel en RAM (`boota`) |
| `hakchi install [--yes]` | Cadena completa: FEL → memboot → Clovershell → hmods → boot |
| `hakchi clover ping` / `exec "cmd"` / `upload L R` | Acceso a Clovershell |
| `hakchi clover check-kernel <img>` | Sube y valida, sin flashear |
| `hakchi clover flash-kernel <img> --yes` | Escribe kernel (`sntool` + `flashBoot2`) |
| `hakchi clover grow [--yes]` | `sunxi-part grow` dry-run / aplicar |
| `hakchi clover verify` | Estado tras instalar (`uname`, `df`, versión) |
| `hakchi sync [--dry-run] [--folders auto|none] [--reboot]` | F2: sincroniza los NES seleccionados + originales por Clovershell |
| `hakchi restore [--list] [--yes]` | Restaura el kernel stock desde el último backup (o `--dump archivo`) |
| `hakchi saves backup [--out archivo.tar]` / `restore archivo.tar --yes` | Backup / restauración del perfil (saves + save-states) |

Sync de juegos (F2, validado en hardware; requiere kernel de RAM / Clovershell):

```bash
./hakchi sync --dry-run                          # previsualiza el plan
./hakchi sync --folders none                     # por defecto: lista única
./hakchi sync --folders auto --max-per-folder 30 # páginas con carpetas (opcional)
./hakchi sync --only-originals --reboot          # solo originales + reinicio
```

`--yes` es obligatorio en toda acción destructiva. Sin él, los comandos se
detienen antes de escribir la NAND.

---

## 🛡️ Seguridad

1. **Backup primero.** La instalación se niega a ejecutarse sin un backup en
   `~/Documents/hakchi/dumps/kernel-*.bin`.
2. **Confirmación explícita.** La app muestra un modal; la CLI exige `--yes`.
3. **FEL es volátil.** `memboot` solo escribe en RAM: desconectar la consola
   vuelve al firmware original.
4. **Restaurar.** `hakchi clover flash-kernel <dump stock> --yes` reescribe el
   kernel original.
5. **No desconectes** mientras la consola está flasheando.

---

## 🎮 Biblioteca y ROMs

- Carpetas locales: `~/Documents/hakchi/roms/nes` y `~/Documents/hakchi/roms/snes`
- Carátulas: `~/Documents/hakchi/roms/covers/<nombre-del-rom>.jpg|png`
- **No se incluye ninguna ROM, carátula ni dump en este repositorio** (el
  `.gitignore` bloquea extensiones y carpetas de ROMs).
- Usa solo volcados de cartuchos que poseas, o ROMs homebrew / de dominio público.

La app valida cabeceras iNES y mappers de NES (0, 1, 2, 3, 4, 5, 7, 9, 10, 86,
87, 184, FDS) y marca PAL y mappers no soportados. Las ROMs de SNES necesitan
una consola SNES o cores de RetroArch en una NES Classic.

---

## 🔒 Seguridad de la app

- El servidor escucha **solo en 127.0.0.1**, con **allowlist de Host**,
  **validación de Origin** y **token de sesión** (`X-Hakchi-Token`) en todo POST
  `/api/*`, además de CSP / `nosniff` / frame-deny.
- Los payloads se verifican con un **manifiesto SHA-256** antes de
  instalar/sincronizar (`./hakchi payload verify`). `scripts/notarize.sh` queda
  listo para firma Developer ID + notarización cuando haya credenciales Apple.
- Sin telemetría ni llamadas de red salientes desde la app.
- Ver [docs/AUDIT.md](docs/AUDIT.md) para la auditoría y el endurecimiento
  pendiente (notarización Developer ID).

---

## 🧪 Tests

```bash
export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
dotnet run --project tests/Clover.Tests -c Release
```

El transporte USB falso emula `PING`, `EXEC_NEW_RESP`, `STDOUT`, `STDERR`,
`RESULT` y `FLOW_STAT`, validando framing, hilos, sesiones y códigos de salida.

La CI ejecuta build + ambas suites de tests en macOS (`.github/workflows/ci.yml`).
Tests del motor de sync (códigos, `.desktop`, carpetas, diff incremental,
manifiesto y capacidad):

```bash
export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
dotnet run --project tests/Sync.Tests -c Release
```

---

## 📚 Documentación

- [docs/ROADMAP.md](docs/ROADMAP.md) — fases y notas técnicas
- [docs/AUDIT.md](docs/AUDIT.md) — funcionalidad, seguridad, completitud y plan
- [docs/USER_GUIDE.md](docs/USER_GUIDE.md) — guía de usuario (app, CLI, sync, saves)
- [docs/RECOVERY.md](docs/RECOVERY.md) — recuperación y vuelta a stock
- [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) — mappers, regiones y límites
- [docs/CONSOLE_TESTS.md](docs/CONSOLE_TESTS.md) — plan de pruebas con consola (FEL, instalación, sync, SNES, FDS, saves, restore)
- [docs/MEMORIA.md](docs/MEMORIA.md) — memoria y bitácora del proyecto
- [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) — referencia completa de desarrollo
- [docs/index.html](docs/index.html) — landing bilingüe

---

## 📄 Licencia y créditos

**GPL-3.0** — ver [LICENSE](LICENSE) y [NOTICE](NOTICE).

- Portado desde [hakchi2 CE](https://github.com/TeamShinkansen/Hakchi2-CE) y
  [FelLib](https://github.com/TeamShinkansen/FelLib) (GPL-3.0).
- Los payloads de `vendor/` proceden de hakchi2 CE v3.9.3 (GPL-3.0).
- Logo y trabajo original: **@Retsel**.

<div align="center">
<sub>Desarrollado por <b>@Retsel</b> · GPL-3.0 · hecho en macOS</sub>
</div>
