# Aviso «solicitud enviada» en iniciación, afiliación e incorporación (25-dic-2026)

Antes solo Aumento de Salario y Exaltación avisaban a Régimen Interior, Gran Tesorería, Gran Hospitalaria y Gran Maestría al enviar la solicitud. Ahora lo hacen también:

- Iniciación: `POST /api/candidatos/.../solicitud-iniciacion` (`CandidateWorkflowEndpoints.SubmitInitiationRequestAsync`).
- Afiliación e incorporación: `POST .../expedientes/{id}/solicitud-ceremonia` (`AdmissionCeremonyEndpoints`).

Usa `CeremonyDepartmentNotices.NotifyReviewRequestedAsync` (best-effort, mismos destinatarios por cargo vigente). La respuesta agrega `noticesCreated`. `CeremonyLabel` ahora nombra «Incorporación». Sin migración (plantilla ya existente), sin cambios de UI ni de demo (el aviso es del servidor).
