# Máster edita fichas de insinuados (31-dic-2026)
Pedido del Sponsor: como hay postulantes antes de la salida a producción, el Máster debe poder editar las fichas de postulantes para cumplir los plazos de insinuados.
## Hecho (servidor)
- `IInstitutionalAccessService.CanEditCandidateProfile` = Máster o quien administra el Taller (`CanManageOrganization`). Aplicado a guardar ficha, foto (adjuntar/subir), leer ficha y leer foto privada (`CandidateIntakeEndpoints.cs`) y a la vista `candidateprofile` (`DynamicViewAccess.cs`).
- No cubre votaciones, balotaje, circuito de iniciación ni autorización de ceremonias. Escrituras auditadas con el usuario.
## Pendiente (pantalla)
La pantalla de ficha aún no ofrece al Máster un camino: `CandidateProfilePage` exige `canReview` (Gran Secretaría) y el listado `revision-gran-secretaria` exige Gran Secretaría. Falta decidir/implementar la entrada del Máster (listado + edición sin botones de aprobación).
