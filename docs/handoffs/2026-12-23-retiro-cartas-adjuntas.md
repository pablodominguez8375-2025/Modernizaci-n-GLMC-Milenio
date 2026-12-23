# Handoff — Cartas adjuntas al retiro (23-dic-2026)

Agente: claude. Pedido del Sponsor: al informar un retiro voluntario la Secretaría del Taller sube la carta de retiro y la carta con que el Hermano pidió retirarse; las descargan Régimen Interior y Gran Secretaría.

## Backend
- Tabla nueva `core.member_withdrawal_documents` (migración `20261223180000_AddMemberWithdrawalDocuments`): un archivo vigente por retiro y tipo (`solicitud_hermano`, `carta_taller`); reemplazar borra el anterior.
- `POST /api/gestion-logial/retiros/{id}/cartas/{kind}` (multipart): solo la Secretaría del Taller de origen, mientras el retiro esté pendiente. PDF o Word (.docx) hasta 15 MB, contenido verificado, antimalware, SHA-256. Auditoría `membership.withdrawal.letter_uploaded`.
- `GET .../cartas/{kind}`: Secretaría del Taller de origen, Régimen Interior y Gran Secretaría; otro Taller 403. Auditoría `membership.withdrawal.letter_downloaded`.
- `GET /api/gestion-logial/retiros` agrega `hasMemberRequestLetter` y `hasLodgeLetter`.

## Frontend
- «Registrar carta de retiro» pide ambos archivos (voluntario: los dos; forzoso: la carta del Taller y la del Hermano si la hay). Si una subida falla, el retiro queda registrado y se corrige desde «Trámites del Taller» (Subir/Reemplazar/Descargar). Demo igual al real. Ficha `cartas-de-retiro-adjuntas`.

## Límites
- El backend no bloquea la resolución si faltan cartas (hay retiros anteriores sin ellas); la exigencia está en la pantalla.
- No existe pantalla de resolución de retiros para Régimen Interior (`POST .../decision` solo por API): la descarga por esos roles está en la API; falta la bandeja si el Sponsor la pide.

## Afiliación e incorporación: carta de solicitud (misma fecha)
Pedido del Sponsor: según la constitución, la Secretaría del Taller sube como evidencia la Carta de Retiro Voluntario y la carta de solicitud de afiliación, en afiliación y en incorporación (ambas obligatorias; formato PDF o Word para la nueva carta, la CRV sigue en PDF por la verificación de firma manuscrita).
- Backend: nuevo tipo de evidencia `affiliation_request_letter` y requisito `affiliation_request_letter` en `AdmissionEligibilityPolicy` (Rejected si falta, para ambos tipos de admisión); el proyector exige la evidencia con revisión aprobada. Sin migración (el tipo es un código).
- Frontend: opción en «Tipo» de evidencia, etiqueta, requisito en la demo, ficha `carta-solicitud-afiliacion`.
- Pruebas ajustadas (expedientes «completos» ahora llevan la carta) + nuevas.
- Efecto: expedientes abiertos sin esa carta pasan a «no cumple» hasta que se suba y se revise.
