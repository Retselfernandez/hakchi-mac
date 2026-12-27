<div align="center">

[English](README.md) · [Español](README.es.md)

<img src="docs/assets/logo.png" alt="hakchi-mac" width="150" />

# hakchi-mac

### Native macOS port of hakchi2 CE — FEL, Clovershell and a guided app

Connect a **NES Classic / SNES Classic** to your Mac over USB, verify it, back up
its kernel and install hakchi — **no VM, no Windows, no kernel extensions**.

🌐 **Landing page:** https://retselfernandez.github.io/hakchi-mac/

[![License: GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-F0565C)](LICENSE)
[![Platform](https://img.shields.io/badge/macOS%2013%2B-Apple%20Silicon-0A0B0E?logo=apple&logoColor=white)](#-requirements)
[![.NET](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)](#-requirements)
[![USB](https://img.shields.io/badge/USB%20FEL-1F3A%3AEFE8-F0565C)](#-how-it-works)
[![Tests](https://img.shields.io/badge/tests-Clover%20fake%20suite-3FD68C)](#-tests)
[![Status](https://img.shields.io/badge/status-F1%20%2B%20F2%20NES%20validated-3FD68C)](#-status)
[![Web](https://img.shields.io/badge/web-landing-3FD68C)](https://retselfernandez.github.io/hakchi-mac/)

<img src="docs/assets/nes-front.png" alt="NES Classic" width="420" />

</div>

---

## 📖 What is hakchi-mac?

[hakchi2 CE](https://github.com/TeamShinkansen/Hakchi2-CE) is the de-facto tool to
add games to the NES/SNES Classic Mini, but it is **Windows-only** (WinForms +
LibUsbDotNet). On Apple Silicon the usual workaround is a slow x86 Windows VM.

**hakchi-mac** is a native macOS port of the core, plus a guided app:

- **FEL over libusb** — the Allwinner boot ROM protocol, straight from macOS.
- **Kernel backup** — reads the stock Android boot image from NAND (read-only).
- **Clovershell** — the shell exposed by hakchi's RAM kernel, over raw USB bulk.
- **Guided app** — a Swift/WKWebView shell with a local .NET server (SSE events):
  live device state, LED feedback, library with covers, confirmation modal.

> ✅ **Validated on real hardware.** F0 (USB/FEL/verify/backup), F1
> (persistent hakchi install) and F2 NES sync work on a NES Classic.
> **39 games** are visible in one list: 30 originals plus 9 added games
> (Circus Charlie, M.C. Kids, Little Nemo, the 4 Ninja Turtles titles,
> R.C. Pro-Am and Baseball Stars). Incremental sync (second pass uploads
> 0 files), capacity check, stale-game cleanup and automatic reboot were
> validated. Optional folders (`--folders auto`), **SNES/SFROM (Canoe)** and
> **FDS** packaging are implemented and covered by tests/dry-run; their
> hardware validation, in-app install validation and RetroArch cores are
> pending. See [docs/CONSOLE_TESTS.md](docs/CONSOLE_TESTS.md).
> See [Status](#-status) and [docs/AUDIT.md](docs/AUDIT.md).

---

## 🚦 Status

| Phase | What | State |
|---|---|---|
| **F0** | USB + FEL + board verification + kernel backup | ✅ Validated on hardware (`0x00166700`) |
| **F0.5** | Live USB state (FEL / normal / none) + Verify button | ✅ Validated on hardware |
| **F1** | Memboot, Clovershell, hmods transfer, `boot`, restore, grow, verify | ✅ Persistent install validated on hardware · grow/restore/app install pending |
| **F2** | Game sync (`.desktop`, covers, folders, saves, capacity) | ✅ NES validated on hardware (39 games, incremental, reboot, app + CLI) · 🟡 SNES/SFROM + FDS implemented (pending hardware) · RetroArch pending |
| **F3** | QA/CI, signing & notarization, docs | 🟡 Partial |

Full plan: [docs/ROADMAP.md](docs/ROADMAP.md) · Audit & remaining work:
[docs/AUDIT.md](docs/AUDIT.md).

---

## ✨ Features

| | Feature | Detail |
|---|---|---|
| 🔌 | **Native FEL** | libusb + IOKit, no kext, no VM; Apple Silicon native |
| 🧪 | **Board verification** | Reads `0x00166700` before touching anything |
| 💾 | **Kernel backup** | 4 MB Android bootimg via one U-Boot command, byte-level progress |
| 🐚 | **Clovershell client** | `ping`, `exec`, `stdin` with flow control, file upload |
| 🧩 | **Install chain** | FEL → memboot → Clovershell → basehmods + `hakchi.hmod` → `boot` |
| 🛟 | **Safety gates** | Backup required, explicit confirmation / `--yes`, stock-kernel restore (`hakchi restore`) |
| 📚 | **Library** | Cover gallery, 120-per-page pagination, mapper/region validation, selection |
| 🎮 | **Game sync** | NES/FDS/SNES (Canoe SFROM), `.desktop` + cover, CRC32 code, Clovershell tar upload, incremental manifest, pruning, capacity, optional folders, retries/backoff |
| 🖥️ | **Native app** | Swift WKWebView shell + local .NET server, SSE live updates |
| 💡 | **Reactive LED** | The NES front LED goes green only after FEL is verified |
| 🎨 | **Custom boot splash** | 1280×720 hakchi-mac splash with “developed by Retsel” credit and landing URL (`hakchi splash set/reset`) |
| 🧪 | **Tests** | Fake USB transport validates Clovershell framing without hardware |

---

## 🧠 How it works

```mermaid
graph LR
  APP["Swift app<br/>(WKWebView)"] -->|"SSE + HTTP 127.0.0.1"| SRV[".NET 11 server"]
  CLI["hakchi CLI"] --> SRV
  SRV --> FEL["FelLib port<br/>(FEL)"]
  SRV --> CLV["Clovershell client"]
  SRV --> LIB["ROM library + covers"]
  FEL --> USB["libusb 1.0"]
  CLV --> USB
  USB --> CONSOLE["NES / SNES Classic<br/>1f3a:efe8"]
```

<details>
<summary><b>Project layout</b></summary>

```
src/HakchiMac.Usb/          libusb P/Invoke, device enumeration, bulk transport
src/HakchiMac.Fel/          FEL port (verify, read/write memory, U-Boot commands)
src/HakchiMac.Clovershell/  Clovershell client (exec, stdin, flow control)
src/HakchiMac.Sync/         F2 sync engine: packaging, originals, folders, diff, capacity
src/hakchi-server/          HTTP + SSE server, install/sync flow, ROM library
src/hakchi-cli/             CLI: usb · fel · clover · install · sync · restore
ui/                         Swift shell, app.html, logo, NES render
scripts/sync-games.py       Compatibility wrapper for `./hakchi sync`
tests/Clover.Tests/         Fake transport tests
tests/Sync.Tests/           Packaging, folders, incremental diff, capacity tests
vendor/                     GPL payloads (fes1, uboot, boot.img, boot-clover.img, hmods)
docs/                       Landing page, roadmap, audit, development notes
```

</details>

---

## 📋 Requirements

- **macOS 13+** (developed and tested on macOS 26, Apple Silicon M2)
- **.NET 11 SDK** and **libusb 1.0** (`brew install dotnet libusb`)
- **Xcode Command Line Tools** (to compile the Swift shell)
- A **USB-C hub / adapter with USB-A data ports** if your Mac has no USB-A
- A **micro-USB data cable** (not charge-only) and 5 V power for the console
- An original **kernel backup** before any write

---

## 🚀 Quick start

```bash
brew install dotnet libusb

# Build the CLI and run the tests
./build.sh
dotnet run --project tests/Clover.Tests -c Release

# Detect the console (FEL mode: hold Reset, power on, release)
./hakchi usb list
./hakchi fel info

# Back up the stock kernel (read-only)
./scripts/dump-kernel.sh
```

Native app:

```bash
./scripts/build-app.sh      # Swift shell + self-contained .NET core + icon
./scripts/run-app.sh        # real mode (requires a console)
./scripts/run-app.sh --demo # simulated flow, no console
```

---

## 🛠️ CLI

| Command | What it does |
|---|---|
| `hakchi usb list` / `watch` | Enumerate USB devices / wait for FEL |
| `hakchi fel info` | Verify the board ID (read-only) |
| `hakchi fel dump --fes F --uboot U --out file` | Read the kernel partition |
| `hakchi fel memboot --boot B --fes F --uboot U` | Boot a RAM kernel (`boota`) |
| `hakchi install [--yes]` | Full chain: FEL → memboot → Clovershell → hmods → boot |
| `hakchi clover ping` / `exec "cmd"` / `upload L R` | Clovershell access |
| `hakchi clover check-kernel <img>` | Upload + validate, no flash |
| `hakchi clover flash-kernel <img> --yes` | Write kernel (`sntool` + `flashBoot2`) |
| `hakchi clover grow [--yes]` | `sunxi-part grow` dry-run / apply |
| `hakchi clover verify` | Post-install status (`uname`, `df`, version) |
| `hakchi sync [--dry-run] [--folders auto|none] [--reboot]` | F2: sync selected NES games + originals over Clovershell |
| `hakchi restore [--list] [--yes]` | Restore the stock kernel from the latest backup (or `--dump file`) |
| `hakchi saves backup [--out file.tar]` / `restore file.tar --yes` | Backup / restore console profile (saves + save-states) |

Game sync (F2, validated on hardware; requires the RAM kernel / Clovershell):

```bash
./hakchi sync --dry-run                          # preview plan
./hakchi sync --folders none                     # default: single list
./hakchi sync --folders auto --max-per-folder 30 # optional folder pages
./hakchi sync --only-originals --reboot          # originals only + auto reboot
```

`--yes` is required for every destructive action. Without it, commands stop
before writing NAND.

---

## 🛡️ Safety

1. **Backup first.** The install path refuses to run without a backup in
   `~/Documents/hakchi/dumps/kernel-*.bin`.
2. **Explicit confirmation.** The app shows a modal; the CLI requires `--yes`.
3. **FEL is volatile.** `memboot` only writes RAM — unplugging the console
   returns to the stock firmware.
4. **Restore.** `hakchi clover flash-kernel <stock dump> --yes` writes the
   original kernel back.
5. **Never unplug** while the console is flashing.

---

## 🎮 Library & ROMs

- Local folders: `~/Documents/hakchi/roms/nes` and `~/Documents/hakchi/roms/snes`
- Covers: `~/Documents/hakchi/roms/covers/<rom-basename>.jpg|png`
- **No ROMs, covers or dumps are included in this repository** (`.gitignore`
  blocks ROM extensions and folders).
- Only use dumps of cartridges you own, or homebrew / public-domain ROMs.

The app validates NES iNES headers and mappers (0, 1, 2, 3, 4, 5, 7, 9, 10, 86,
87, 184, FDS) and flags PAL and unsupported mappers. SNES ROMs need a SNES target
or RetroArch cores on a NES Classic.

---

## 🔒 Security

- Server binds **127.0.0.1 only**, with **Host allowlist**, **Origin check** and
  a per-run **session token** (`X-Hakchi-Token`) on every POST `/api/*`, plus
  CSP / `nosniff` / frame-deny headers.
- Payloads are verified against a **SHA-256 manifest** before install/sync
  (`./hakchi payload verify`). `scripts/notarize.sh` is ready for Developer ID
  signing + notarization when Apple credentials are provided.
- No telemetry and no outbound network calls from the app.
- See [docs/AUDIT.md](docs/AUDIT.md) for the audit and remaining hardening
  (Developer ID notarization).

---

## 🧪 Tests

```bash
export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
dotnet run --project tests/Clover.Tests -c Release
```

The fake USB transport emulates `PING`, `EXEC_NEW_RESP`, `STDOUT`, `STDERR`,
`RESULT` and `FLOW_STAT`, validating framing, threads, sessions and exit codes.

CI runs build + both test suites on macOS (`.github/workflows/ci.yml`). Sync
engine tests (codes, `.desktop`, folders, incremental diff, manifest, capacity):

```bash
export DOTNET_ROOT=/opt/homebrew/opt/dotnet/libexec
dotnet run --project tests/Sync.Tests -c Release
```

---

## 📚 Documentation

- [docs/ROADMAP.md](docs/ROADMAP.md) — phases and technical notes
- [docs/AUDIT.md](docs/AUDIT.md) — functionality, security, completeness and plan
- [docs/USER_GUIDE.md](docs/USER_GUIDE.md) — user guide (app, CLI, sync, saves)
- [docs/RECOVERY.md](docs/RECOVERY.md) — recovery and stock restore
- [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md) — mappers, regions and limits
- [docs/CONSOLE_TESTS.md](docs/CONSOLE_TESTS.md) — hardware test plan (FEL, install, sync, SNES, FDS, saves, restore)
- [docs/MEMORIA.md](docs/MEMORIA.md) — project memory / status log (Spanish)
- [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) — full development reference
- [docs/index.html](docs/index.html) — bilingual landing page

---

## 📄 License & credits

**GPL-3.0** — see [LICENSE](LICENSE) and [NOTICE](NOTICE).

- Ported from [hakchi2 CE](https://github.com/TeamShinkansen/Hakchi2-CE) and
  [FelLib](https://github.com/TeamShinkansen/FelLib) (GPL-3.0).
- Vendored payloads in `vendor/` come from hakchi2 CE v3.9.3 (GPL-3.0).
- Logo and original work: **@Retsel**.

<div align="center">
<sub>Desarrollado por <b>@Retsel</b> · GPL-3.0 · made on macOS</sub>
</div>
