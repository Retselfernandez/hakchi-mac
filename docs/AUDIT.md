# Auditoría funcional y de seguridad — 2026-12-27

## Funcionalidad por área

| Área | Estado | Estimación |
|---|---|---|
| USB + FEL + verificación + backup | Probado en hardware real | 100 % |
| Memboot + Clovershell + exec/upload | Implementado, tests con transporte falso | 80 % (hardware 0 %) |
| Instalación hakchi (hmods + boot) | Implementado, sin probar en consola | 75 % (hardware 0 %) |
| Grow / restore / verify | CLI implementado, sin probar | 70 % (hardware 0 %) |
| Sincronización de juegos (F2) | **No implementada**; solo biblioteca + selección | 10 % |
| App (UI, estados, modal, instalación) | Implementada; sin probar con hardware | 80 % |
| Seguridad y higiene | Host/Origin/CSP corregidos; faltan checksums y firma | 60 % |
| QA / CI / distribución | Solo tests fake; sin CI ni notarización | 35 % |

**Global: ~55 %** para un producto completo que instale hakchi y añada juegos.
Solo "instalar hakchi": ~70 % (falta validación en hardware y pulido).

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

Pendiente (defensa en profundidad):

- [ ] Token de sesión aleatorio para POST destructivos (además de Host/Origin).
- [ ] Manifiesto SHA-256 de los payloads (boot.img, hmods, fes1, uboot) y
      verificación antes de instalar.
- [ ] Firma Developer ID + notarización de la app; hoy es ad-hoc.

## Plan para cerrar el 45 % restante

1. **Validación F1 en hardware** (mayor riesgo): `hakchi install` sin `--yes`
   (memboot + Clovershell + transferencia), `flash-kernel` del stock, luego
   `install --yes`, `verify` y `grow`. Corregir lo que salga.
2. **F2 sincronización**: empaquetado de ROMs (`.desktop`, carátulas, carpetas),
   subida por Clovershell, límites de capacidad y 30/pantalla, modelo de consola
   (NES/SNES) y cores, saves. Botón y progreso en la app.
3. **App**: grow/verify/restore desde la UI, reconexión tras instalar, estados de
   error, confirmaciones.
4. **Tests/CI**: tests de framing FEL y endpoints del servidor, GitHub Actions
   (build + tests), y release firmada/notarizada.
5. **Docs**: guía de usuario, recuperación (brick → reflashear), matriz de
   compatibilidad de mappers/regiones.
