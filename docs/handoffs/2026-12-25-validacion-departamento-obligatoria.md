# Validación de Gran Tesorería y Gran Hospitalaria obligatoria (25-dic-2026)

Decisión del Sponsor: la validación humana de ambos departamentos es obligatoria en las 5 ceremonias (iniciación, afiliación, aumento de salario, exaltación, incorporación).

- `CeremonyEligibilityPolicy.Evaluate(..., requireDepartmentReviews: true)` siempre agrega los requisitos `treasury_review` y `hospitalaria_review`; sin validación quedan Observed («Falta la validación de …») y `/autorizar` responde 409.
- Llamadores: `CeremonyEndpoints.BuildEligibilityContextAsync` y `CeremonyReviewQueueEndpoints`.
- Demo (`pmgmApi.ts`): la cola mock trae ambos requisitos pendientes; validar los aprueba, corregir/rechazar los deja observados.
- Ficha `revision-departamento-ceremonias` actualizada. Presupuesto inicial subido a 187_500.
- Impacto: solicitudes en curso y datos semilla quedan Observadas hasta que ambos departamentos validen. Sin migración.
- Pruebas: `CeremonyDepartmentReviewPolicyTests` (5 tipos), `CandidatePublicationEvidenceHttpTests` (siembra ambas validaciones), `ceremonyTreasuryRights.test.ts`.
