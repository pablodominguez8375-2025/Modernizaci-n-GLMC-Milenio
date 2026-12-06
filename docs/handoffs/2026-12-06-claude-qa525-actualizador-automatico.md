# Handoff 2026-12-06 — Claude — QA525 actualizador automático (auto-web) OPERATIVO

Issue: #1010. Registro detallado en sus comentarios.

## Estado verificable
- **QA glmdch:** sirve `ec347a17dd5eaa51233b4f49818ea1f97b2382ba`. Lo instaló el actualizador automático (`QA525_AUTOWEB=auto-web ACTIVE`, 2026-12-06 22:48Z) sobre la base manual `d62e76f4` (login RUT: backend + tema Keycloak).
- **Actualizador en el host:** `/opt/centenario/qa525-autoweb/`, config `738b674201d97f1c18e68d9a0a8f229d9c60924b3a0d9be663ccbadf7112475d`, timer `pmgm-qa525-autoweb.timer` habilitado (cada 10 min), bandeja `/srv/pmgm-qa525-autoweb-inbox`.
- **Política firmada:** g2, `ops/qa525/autoweb/policy.json` (+ `.sig`) y `/etc/pmgm/qa525-autoweb-policy.json`. Sha `e97e2c3e…`, vence **2026-12-13T15:00Z**, 5 releases (se usó 1). Clave del Sponsor `SHA256:3SNnVi1hFsmZvloe/GtlviXXNQL8ESOG78HGg/KN9/Y`, variable de repo `QA525_AUTOWEB_SIGNER_PUBKEY`.
- **PR fusionados a `dev`:** #1115, #1117, #1119, #1121, #1122, #1123, #1125, #1126, #1127, #1130, #1131.
- **`main`:** sin cambios.

## Diseño vigente (contrato v1.4, `docs/qa/QA525-AUTOWEB-CONTRACT-V1.md`)
- **Productor:** `.github/workflows/qa-release-envelope.yml`.
  - Etapas: gate → build con `ops/qa525/autoweb/web.Dockerfile` (base nginx pura, pines reproducibles) → atestación → release `qa-autoweb-<sha>`.
- **Clasificador F5_WEB_ALL (decisión del Sponsor):**
  - Todo `frontend/` va solo.
  - `docs/`, `tests/`, `scripts/`, `.github/`, `ops/` y los `*.md` de raíz se ignoran.
  - Backend e infraestructura van por vía manual.
  - Sin cambio web: `NO_WEB_CHANGE`.
- **Re-semilla (decisión del Sponsor):** el ancla es la semilla firmada o el último `qa-manual-<sha>` (línea `qa525_rebase=`). Los releases son acumulativos y se admite salto de sequence.
- **Host:** glmdch no tiene salida a internet. El celular del Sponsor (`ops/qa525/autoweb/qa525-autoweb-relay.sh`, relay del `qa-autoweb-*` más reciente) sube a la bandeja. El host re-verifica todo offline (gh pineado + trusted root).
- **Docker 29 con almacén containerd:**
  - el Id de una imagen es el digest del manifiesto OCI;
  - lo vacío en la config se omite (forma canonizada en `qa525-vnext-release-envelope.py`).

## Operación
- **Web:** en Termux, `bash ~/qa525-autoweb-relay.sh soporte@sistema.granlogiamixta.cl 22107`; el timer lo instala en ≤10 min. Verificación: `journalctl -u pmgm-qa525-autoweb.service | grep QA525_AUTOWEB`.
- **Backend o infraestructura:**
  - cambiar `ops/qa525/manual-update/request.txt` en `dev`; esto publica `qa-manual-<sha>` (`qa-manual-update-images.yml`);
  - el celular sube el paquete a `/home/soporte/qa525-manual-<sha>`;
  - `scripts/qa/operators/qa525-manual-update.py --check` y luego `--run` con «Autorizo» del Sponsor.
  Hace respaldo, migraciones EF como `pmgm_migrator`, grants BD2, API, WEB y tema Keycloak, con rollback por servicio.
- **Upgrade del actualizador:** timer apagado, `qa525-autoweb-install.py upgrade 64512:655365`, timer encendido.
- **Política semanal:** la calibración (`qa-autoweb-policy-calibrate.yml`, a pedido vía `ops/qa525/autoweb/calibrate-request.txt`) da los pines. El JSON canónico lo firma el Sponsor en Termux.

## Reglas del Sponsor
- «Autorizo» literal antes de cada paso que modifica el host; `sudo -k`; un intento por paso.
- Merge solo con «fusiona #N».
- Nunca pedir passphrase ni clave privada en el chat.
- Claude no accede a glmdch: da los comandos con su plataforma ([TERMIUS]/[TERMUX]).

## Pendientes
- Renovar la política antes del 2026-12-13T15:00Z; puede subir hasta 50 releases.
- Opcional: silenciar el `reject ENVELOPE_SEQUENCE_REPLAY` que se repite mientras la bandeja apunta al release ya aplicado.
- Drive: este handoff también se copia en la carpeta del Proyecto Centenario.
