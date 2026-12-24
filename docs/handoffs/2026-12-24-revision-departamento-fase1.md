# Handoff — Revisión por departamento, fase 1 (24-dic-2026)

Agente: Claude (chat «Desarrollo»). Diseño: Project doc `claude/revision-por-departamento-ceremonias-20261223.md`.

## Decisiones del Sponsor aplicadas
- Corrección o rechazo del departamento devuelve siempre la solicitud al Taller (estado Observada); sólo Gran Secretaría rechaza de forma definitiva.
- Los tres revisores (Tesorería, Régimen Interior, Hospitalaria) verán y descargarán los anexos desde Ceremonias (fase 3).

## Fase 1 (este PR, solo backend)
- `POST /api/ceremonias/solicitudes/{id}/validaciones/gran-tesoreria` y `.../gran-hospitalaria`; cuerpo `{ decision: validate | request_correction | reject, notes }`. Roles: Gran Tesorería / Gran Hospitalaria (+ Admin Gran Logia). Motivo obligatorio si no es «validate».
- Se guarda como `CeremonyValidation` tipo `treasury_review` / `hospitalaria_review` (`SourceReference` = decisión) con auditoría `ceremony.department_review.recorded`.
- Elegibilidad: si existe decisión vigente (la última) y no es «validate», el requisito queda Observado y bloquea `POST /autorizar`; una nueva validación lo levanta.
- Compatibilidad: sin decisión registrada NO se agrega requisito (hoy nadie tiene aún bandeja para decidir). Hacerla obligatoria se activa cuando estén bandeja y avisos (fases 2–3).
- Tests: `CeremonyDepartmentReviewPolicyTests` (unitarios) y `CeremonyDepartmentReviewHttpTests` (integración, agregado a shards).

## Pendiente
- Fase 2: avisos (correo + internos) al hermano con el cargo (`OfficeAssignment` → miembro → `member_identity_links`).
- Fase 3: bandeja por departamento, descarga de anexos, paridad demo, ficha de ayuda; luego volver obligatoria la decisión.
- Fase 4: extender a afiliación/incorporación (ya aplica el mismo endpoint).
