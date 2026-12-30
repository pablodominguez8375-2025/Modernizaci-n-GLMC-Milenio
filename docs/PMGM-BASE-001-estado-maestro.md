## Handoff vigente — Issue #46, estados de asistencia — 28-09-2026 UTC

- Decisión PO registrada en GitHub Issue #46 y Drive Línea Base: Presente = asistió; Ausente = faltó sin aviso; Justificada = faltó, pero avisó, tenía permiso o comunicó una razón.
- Base de implementación: `dev@b252d1e2a1b1b5a2a111037f743b6e57823b6ef7`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` sin cambios. Rama `feature/instruction-attendance-status-20260928` creada desde ese SHA.
- Brecha confirmada: el registro de instrucciones aceptaba sólo presente/ausente y la interfaz asignaba Presente silenciosamente a todos. Mi ficha ya representaba “Justificada”; el reporte de Orden agregaba sólo presentes/ausentes.
- Este incremento añade selección obligatoria de los tres estados, conserva los registros de asistencia existentes, agrega el conteo de justificadas al reporte agregado, pruebas backend/frontend y criterios QA. No requiere migración: el estado se persiste en el campo existente.
- Cambios en rama/PR hasta CI exact-head SUCCESS; no declarar integrado/publicado antes de verificarlo. `srv01` sigue pausado por Issue #97: no instalación ni QA física/UAT. No promover `main`.

## Estado actual — Tesorería Perú USD (28-09-2026 UTC)

Este bloque supersede afirmaciones previas de estos handoffs que indiquen que las decisiones #190/#191 de moneda siguen pendientes. El PO aprobó en Drive Línea Base Maestra y en comentarios de GitHub #190/#154: libros CLP y USD separados sin conversión; componente local peruano en USD separado del aporte oficial; Gran Tesorería verifica y confirma la recepción en su cuenta bancaria para dejar al Taller al día. Issue #191 sigue pendiente sólo en políticas de anticipos, reversos y correcciones no definidas.

Fuente vigente comprobada: Decreto N.º 1.759 (emitido 15-12-2025, vigente 01-01-2026, archivo actualizado 22-09-2026) fija Perú ordinario en USD 6; no fija otras categorías USD ni tipo de cambio. Manual de Tesorería 2026 (actualizado 21-09-2026) preserva fecha real de recepción separada del período de cuota. Ver PMGM-ADR-005 y PMGM-QA-V072.

Base del trabajo: `dev@a6f5cc9f73fc485621732efd8ec021a6ba7e0dab`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111`. Rama local `feature/peru-usd-ledger-20260928`. Cambios en rama de feature; PR y CI exact-head pendientes antes de integrar. No se instaló ni se ejecutó UAT. Issue #97 mantiene srv01 pausado. No tocar `main`.

## Handoff vivo — revisión de aprobaciones — 28-09-2026 UTC

- SHA observado al abrir este handoff: `dev@26deb078a25b62fa863bf4e709e6820a337d67a2`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111`, sin promoción. PR #211 documental integrada en dev@26deb078. Pages run 36455750108 SUCCESS; `qa-current.json.sourceSha` coincide con 26deb078. QA artifact #10985078472 empaquetado; no instalado. Issue #97 mantiene la pausa de srv01.
- Revisión explícita pendiente: PR #154 solicita al PO 3 decisiones para implementar Perú en USD: (1) sublibros CLP/USD separados y sin conversión, (2) cuota local peruana en USD con mínimo oficial USD 6, (3) circuito de recepción/conciliación USD con Gran Tesorería. Es PR documental/propuesta, base antigua dev@8522b0d, head 698908e, mergeable=false y sin revisiones registradas. No aprobar ni fusionar esa base obsoleta sin comparar/rebasar primero.
- Fuente oficial Drive revisada: Decreto N.º 1.759, emitido 15-12-2025 y vigente desde 01-01-2026, Drive ID `1qsXM3CPAJw9jW1EHk3YjbNinHnexRub2` (archivo actualizado 22-09-2026): Santiago CLP 21.000, otros Orientes CLP 15.000 y Perú USD 6 para cuota ordinaria. No define importe USD para cónyuge/estudiante/tercera edad peruana ni tipo de cambio; no extrapolar. Cuadro Pago Gran Tesorería (11-09-2026) es referencia operativa. Manual Módulo Tesorería (versión 2026, actualizado 21-09-2026) describe recepción real e imputación a cuotas pasadas por mes; no resuelve presentación financiera de anticipos futuros ni política completa de reversos.
- Issue #190 ya registra la regla aprobada de dos componentes (aporte oficial + local) y ubicación en ficha de Taller; el dato oficial USD 6 existe. Antes de implementar su extensión monetaria, resolver las tres decisiones de PR #154 y no inferir categoría/tipo de cambio.
- Issue #191: regla operativa confirmada por PO de separar año de recepción del dinero del período de cuota aplicado. Sigue pendiente definición contable institucional para anticipos/recuperaciones, pagos multiperíodo y reversos/correcciones. No inventar cuentas contables; requiere fuente/decisión antes de cerrar diseño.
- Issue #63 sigue abierto para aceptación visual institucional global. En sus comentarios sólo consta aprobación parcial y ligada a SHA antiguo para Mi ficha → Biblioteca Virtual; la auditoría responsive automatizada no sustituye la revisión/aceptación del PO.
- Issue #46 ya tiene el alcance principal implementado por PR #206. Sigue una discrepancia puntual entre el criterio «justificada» y la línea base/código «presente/ausente»; no modificar ni cerrar hasta reconciliar la regla.
- Operación y releases: Issue #97 continúa pausado por instrucción vigente; levantarlo requiere instrucción explícita del Sponsor. PR #1 main ← dev permanece draft/bloqueada: su candidato UAT 739ba0b es anterior al dev actual; no solicitar aprobación de promoción antes de nuevo candidato y UAT. PR #116 está abierta en base histórica dev@5704400/head 17e1bd7; comentario PO exige autorización de merge separada, pero primero comparar el candidato con dev actual. PR #182 está cerrada sin merge y sustituida por #204.
- No hay cambios funcionales en este corte. No se instaló, no hubo QA física/UAT y main sigue intacta. Los checks/Pages/paquete prueban sólo integración/publicación/empaquetado. Revisión registrada también en Drive Línea Base Maestra.

## Handoff vivo — post-merge PR #210 — 28-09-2026

- Estado verificado: `dev@4087f47a575ba6bf48fead93838de5425a62bb10`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` sin cambios. No había clon Git local; lectura remota de ramas, árbol, fuentes y estado completada.
- PR #210 documental quedó integrada por squash en el SHA vigente. Exact-head del PR y post-merge PMGM CI, Showcase/Pages, QA Installable y Pre-UAT: SUCCESS.
- Pages artifact #10984181780 digest `sha256:4cff4268bee16ca3e48cffc9d0f0ddfff0bb1fa107571c741867a54f8b1dd566`. `qa-current.json` confirma `sourceSha=4087f47a575ba6bf48fead93838de5425a62bb10`; ZIP publicado SHA-256 `a43f2b7490b6f3b5e7b44d96c9137ae655ca5aa0aaa2f1f1686b133d7c0d9a6c`.
- QA artifact #10983728727 digest `sha256:353e3808fd25424fe1837e217303cbdc79a3c692ae62331cf04036a9ae456b92`; ZIP instalable interior SHA-256 `cbe8e16c66b4cd0d7d470160fe41102fc4212d7c35bc1f0e9acd85478fac2ceb`; BUILD-INFO verifica el SHA de origen. Paquete generado, no instalado.
- Issue #97 sigue abierto. `srv01` pausado por instrucción del Sponsor: no instalar, desplegar ni ejecutar smoke/regresión física/UAT. No promover `main`.
- Issue #46 / PMGM-BLG-078 sigue abierto. El código vigente de Mi ficha presenta historial propio de instrucciones con fecha, grado, tema, asistencia y encargado, en modo sólo consulta; la demo usa registros ficticios y la prueba frontend actual impide agregar un campo `progress` a los datos demo. La prueba no sustituye aceptación visual institucional. Antes de tocar código, identificar una brecha concreta frente a sus criterios; no duplicar lo integrado por PR #206.
- No se inició un incremento funcional. #190 mantiene pendientes tarifas/monedas; #191 requiere cerrar presentación contable. PR #182 fue cerrada sin merge y sustituida por #204.
- La continuidad se rige por estado persistente: cualquier chat o IA puede continuar leyendo START-HERE, GitHub `dev` y la Línea Base/documentos oficiales de Drive. Ningún chat o memoria conversacional es requisito ni fuente de verdad. GitHub gobierna código/backlog/decisiones técnicas; Drive conserva Línea Base y fuentes oficiales. Esta regla armoniza las instrucciones vigentes y no altera gobierno institucional.

## Verificación viva y handoff — 28-09-2026

- HEAD comprobado: `dev@57412f9afd90586899edd4885f371b96cceb36ac`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` sin cambios. No hay clone local en el workspace; inspección remota de raíz/árbol completada, sin modificaciones de código.
- PR #209 integrada por squash (head exacto `bee0f62d0da9a56eee4de3e5cb6d58b4f875a21d`). Sólo modificó la auditoría responsive y documentación para incluir SVG visibles.
- CI exact-head de #209: PMGM CI #1659, Showcase #965, QA Installable #603 SUCCESS. Auditoría Chromium: 20 perfiles, 483 estados a 360×800, 563 capturas, sin overflow detectado. Esto es evidencia automatizada; no equivale a revisión institucional, dispositivos reales ni UAT.
- Post-merge del SHA vigente: PMGM CI run 36430246829 SUCCESS; Showcase/Pages run 36430246786 SUCCESS y Deploy testing showcase SUCCESS; QA Installable run 36430246937 SUCCESS; Pre-UAT run 36430247019 SUCCESS.
- Pages artifact #10973542145, digest `sha256:f107ec8feaff05c588b3a2611e7dc9a259ebf0d1e3377e661474b61e8c469555`. Se leyó `downloads/qa-current.json`: `sourceSha=57412f9afd90586899edd4885f371b96cceb36ac`. ZIP publicado `Proyecto-Centenario-QA-srv01-57412f9afd90.zip`, SHA-256 `0e8704690a0b067ceca5734169f48cf3b9b7031bf16e0d7c3e9546b85b52f293`.
- QA artifact #10971934945, digest/SHA-256 del artefacto `8247265d7241579e9e6374356f8794e4ccfea0458239cf204481df961c2bb5b6`. ZIP interior `Proyecto-Centenario-QA-srv01-57412f9afd90.zip`, SHA-256 `b223222c8cf895f668e8489ed9ee2820938a781bd023caa67e882962a2e8ef89`; `BUILD-INFO` confirma SOURCE_SHA y run 36430246937. Paquetes de Pages y QA se construyeron separadamente y sus checksums difieren.
- Estados: funcionalidad de docencia por grado integrada en dev; auditoría SVG integrada; Pages publicado en el SHA actual; artefactos QA/Pre-UAT generados. Nada instalado, sin QA física/UAT aceptada. Issue #97 mantiene `srv01` pausado por el Sponsor; no desplegar/instalar/probar físicamente ni promover `main`.
- No iniciar otro incremento funcional sin alcance aprobado por el Product Owner. Issue #190 conserva decisiones de tarifas/monedas pendientes; #191 requiere definición de presentación contable; PR #182 está cerrada sin merge y sustituida por #204. El filtro de fecha/grado expuesto por API pero no por vista, señalado en el cruce documental, requiere alcance aprobado antes de ampliarlo.
- Próximo paso: esperar un alcance aprobado o instrucción del Sponsor para reanudar QA física/UAT. Revisar la discrepancia documental: GOV-001 conserva una frase histórica de “hilo maestro único”; START-HERE/GOV-002 y la Línea Base vigente establecen continuidad desde GitHub + Drive y verificable por cualquier IA. No cambiar reglas institucionales a partir de esa diferencia.

## Cierre integrado — Docencia por grado y consulta de Orden — 28-09-2026

PR #206 integrado por squash: rama `feature/instruction-instructors-by-grade-20260928`, SHA exacto probado `8dc936301b597b1c2aeaf0b48ec309c8456c59bc`; `dev@7f2079b3c1d89564cc181f6efad5f231de6db081`. SHA inicial `dev@1baf752c8be94e4d7b667d03ac0cad9f4b05fb31`. `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` intacta.

Se incorporó Docencia del Taller para que Segundo Vigilante registre Aprendices, Primer Vigilante Compañeros e Inmediato Ex-Venerable Maestro Maestros, con asistencia visible en Mi ficha. El reporte **Docencia de la Orden** es solo lectura: Gran Segundo Vigilante ve Aprendices; Gran Primer Vigilante, Compañeros; Inmediato Ex Gran Maestro, Maestros; Jefatura de Docencia consulta los tres grados. Cada Gran Oficial puede filtrar por Taller o ver su grado consolidado; Jefatura filtra por Taller/grado o consulta todo. Sólo incluye sesiones realizadas y conteos agregados, sin identidad de asistentes. GOV-001 §10.1, `PMGM-ARCH-018` y `PMGM-QA-V072` registran alcance, controles y criterios.

Fuentes Drive contrastadas: Línea Base Maestra `17-09-2026` (modificada 28-09); Matriz Funcional Normativa Cargos de Taller v1.0 (17-09); Constitución y Reglamento (17-09), Arts. 12.5, 20.1, 20.2 y 22.1(b). El acceso de Jefatura a los tres grados es definición expresa del Product Owner, no una atribución reglamentaria.

Checks exactos de PR #206: PMGM CI #1651, Showcase #954, QA Installable #592 — SUCCESS. Post-merge sobre `dev@7f2079b…`: PMGM CI #1652, Showcase/Pages #955 (Deploy SUCCESS), QA Installable #593 y Pre-UAT #393 — SUCCESS. Frontend local: lint/build y 216/216 pruebas SUCCESS; privacy/classification/migration gates 12 tratamientos, 99 campos y 55 migraciones SUCCESS. .NET SDK no disponible localmente; backend, PostgreSQL/S3/ClamAV, smoke/piloto y build fueron verificados por CI.

Pages artifact #10967675504 digest `sha256:f7ae60ac8f7af3c8a8aa051b8c2b19820626e571795f7a4c0f221395a0054053`; `qa-current.json` interno confirma `sourceSha=7f2079b3c1d89564cc181f6efad5f231de6db081`. El ZIP QA descargable desde Pages tuvo checksum verificado `567b15253b585c7919ae90afe05dda43d5827112885b783b7f7172c874e14cc3`. QA Installable artifact #10966054591 digest `sha256:19cac46d170b79fe09d2f8be0814c78d2be0f14540e51e6eb63552feab965414`; paquete interno `Proyecto-Centenario-QA-srv01-7f2079b3c1d8.zip` checksum `01eea675c476ec4e55c690c26101f27ec8aa5eee6c231397ee9c00fe0084b279`; BUILD-INFO coincide con `SOURCE_SHA=7f2079…` y MANIFEST 780/780 verificado. Pre-UAT artifact #10966654846 digest `sha256:1a291bb7d38c7908c959fcf7f94b8629996895b7c7fde275960340420e5d1a7f`. Las copias del paquete de Pages y del artifact QA se generaron en ejecuciones distintas, con checksums distintos, pero ambas trazan al mismo SHA fuente.

Issue #97 sigue abierto. `srv01` permanece pausado: no se instaló ni ejecutó smoke/regresión física/UAT. Publicación y empaquetado no significan aceptación. No promover a `main`. El registro/handoff siguiente está en START-HERE y NEXT; ver PR #207 para la actualización documental final.

## Cierre documental integrado — PR #204 — 28-09-2026

**SHA integrado:** `dev@4f1396820846342f3bd5091b51c6a62857d3a39c`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111`. PR #204 se fusionó por squash desde `docs/refresh-logial-crosswalk-20260928`, HEAD exacto `7b5fffa067154c5453ecfed20e84c7687780a29f`. SHA de inicio: `c05fa74e4e481a481a4e5054512675b006c4c57a`.

Se actualizó el cruce de menús referenciales y el handoff NEXT; sin cambios de código, permisos, migraciones o funciones. El nuevo informe es `docs/reviews/PMGM-REV-LOGIAL-MENUS-2026-09-28.md`. El menú **Taller → Ficha del Taller** está condicionado por capacidades: Secretaría del Taller edita; Venerable consulta; Hermano no ve la opción en Demo. No se amplían permisos. Mis planchas y Resumen del Taller ya constan integrados. La API de instrucciones admite filtros fecha/grado que faltan en la vista; la Oficialidad histórica por períodos requiere confirmar una fuente institucional y alcance.

Exact-head PR #204: PMGM CI #1645, Showcase #946 y QA Installable #584 SUCCESS. Post-merge: PMGM CI #1646, Showcase/Pages #947 con Deploy SUCCESS, QA Installable #585, Pre-UAT #391 SUCCESS. Pages artifact #10947342572 digest `sha256:c657c49f942ed48775cde2e9260cc1cb62d2027466241bc95f7966fc28d7d5b1`; evidencia #10947551850 digest `sha256:d9ee224ea735874c5590ad078b36517c16b924255e2bf06a7614df19f0ee6aeb`; QA Actions #10947382198 digest `sha256:78056dbe4c062b23f66718dbca0feafddc73c50479c001a0fdcc05a39fddbec0`; Pre-UAT #10947138143 digest `sha256:1979ab2b6d5bf4827a78e8f92fc4b02f6419312a47de5d359187104eb22f88b3`.

Pages publicado; `qa-current.json` confirma `sourceSha=4f1396820846342f3bd5091b51c6a62857d3a39c`. ZIP QA publicado `Proyecto-Centenario-QA-srv01-4f1396820846.zip`, SHA-256 `c65cd218e7ca5b99943f31e9c364345bc99050c5a506a27b066d24ea6e83cf47`. ZIP del artefacto QA, mismo SOURCE_SHA, SHA-256 `3b29c38beae40358b07d5c296bf2cded8ccbf9c304547aedaf9fc784f4c14116`; BUILD-INFO coincide y MANIFEST valida 776/776. Empaquetar/publicar no acredita instalación ni aceptación.

PR #182 se cerró sin merge, enlazada al reemplazo #204. Issue #97 sigue abierto; `srv01` en pausa, sin instalación, smoke/regresión física ni UAT. No promover a `main`. Issues #190/#191 pendientes. No iniciar funciones nuevas sin alcance aprobado; el siguiente chat debe verificar el HEAD vivo y consultar START-HERE, estado, NEXT y Drive.

## REGLA PERMANENTE — REGISTRO AL CIERRE DE CADA TAREA

Al terminar cada tarea del proyecto, registrar el resultado en GitHub y Drive, aunque no haya cambios de código. Incluir fecha, HEAD de `dev`/`main`, alcance y archivos, PR/Issue, pruebas/gates/artefactos, situación de Pages/QA/UAT, límites y pendientes. Actualizar la Línea Base Maestra y dejar un handoff con instrucciones transferibles a cualquier IA/chat. Verificar la lectura de retorno en ambos sistemas antes de cerrar. Si una fuente no está disponible, declararlo y no inventar ni completar el estado desde recuerdos.

## CIERRE POST-MERGE — FICHA DEL TALLER, NOMBRE Y LOGO — 27-09-2026

PR #200 / Issue #199 quedó integrada por squash en `dev@d455d454dff0e8cb135ca8d21c04bbd2242be38b`; inicio `dev@c6da21c92beac84a70fca0aadb6b26a984842242`. `main` permanece en `6dfb9546a4873baff15955cf86abfd7d47e3d111`. La ficha está accesible desde Taller con entrada directa y permite gestionar nombre, fecha de iniciación, ciudad/Oriente, país y logo opcional según roles ya vigentes. Logo: PNG/JPEG ≤2 MiB, firma validada, análisis antimalware, objeto privado y auditoría. No cambia el ID del Taller ni `TreasuryTerritory`.

En el head exacto del PR `48809f9f0d78e623593a774c1b46f48e7a9bd62a`: PMGM CI #1634 / run 36357065482, Showcase #931 / run 36357065425 y QA Installable #569 / run 36357065389 — SUCCESS. Tras merge: Showcase/Pages #932 / run 36357277072 y QA Installable #570 / run 36357277061 — SUCCESS. Frontend local 215/215, lint/build SUCCESS; backend build y suites PostgreSQL/S3/ClamAV SUCCESS en CI.

Pages artifact #10943798335 digest `sha256:56674bd800e26ebd53a77d621a67a03eefc44108e126146d2dfcf76040497023`; evidencia visual #10943753398 digest `sha256:528efbe90622f557ef90fab61b11d25978ecb9e67227f4542060fa614a92511a`. `qa-current.json` declara `sourceSha=d455d454dff0e8cb135ca8d21c04bbd2242be38b`; ZIP `Proyecto-Centenario-QA-srv01-d455d454dff0.zip`, SHA-256 calculado y coincidente `b189f06728348a78df999d7f48f1bb08898d58e9a046f5d12da3e85656c08080`. QA Actions artifact #10943758277 digest `sha256:fcc17f55691aa078ed3a8d32fbb056275b63f6c7a8be55e9a763491eaa734954`, identificado con el SHA integrado.

**No equivale a instalación ni aceptación:** `srv01` sigue en pausa; no hubo instalación, smoke autenticado en servidor, regresión física ni UAT. Issue #97 sigue abierto para QA física/UAT; `main` no se promueve. Véanse `docs/PMGM-NEXT-001-siguiente-corte-tecnico.md`, `docs/PMGM-ARCH-017-ficha-taller-origen-y-permisos.md`, `docs/qa/PMGM-QA-V071-FICHA-TALLER-LOGO.md` y changelog de la tarea.

## PR en curso — ficha del Taller con fecha, ciudad y país — 27-09-2026

PR #189 contra `dev`, desde `dev@80dd71222aa391984709847436a1dc507b679d84`; HEAD inicial `28fdadc6b00f92aad4cbb3ffaea35c801d29c7c3`. Issue #188. Campos: `EstablishedOn` (fecha histórica de creación/fundación, no `CreatedAtUtc`), `City` y `Country`. Edición backend limitada exactamente a Secretaría del Taller dentro de su organización, Gran Secretaría y Régimen Interior con scope de Orden; otros perfiles técnicos o de Taller no obtienen este permiso.

`TreasuryTerritory` permanece independiente; ubicación no asigna automáticamente tarifas. Frontend local 212/212, lint/build y gates estructurales de migración, privacidad y clasificación SUCCESS. Para el HEAD inicial `28fdadc6b00f92aad4cbb3ffaea35c801d29c7c3`, PMGM CI #1610, Showcase #898 y QA Installable #536 SUCCESS; el Showcase fue validación de PR, sin despliegue Pages. Se añadió un commit documental después de esos resultados; volver a verificar los gates sobre el HEAD final del PR. Pages/paquete no es instalación/UAT; `srv01` sigue en pausa e Issue #97 abierto. `main` no se modifica. Especificación: `docs/PMGM-ARCH-017-ficha-taller-origen-y-permisos.md`.

## CIERRE POST-MERGE — MIS PLANCHAS — 27-09-2026

HEAD verificado de `dev`: `49744d10472e739580f58e0752e211ce25f22655`; PR #185 integrada. `main` permanece intacta en `6dfb9546a4873baff15955cf86abfd7d47e3d111`.

Gates exact-head SUCCESS: PMGM CI #1604 (run `36288091657`), Showcase/Pages #890 (run `36288091706`), QA Installable #528 (run `36288091679`) y Pre-UAT #376 (run `36288091698`). El despliegue de Pages pasó.

Se verificó la URL pública `/downloads/qa-current.json` y se descargó el paquete desde Pages. `sourceSha=49744d10472e739580f58e0752e211ce25f22655`; SHA-256 esperado y calculado `d4f2162cf183120efc1491654b594966ba2f76c1d2134b45000d27f323f9f931`; BUILD-INFO identifica el mismo SHA y MANIFEST valida 768/768. Artifact Pages #10921566427, digest `sha256:42efde6c2eec1f488a9a67a1a5778d56549f3446eb1d9abb895175419736e1a1`. El build se publicó por el flujo post-merge; `SOURCE_REF` conserva el nombre de la rama del PR y el workflow usa el merge SHA exacto.

Artifact QA #10921187044, digest `sha256:b32be48b4c7fc926d426331aecdef7dd68c1116aaac8547353dc5d81c85058db`; BUILD-INFO del mismo SHA y MANIFEST 768/768. Artifact Pre-UAT #10921176157, digest `sha256:cb54e8d1472d37b1729591230ab91a97e700f33ee19c92b0051565e4db1da58a`.

**Límite vigente:** `srv01` sigue en pausa. No hubo instalación, smoke autenticado en servidor, regresión física ni UAT; CI y artefactos no son aceptación QA/UAT. Issue #97 continúa abierto. Esta sección supersede los estados de pre-merge de abajo.

## CONFIRMACIÓN DE REVISIÓN VISUAL — MENÚ ACTIVO DORADO — 26-09-2026

Pablo confirmó «Quedó perfecto» tras revisar la demo publicada. Queda aceptado visualmente el resaltado dorado del menú activo al tocar «Mi calendario», manteniendo el azul institucional en los demás accesos y en la barra. Esta constancia registra revisión visual del Sponsor / Product Owner sobre la demo; no constituye aceptación de instalación real, QA ni UAT. No abre un nuevo incremento funcional. 
## CORTE INTEGRADO — MENÚ ACTIVO DORADO AL TOCAR — 26-09-2026

- **Código integrado:** PR #179 fusionado por squash en `dev@9eef03623fc5e441bb254d057ed533dfce443413`; base previa `e637320655cbfb6a553b10ec88d7df1fe2b05c12`. `main` sigue intacta en `6dfb9546a4873baff15955cf86abfd7d47e3d111`.
- **Hallazgo y causa:** el `:hover` podía quedar pegado después de tocar «Mi calendario» en móvil y prevalecía sobre `.active` (especificidad `0,4,0` frente a `0,3,0`), ocultando el dorado con fondo azul translúcido y texto blanco.
- **Corrección:** `institutional-theme.css` y `member-portal.css` excluyen `.active` de sus reglas hover. El elemento seleccionado mantiene fondo institucional `#F3C609`/`#FBAE17`, texto e icono `#06148E`; los demás accesos y la barra conservan sus colores. No cambian rutas, permisos ni lógica.
- **Pruebas locales:** la prueba de contrato nueva falló con el CSS previo y pasó tras el cambio; frontend 205/205, lint sin errores, build productivo exitoso y `git diff --check` limpio.
- **Gates post-merge sobre el SHA integrado:** PMGM CI #1589 / run `36271893711`, Showcase/Pages #870 / run `36271893690`, QA Installable #508 / run `36271893691` y Pre-UAT #371 / run `36271893727` — todos SUCCESS.
- **Demo publicada:** [GitHub Pages](https://pablodominguez8375-2025.github.io/Modernizacion-GLMC-Centenario/). El artifact Pages #10916241204 tiene digest `sha256:55bce43a008c067a71f0ad172fd860ca8f040ad1a42b4dc057182a8ee583ffc1`. `qa-current.json` declara `sourceSha=9eef03623fc5e441bb254d057ed533dfce443413`, paquete `Proyecto-Centenario-QA-srv01-9eef03623fc5.zip` y SHA-256 `484678413c8cbe69eff430f0cb2181cf0ddff3d96ade998e54884f5e7abc89d1`; checksum comparado contra el ZIP publicado.
- **Artefacto QA Actions:** artifact #10915768285, digest `sha256:acb23f754addd0c40a36cbd2b34e08542a17e1028c40ff1d34b91bdc123e3549`; su `BUILD-INFO.txt` identifica el SHA integrado y `MANIFEST.sha256` valida 757/757. El ZIP dentro del artifact QA tiene SHA-256 `4d11c972686e23defa9822036a69bd96238fd0aafbdf0bcfb9b05ffbf3c0e0a7`. Pages y Actions son empaquetados independientes, ambos corresponden al mismo SOURCE_SHA; sus checksums de ZIP difieren.
- **Artefacto Pre-UAT:** artifact #10915832891, digest `sha256:0bfcdaedbf9757892526089e5a8a91ff8cfc3eb15533ab3c2abc1fc1fa56cd5f`, generado desde el mismo SHA.
- **Evidencia visual:** artifact Showcase #10916241201, digest `sha256:3c86ed7b0dd0b43ad22b2473c3b33422a9ca762197674af2992d2aa4bf656433`. La prueba de contrato cubre el hover activo; CI y artefactos no se presentan como QA física.
- `srv01` sigue pausado. No se ejecutaron instalación, despliegue, smoke autenticado en el servidor, regresión física ni UAT. Ninguno de estos checks o artefactos equivale a instalación ni aceptación de QA/UAT. Issue #97 permanece abierto; no promover a `main`.

## Corte integrado — icono de Biblioteca Virtual en Mi ficha — 26-09-2026

- **Integración:** PR #177 quedó integrada por squash en `dev@79401d05faf7cf25ab2523f283471cb10e7221a5`. `main` sigue intacta en `6dfb9546a4873baff15955cf86abfd7d47e3d111`.
- **Causa y corrección:** el SVG de libro ya se renderizaba, pero el fondo del mosaico y el trazo heredado compartían `#06148E`. El mosaico conserva el azul; el libro ahora usa dorado institucional. No cambian permisos, rutas, grado autorizado ni lógica.
- **PR exact-head:** frontend, backend, infraestructura, Showcase y paquete QA SUCCESS. El paso de despliegue Pages se omite en evento pull_request y se completó post-merge.
- **Gates post-merge:** PMGM CI run 36252401785, Showcase/Pages run 36252401856, QA Installable run 36252401796 y pre-UAT package run 36252401790 — SUCCESS en el SHA integrado.
- **Pages:** artifact 10909143548, digest `sha256:07a0639775f31f6f18a48ec0c95b88874eb19803e1df6d1f790080fad53cff01`. `qa-current.json` declara `sourceSha=79401d05faf7cf25ab2523f283471cb10e7221a5`, archivo `Proyecto-Centenario-QA-srv01-79401d05faf7.zip` y SHA-256 `4b0cc9dfb77cfeea461db5b98234da1f949db19e5a3d4cecfe8ad89a722785ee`. BUILD-INFO y MANIFEST corresponden al mismo SHA; manifiesto 756/756.
- **Artefacto QA:** Actions artifact 10910090647, digest `sha256:55bab6d86d4572323847a48f443b01ebfb2638b54ad37e4892aefd588261cc22`; BUILD-INFO identifica el mismo SOURCE_SHA y MANIFEST valida 756/756.
- **Evidencia visual:** Showcase artifact 10908979113, digest `sha256:335f5eb0504ded3b9dd839cbf64cbbe467f5b587226d6e3ebcd6a5dd716dea51`; `mi-ficha-1440x900.png` muestra el libro dorado dentro del mosaico azul.
- `srv01` continúa pausado. Artefactos y publicación no equivalen a instalación, QA física o UAT; no se ejecutaron esas actividades. Issue #97 sigue abierto; no promover a `main`.

## Hallazgo visual — mosaico de Biblioteca Virtual en Mi ficha — 26-09-2026

- La captura mostró un cuadro azul sin libro visible. El componente ya renderizaba `InstitutionalIcon` con `name="library"`; el CSS asignaba el mismo azul marino (`#06148E`) al fondo y al trazo SVG (`currentColor`), ocultando el símbolo.
- PR #177 corrige únicamente el color del libro a `var(--brand-gold)`, conserva el fondo azul y agrega una prueba de contrato visual. No cambia rutas, permisos, grado autorizado ni apertura de Biblioteca.
- La integración y evidencia post-merge se registrarán una vez que PR #177 complete sus gates. `srv01` sigue pausado; la captura/demo y CI no representan instalación ni aceptación QA/UAT.

## Corte visual integrado — navegación activa dorada — 26-09-2026

- **Integrado en `dev`:** PR #175, merge `d13428684b13f649d6732e9be4e555e90a94248d`. `main` permanece intacta en `6dfb9546a4873baff15955cf86abfd7d47e3d111`.
- **Causa corregida:** `member-portal.css` aplicaba fondo blanco translúcido y texto claro al elemento activo. La navegación seleccionada ahora usa dorado `#F3C609` / `#FBAE17` con texto e iconos azul oscuro `#06148E`, tanto en móvil como en escritorio; la barra y accesos no seleccionados siguen azules.
- **CI exact-head del PR:** SUCCESS en frontend, backend, infraestructura, smokes locales de stack, Showcase y generación instalable.
- **Gates post-merge:** PMGM CI #36250603693, Showcase/Pages #36250603669, QA Installable #36250603670 y Pre-UAT package #36250603700 — SUCCESS para el SHA integrado.
- **Demo publicada:** `qa-current.json` y `BUILD-INFO` identifican `d13428684b13f649d6732e9be4e555e90a94248d`. El ZIP publicado por Pages valida con SHA-256 `80c3340dca8bd006f391a48a986431a6f01529791fdbb0023754bdb3156fc021`; su MANIFEST valida 755/755 entradas. El paquete de QA Actions también identifica el mismo SHA y su MANIFEST valida 755/755. La evidencia visual de Showcase (`mi-ficha-390x844.png` y `mi-ficha-1440x900.png`) confirma fondo dorado y texto/iconos azul oscuro en el menú activo.
- **Límites operativos:** el paquete instalable es un artefacto, no una instalación. `srv01` sigue pausado; no se realizó instalación, smoke autenticado en el servidor, regresión física ni UAT. Issue #97 sigue abierto. No promover a `main`.

## Verificación de continuidad — 26-09-2026

- HEAD vivo verificado: `dev@b68338026f4741360392a5f448a8999060e020d3`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` permanece intacta.
- PR #172 está integrada en `dev` y PR #173 consolidó la regla visual y su evidencia documental.
- Corte post-merge registrado: PMGM CI #1575, Showcase/Pages #850, QA Installable #488 y Pre-UAT #365 SUCCESS para el SHA exacto indicado. La Línea Base Maestra de Drive y el último comentario de Issue #97 registran Pages, `qa-current.json`, BUILD-INFO, checksum y MANIFEST.
- `srv01` sigue pausado por instrucción del Sponsor. Instalación, smoke autenticado, regresión en servidor y UAT permanecen pendientes; checks y artefactos automáticos no equivalen a QA/UAT aceptadas.
- No se cambia código funcional, no se inicia otro incremento funcional y no se modifica/promueve `main`.

# PMGM-BASE-001 — Hilo Maestro y Estado Único del Proyecto Centenario

## Mejora autorizada en implementación — Mis planchas y Biblioteca Virtual por grado — 27-09-2026

El alcance aprobado permite al Hermano ver sólo sus planchas de trabajo y cargar nuevas; Secretaría puede cargar una plancha a nombre de un Hermano activo del Taller. Cada versión exige una descripción breve, registra el grado efectivo del autor y conserva la historia. El autor puede reemplazar una versión cargada por Secretaría; nadie puede reemplazar el trabajo ajeno. Tras verificar integridad y completar el escaneo antimalware sin hallazgos, la versión pasa a ser la vigente y queda visible en Biblioteca Virtual → «Planchas de Trabajo», clasificada según el grado efectivo del autor. Si una carga falla o se rechaza, se conserva la versión publicada anteriormente.

Se reutiliza el gestor documental, el almacenamiento privado y el catálogo por grado existentes; no se crea un repositorio paralelo. El grado se verifica también en los endpoints de listado, detalle y descarga directa para impedir eludir el filtro del catálogo. Las rutas de gestión genéricas no pueden saltarse la autoría ni el escaneo. La plancha de trabajo personal no es una plancha oficial de Gran Secretaría ni un documento del Gran Archivero; puede vincularse a la Tenida correspondiente sin alterar el acta ni el flujo de documentos oficiales. Implementación en curso en `feature/member-work-papers-20260927`, nacida de `dev@8f41db9dc18e4cb5f1577d35c1af86a7c4b9b138`; todavía no está integrada ni publicada. `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` intacta. No se ejecutaron instalación ni QA/UAT física; `srv01` sigue en pausa. Ver `docs/PMGM-ARCH-016-planchas-trabajo-personales-y-biblioteca.md`.

**Nombre vigente:** Proyecto Centenario / Modernización Centenario  
**Nombre histórico:** Proyecto Milenio / Modernización Gran Logia Mixta Milenio  
**Estado:** Activo  
**Sponsor / Product Owner:** Pablo Domínguez  
**Arquitectura funcional y técnica:** ChatGPT / Chatito  
**Desarrollo y automatización:** Codex  
**Rama de trabajo:** `dev`  
**Rama estable:** `main`  
**Repositorio histórico conservado:** `pablodominguez8375-2025/Modernizacion-GLMC-Centenario`  
**Regla:** GitHub es la fuente única de verdad técnica y funcional; Google Drive es la fuente documental institucional.

> Este documento reemplaza los estados parciales repartidos entre conversaciones. Desde septiembre de 2026 todo acuerdo, cambio, UAT, decisión y pendiente del proyecto debe reflejarse aquí o en documentos formalmente vinculados desde este estado maestro.

## 1. Visión institucional

Centenario construye un ecosistema digital único para la Gran Logia Mixta de Chile, sustituyendo gradualmente planillas duplicadas, procesos manuales y sistemas aislados por una plataforma modular, trazable, segura y responsive, con identidad institucional única, base de datos maestra, permisos por rol/grado/contexto, auditoría y automatización de procesos.

Principio de ejecución aprobado: **QA primero; expansión modular después**.

### Requisito permanente de responsividad

Todas las páginas, módulos y flujos del sistema deben ser responsivos y fáciles de utilizar en computador, tablet y teléfono celular. Navegación, tablas, formularios y acciones deben adaptarse a cada tamaño de pantalla; las acciones operativas principales deben permanecer visibles, no debe existir desplazamiento horizontal global y los controles deben ser aptos para interacción táctil. Cada módulo debe validarse con la matriz de resoluciones y la evidencia visual establecidas en `docs/ui/PMGM-UI-001-identidad-visual-responsive.md`; la validación de una sola vista no certifica las demás.

Flujo oficial de trabajo:

`Requisito → Diseño → Aprobación → Desarrollo → CI/QA → UAT → Documentación → Promoción a main`

No se considera estable ningún incremento que rompa compilación, migraciones, seguridad, gates, pruebas, instalación o recuperación.

## 2. Arquitectura técnica vigente

- Frontend: React + TypeScript + Vite, responsive y mobile-first.
- Backend: ASP.NET Core / .NET 10, monolito modular con límites de dominio explícitos.
- Base de datos: PostgreSQL + Entity Framework Core / Npgsql.
- Identidad: OIDC/PKCE mediante Keycloak; no autenticación casera.
- Object Storage: S3-compatible con MinIO privado en QA/piloto.
- Antimalware: ClamAV integrado al ciclo documental.
- Contenedores: Docker / Docker Compose.
- Publicación: reverse proxy + HTTPS obligatorio fuera de QA local.
- CI/CD: GitHub Actions.
- Integridad documental: SHA-256, MIME/firma, versiones y reconciliación segura.
- Cultura: `es-CL`; zona horaria institucional `America/Santiago`.
- Datos sensibles: seguridad y privacidad desde el diseño conforme al marco del proyecto para Ley 21.719.

Ambientes consolidados:

1. **Showcase standalone:** demostración visual con datos ficticios, sin depender de OIDC/API/BD/MinIO/ClamAV.
2. **QA integrado:** stack autenticado completo para validación funcional/técnica.
3. **Primera implementación / piloto:** stack reproducible con OIDC real, backups, restore y recovery drill.
4. **Producción futura:** únicamente después de UAT, hardening, credenciales definitivas, TLS, respaldo externo y aprobación institucional.

## 3. Principios funcionales obligatorios

1. Una persona posee una identidad maestra única.
2. El RUT puede ser dato de negocio, nunca PK técnica.
3. Una persona conserva toda su historia institucional aunque cambie de Taller.
4. En traslado, el Taller de origen conserva su historial y el Taller receptor crea una nueva pertenencia; no se sobrescribe la historia anterior.
5. El grado masónico vigente acompaña al hermano según su historia institucional; no se reinicia por cambio de Taller.
6. Régimen Interior posee visión transversal autorizada de miembros, estados, movimientos y consistencia de datos.
7. Gran Secretaría emite documentos oficiales, decretos, comunicados, planchas de autorización y gestiona reservas institucionales según competencias.
8. Gran Tesorería es fuente de verdad de regularidad financiera.
9. Gran Hospitalaria es fuente de verdad de obligaciones y reposiciones de su ámbito.
10. La elegibilidad de una ceremonia se deriva de requisitos verificables; no se ingresa manualmente como un “sí/no”.
11. Toda autorización debe conservar un snapshot inmutable de las evidencias y vistos buenos que justificaron la decisión.
12. Los plazos, reglas y requisitos críticos deben ser configurables y versionados cuando corresponda.
13. Notificaciones y calendario son servicios transversales; el calendario proyecta información y no reemplaza las fuentes de verdad de cada dominio.
14. Toda acción sensible debe producir auditoría trazable.
15. Los binarios documentales permanecen fuera de PostgreSQL y privados por defecto.
16. El sistema debe funcionar correctamente en escritorio y móvil.

## 4. Módulos y acuerdos consolidados

### 4.1 Core / Membresía

**Terminología institucional obligatoria:**

- el conjunto oficial de hermanos pertenecientes a un Taller se denomina **Cuadro del Taller**;
- la vista consolidada institucional se denomina **Cuadro General de la Orden**;
- cuando corresponda, puede hablarse de **hermanos del Cuadro**;
- **Padrón** se reserva para el **Padrón de la Gran Asamblea**, es decir, el conjunto de **electores vigentes habilitados para participar en la Gran Asamblea**;
- no usar **padrón** como sinónimo de listado general de hermanos, membresía o Cuadro del Taller.

- Persona maestra única.
- Ficha del hermano con historial de grados, estados, cargos, pertenencias, movimientos y antecedentes autorizados.
- Traslado entre Talleres preservando historial del origen y creando nueva pertenencia en destino.
- Estados activos/no activos, retiros voluntarios/forzosos, reintegros, defunciones y condición Past cuando corresponda.
- Trazabilidad de fechas de iniciación, aumento de salario, exaltación, retiros y reintegros.

### 4.2 Régimen Interior

Debe poder consultar y reportar, a nivel de toda la Orden y por Taller:

- hermanos activos y no activos;
- retiros voluntarios y forzosos;
- defunciones;
- hermanos Past activos;
- estado de morosidad recibido desde Tesorería;
- fechas de movimientos y grados;
- consistencia histórica de miembros;
- ceremonias y movimientos informados;
- validaciones requeridas antes de autorizaciones.

Régimen Interior no reemplaza a Tesorería ni Hospitalaria como fuente de verdad de sus respectivos estados.

### 4.3 Gran Secretaría

Funciones consolidadas:

- decretos y comunicados;
- planchas oficiales de autorización de ceremonias;
- validación/gestión de solicitudes administrativas;
- uso de Gran Templo y salas de Secretaría sujeto a disponibilidad;
- muro institucional oficial, separado de canales fraternales;
- trazabilidad de emisión, versiones, destinatarios y lectura cuando corresponda.

Una plancha de autorización sólo puede emitirse después de cumplir la matriz institucional de requisitos y obtener los vistos buenos exigidos.

### 4.4 Gestión Logial

La Gestión Logial es el ámbito de administración propio de cada Taller. Incluye, como mínimo, **Secretaría del Taller, Tesorería del Taller, Hospitalaria del Taller y Docencia/Instrucción**. Estas funciones locales se integran con Gran Secretaría, Gran Tesorería y Gran Hospitalaria, pero no se confunden con ellas ni transfieren automáticamente sus atribuciones.

- Secretaría del Taller: tenidas, asistencia, actas, correspondencia, comunicaciones y tramitación de solicitudes;
- Tesorería del Taller: cuotas, aportes, pagos parciales, comprobantes, libro mayor, conciliación y rendición a Gran Tesorería;
- Hospitalaria del Taller: bolso, ayudas, aportes, reposiciones, transferencias y rendición a Gran Hospitalaria;
- Docencia/Instrucción: planificación por grado, sesiones, asistencia y seguimiento, bajo responsabilidad de los Vigilantes y del Ex Venerable Maestro conforme a sus cargos y a la normativa aplicable;
- ficha del Taller;
- cargos y períodos;
- tenidas por grado/tipo;
- asistencia y excusas;
- actas y extractos de acta;
- docencia/instrucciones;
- historial de movimientos y ceremonias;
- dashboard operativo del Taller;
- repositorio operativo del Taller dentro de los límites definidos.

### 4.5 Gran Tesorería

- estado financiero por hermano y por Taller;
- cuadro de pagos institucional;
- cuotas mensuales;
- derechos asociados a ceremonias;
- evidencias de pago;
- integración automática con elegibilidad de ceremonias;
- reportes y trazabilidad.

El objetivo es que, cuando Gran Tesorería ya posea la información, el sistema valide desde su fuente de datos y evite depender innecesariamente de comprobantes duplicados.

### 4.6 Gran Hospitalaria

- estado de obligaciones/reintegros/reposiciones según reglamentación;
- Fondo de Defunción cuando corresponda;
- cuotas de Hospitalidad aplicables;
- integración automática con elegibilidad de ceremonias;
- trazabilidad por Taller y persona cuando corresponda.

### 4.7 Insinuaciones / Portal de Insinuados

Flujo institucional consolidado desde el Protocolo 2026:

- formulario completo y maestro/a patrocinante;
- presentación en tenida de 1.er grado;
- espera mínima de 7 días antes de revisión inicial;
- aprobación unánime de la instancia correspondiente;
- publicación institucional;
- fotografía con validaciones del protocolo;
- posibilidad de observación/corrección sin duplicar expediente;
- permanencia publicada mínima: **20 días corridos**, parametrizable si la normativa cambia;
- mínimo tres entrevistas, ampliables por decisión del Venerable Maestro, con resumen, resultado y Word/PDF privado;
- Cuestionario Confidencial y autobiografía;
- revisión/votación de 3.er grado;
- balotaje en 1.er grado después de cumplir publicación y antecedentes;
- balotaje, votación y sufragio siempre anónimos: se conserva por separado la asistencia y la nómina de personas habilitadas; exclusivamente para la Gran Asamblea, dicha nómina corresponde al Padrón de la Gran Asamblea. Se conserva únicamente el recuento agregado de balotas blancas/negras, votos positivos/negativos o totales por candidatura; nunca existe vínculo entre persona y voto, conforme a `PMGM-ARCH-006`;
- rechazo con fecha, etapa y causas;
- nueva presentación sólo cuando se cumpla el plazo reglamentario y conste subsanación.

El insinuado no se convierte en miembro activo antes de la iniciación efectivamente registrada.

### 4.8 Ceremonias

Tipos contemplados por los formularios 2026:

- Iniciación;
- Afiliación;
- Aumento de Salario;
- Exaltación;
- Incorporación.

Requisitos comunes configurables:

- validación de Régimen Interior;
- regularidad de Gran Tesorería;
- regularidad de Gran Hospitalaria;
- visto bueno de Gran Maestría cuando corresponda;
- evidencia documental;
- identidad y Taller solicitante;
- estado agregado derivado de los requisitos.

Estados de requisito:

`pending | approved | observed | rejected | not_applicable | exception_approved`

No se autoriza mientras exista requisito obligatorio `pending`, `observed` o `rejected`.

#### Iniciación

Requiere expediente de insinuación habilitado, publicación mínima cumplida, votaciones previas, antecedentes y pagos/obligaciones aplicables.

#### Aumento de Salario y Exaltación

Deben considerar antigüedad, actividad, asistencias, instrucciones/cámaras, planchas exigidas por la fuente normativa y dispensas formales cuando correspondan.

#### Afiliación

- modalidad simple o con activación;
- Taller de origen;
- grado e historial masónico;
- Carta de Retiro Voluntario;
- verificación humana de firma manuscrita del original cuando el protocolo lo exija;
- rechazo anterior/nueva presentación cuando aplique.

#### Incorporación desde otra Obediencia

- expediente separado;
- Obediencia/Taller de origen;
- grado e historial masónico legalizado;
- Carta de Retiro Voluntario;
- Pacto de Paz y Amistad;
- aprobación expresa de Gran Maestría cuando no exista pacto;
- vistos buenos institucionales aplicables.

No se crea membresía activa en el Taller destino antes de la resolución correspondiente.

### 4.9 Biblioteca Virtual

Módulo distinto de Gran Archivero.

Regla aprobada de acceso acumulativo por grado:

- 1.er grado → contenido autorizado de 1.er grado;
- 2.º grado → contenido autorizado de 1.er + 2.º grado;
- 3.er grado → contenido autorizado de 1.er + 2.º + 3.er grado.

El grado efectivo se deriva de Membresía; no es editable por el usuario.

Las **planchas de trabajo** pertenecen a Biblioteca Virtual cuando están autorizadas para publicación y quedan sometidas a grado/permisos. **No pertenecen al Gran Archivero.**

La tarjeta “Mi ficha > Biblioteca Virtual” debe mantener fidelidad a la maqueta aprobada, incluyendo visibilidad y usabilidad móvil.

### 4.10 Gran Archivero / Archivo Histórico Institucional

Módulo distinto de Biblioteca Virtual y separado de CENDOC.

Su función es custodiar y gestionar el histórico documental de la **Gran Logia**, con preservación, cadena de custodia, metadatos, permisos granulares, vigencias y auditoría.

Exclusiones funcionales consolidadas:

- no es repositorio de planchas de trabajo;
- no debe absorber automáticamente documentos propios de Talleres;
- descubrir una ficha y acceder al contenido son permisos distintos;
- acceso por grado, hermano, cargo, órgano/comisión, finalidad y vigencia según autorización;
- expedientes sensibles son restrictivos por defecto.

### 4.11 CENDOC

**Fuera del alcance del Proyecto Centenario.**

No se implementa CENDOC como módulo, dependencia ni sustituto de Biblioteca Virtual o Gran Archivero. Cualquier continuidad o migración propia de CENDOC se gestiona fuera de este alcance.

### 4.12 Docencia

- forma parte de la Gestión Logial de cada Taller;
- es gestionada por los Vigilantes y el Ex Venerable Maestro, con asignaciones configurables conforme a la normativa institucional;
- instrucciones por grado;
- registro de cada instrucción con fecha, tema, grado, responsable y material asociado;
- programación previa de instrucciones y Tenidas, proyectadas automáticamente al calendario;
- estados diferenciados: programada, realizada/cerrada y cancelada;
- Segundo Vigilante para Aprendices, Primer Vigilante para Compañeros y Ex Venerable Maestro para Maestros, salvo regla institucional posterior parametrizada;
- asistencia individual específica a cada instrucción, con presente o ausente en el MVP, separada de la asistencia general a Tenida aunque pueda vincularse a ella;
- registro y corrección de asistencia sólo después de la ejecución de la instrucción o Tenida;
- historial formativo simple por hermano; evaluaciones y rúbricas quedan fuera del MVP;
- planchas asociadas al historial del hermano cuando corresponda;
- publicación en Biblioteca sólo cuando exista autorización y permisos compatibles;
- filtros por grado y Taller/contexto según política.

### 4.13 Calendario y Notificaciones

- una Tenida o instrucción programada se refleja automáticamente sin volver a digitarla;
- calendario personal: reúne los eventos que el usuario puede ver según pertenencia, grado, cargo y permisos;
- calendario del Taller: muestra las actividades programadas del Taller a sus integrantes autorizados;
- calendario de la Orden: vista consolidada para perfiles institucionales habilitados, respetando visibilidad y minimización;
- notificaciones con plantillas, bandeja, cola, idempotencia y auditoría;
- calendario en vistas agenda/mes;
- exportación/sincronización cuando corresponda;
- eventos proyectados desde Ceremonias, Gestión Logial, Reservas, Docencia y Secretaría;
- para eventos protegidos, minimizar exposición de datos y utilizar estados neutros como “Ocupado” cuando corresponda.

## 5. Gestión documental y Ley 21.719

Controles incorporados al diseño y CI:

- clasificación de datos/campos;
- mínimo privilegio y permisos contextuales;
- almacenamiento privado;
- auditoría append-only donde corresponda;
- registro de actividades de tratamiento;
- retención y legal holds;
- derechos de titulares;
- encargados y transferencias internacionales;
- EIPD/impacto cuando corresponda;
- gestión de incidentes;
- gates automáticos de privacidad y clasificación en CI.

El tratamiento de datos sensibles no debe inferirse desde conveniencia técnica; debe responder a finalidad institucional definida y permisos explícitos.

## 6. Fuentes documentales institucionales 2026 incorporadas

La carpeta de Google Drive del proyecto contiene y se utiliza como fuente para modelar procesos, entre otros:

- Formulario de Insinuación 2026;
- Protocolo para la tramitación de insinuaciones, afiliaciones y solicitudes de ceremonias 2026;
- Formulario de Solicitud de Ceremonias 2026;
- Extracto de Acta 2026;
- Formulario Uso Gran Templo 2026;
- Juramento de Afiliación 2026;
- Juramento de Oficiales 2026;
- Modelos de Iniciación, Afiliación, Aumento de Salario y Exaltación 2026;
- Formularios CRF/CRV y cambio CRF/CRV;
- Formulario de Autobiografía 2026;
- Voluntad Testamentaria / Fondo de Defunción 2026;
- Cuadro de Pago Gran Tesorería.

Regla: estos documentos no se copian ciegamente a pantallas; se convierten en datos estructurados, reglas, estados, evidencias y documentos generables, preservando la fuente institucional.

## 7. Estado técnico consolidado al 13-09-2026

### Aprobaciones ya registradas

- candidato visual institucional aprobado;
- baseline visual registrado;
- frontend responsive y fidelidad general validados;
- release candidate `v1.0.0-rc1` definido para UAT;
- paquete instalable pre-UAT y showcase forman parte del flujo de entrega;
- datos de demostración exclusivamente ficticios.

### Estado de rama

`dev` es la rama de integración vigente. `main` continúa reservada para la versión aprobada.

En la consolidación más reciente se incorporó a `dev`, mediante el PR #70, el commit de integración:

`d83d37a22998f2750dce434e10dd728794fdc6f2`

Este corte corresponde a `UI QA v0.56` e integra el circuito operacional de iniciación, aprobaciones institucionales, 20 Talleres ficticios con 480 registros, carga temporal QA de fotografías y antecedentes Word/PDF, reportería de Régimen Interior alineada, cuadros de Gran Tesorería, actas, votación, notificaciones y fichas/traspasos.

### CI / QA

Sobre el mismo SHA de `dev` finalizaron correctamente:

- `PMGM CI` #1069 y #1070;
- `PMGM Showcase Demo` #305;
- `Proyecto Centenario Pre-UAT Installable` #265;
- 119 pruebas frontend, lint y build;
- backend, infraestructura, privacidad Ley 21.719, clasificación de datos, migraciones y release gates.

La promoción a `main` permanece bloqueada hasta completar controles y UAT.

## 8. UAT vigente

La aprobación visual **no equivale** a aprobación funcional completa.

Pendiente obligatorio:

- ejecutar y cerrar UAT funcional/operacional de 20 casos;
- verificar instalación reproducible;
- verificar autenticación/roles;
- verificar flujos críticos de membresía, insinuaciones, ceremonias, Biblioteca y Gran Archivero;
- verificar backups, restore y recovery drill;
- verificar experiencia móvil;
- documentar incidencias y evidencia;
- sólo después promover RC1 a `main`.

El plan histórico `PMGM-UAT-EXECUTION-PLAN-V100-RC1.md` conserva la trazabilidad del candidato congelado anterior `739ba0b3`. No debe utilizarse para atribuir aceptación al nuevo código de `dev`. La preparación vigente del siguiente ciclo está en `docs/qa/PMGM-PREUAT-V056-EXECUTION.md`.

## 9. Instalación definitiva prevista

Objetivo: montar una VM definitiva y continuar actualizando progresivamente la plataforma.

Baseline recomendado del proyecto:

- Ubuntu Server 24.04 LTS;
- Docker Engine + Docker Compose;
- recursos dimensionables según carga piloto y almacenamiento documental;
- PostgreSQL persistente;
- Keycloak;
- API + frontend;
- MinIO/S3 privado;
- ClamAV;
- reverse proxy con TLS;
- DNS/dominio institucional;
- correo SMTP institucional para notificaciones;
- backups automáticos de BD y objetos;
- copia de respaldo fuera de la VM;
- monitoreo/logs;
- credenciales de producción fuera del repositorio.

El instalador/runbook debe poder levantar el sistema sin depender del entorno de desarrollo de Codex o ChatGPT.

## 10. Backlog prioritario único

Orden vigente de trabajo:

1. cerrar CI de `dev` después de la corrección MinIO/migraciones;
2. cerrar paquete Pre-UAT instalable;
3. ejecutar UAT de 20 casos y corregir defectos P0/P1;
4. promover RC1 estable a `main` sólo con gates verdes y aprobación institucional;
5. completar automatización Tesorería/Hospitalaria desde sus fuentes de datos y formularios 2026;
6. terminar flujos documentales 2026 faltantes y generación de documentos oficiales;
7. reforzar dashboards/reportes de Régimen Interior, Tesorería, Hospitalaria y Secretaría;
8. completar Gran Archivero según su alcance real, sin planchas de trabajo ni absorción de documentos de Taller;
9. completar Biblioteca/Docencia y permisos por grado;
10. hardening de producción, observabilidad, operación y recuperación;
11. continuar módulos no críticos sin romper el baseline aprobado.

## 11. Exclusiones y límites que no deben reabrirse sin decisión formal

- CENDOC está fuera del proyecto.
- Biblioteca Virtual y Gran Archivero son dominios distintos.
- Planchas de trabajo no pertenecen al Gran Archivero.
- El traslado entre Talleres no destruye ni mueve físicamente el historial anterior: crea continuidad histórica.
- Calendario no se convierte en fuente maestra de los procesos.
- La aprobación visual no sustituye UAT funcional.
- `main` no recibe una RC con gates o UAT pendientes.
- No se usarán datos personales reales en showcase/demo.

## 12. Regla de continuidad del hilo

Desde este punto, toda conversación futura que diga “continúa”, “sigue con Centenario” o equivalente debe:

1. recuperar este estado maestro y el estado real de `dev`/CI;
2. conservar los acuerdos anteriores salvo cambio explícito del Product Owner;
3. registrar decisiones nuevas de forma trazable;
4. trabajar sobre el backlog prioritario único;
5. evitar crear líneas paralelas, nombres nuevos o arquitecturas alternativas sin una ADR formal;
6. distinguir siempre entre **diseñado**, **implementado**, **probado**, **aprobado en UAT** y **promovido a producción**.

## 13. Regla permanente de triple salida y Definition of Done

Por decisión del Sponsor / Product Owner, desde este punto todo incremento funcional del Proyecto Centenario debe mantener tres salidas sincronizadas del mismo desarrollo y del mismo SHA:

1. **Programación real en la aplicación vigente:** el cambio debe implementarse sobre la arquitectura y módulos existentes de `dev`, con backend/frontend/datos/permisos/auditoría/migraciones/pruebas/documentación según corresponda.
2. **Demo funcional GitHub Pages con datos ficticios:** la demo debe permitir navegar y ejecutar los mismos flujos funcionales, formularios, estados, validaciones y permisos visuales utilizando exclusivamente datos ficticios/sintéticos y adaptadores mock compatibles con los contratos del sistema real. No se acepta una maqueta estática o un frontend paralelo como sustituto de la funcionalidad desarrollada.
3. **Instalable reproducible para QA en `srv01`:** cada corte funcional debe dejar generado o actualizado un paquete instalable trazable desde el mismo SHA, con aplicación, infraestructura, migraciones, scripts/runbook, manifiesto/checksums y configuración segura de ejemplo suficiente para montar el stack operacional de QA.

Un incremento no se considera terminado por el solo hecho de estar fusionado a `dev`, compilar o tener CI verde. La Definition of Done exige código integrado, demo actualizada/publicable y artefacto instalable actualizado. El despliegue en `srv01`, smoke y QA/UAT constituyen la validación operacional posterior. Si no existe acceso al servidor, debe registrarse explícitamente “despliegue QA pendiente” y nunca declararse operacional.

GitHub Pages y el instalable QA son dos salidas del mismo producto, no desarrollos separados. La demo no usa datos personales reales, secretos ni servicios institucionales reales. El instalable QA valida la arquitectura operacional vigente: API, PostgreSQL, OIDC/Keycloak, MinIO/S3, ClamAV, proxy/TLS y demás componentes definidos en el corte.

Flujo permanente:

`Requisito aprobado → feature/* desde dev → programación y pruebas → PR/CI exact-head → merge a dev → publicación Demo GitHub Pages → generación instalable del mismo SHA → despliegue/smoke srv01 → QA/UAT → promoción controlada a main`


## 14. Corte operativo vigente — regla de frescura y siguiente hito

> Esta sección prevalece sobre checkpoints históricos de las secciones 7, 8 y 10 cuando exista discrepancia de estado.

### Regla de frescura obligatoria

El SHA exacto de trabajo **no se toma de un valor fijado en este documento**. Toda sesión, chat, Work, Codex u otra IA debe consultar al inicio:

1. HEAD vivo de `dev`;
2. PRs/CI asociados al corte;
3. Issue #97 para el artifact QA y estado operacional vigente;
4. Línea Base Maestra de Google Drive.

Los SHA y artifact IDs citados en changelogs o secciones históricas son evidencia de un corte anterior, no punteros permanentes.

### Desarrollo integrado

La línea vigente incluye, como mínimo:

- Consejo de Administración auditable;
- Definition of Done de triple salida;
- demo GitHub Pages funcional con datos ficticios;
- instalable QA reproducible para `srv01`;
- kit de regresión QA de 24 controles (QA-001..QA-024);
- deploy post-merge de Pages resuelto;
- Keycloak QA persistido en PostgreSQL;
- backup/restore de PostgreSQL + MinIO;
- deploy/rollback de `srv01` por release;
- publicación en Pages de `downloads/qa-current.json` y del ZIP QA del mismo SHA.

### Demo GitHub Pages

URL oficial:

`https://pablodominguez8375-2025.github.io/Modernizacion-GLMC-Centenario/`

Cada publicación desplegable debe mantener la paridad:

`HEAD dev = SHA visible demo = sourceSha de qa-current.json = BUILD-INFO del ZIP QA`.

### Instalable y despliegue QA

La referencia operacional dinámica es **Issue #97**.

El método preferido está documentado en:

`docs/installation/QA-SRV01-AUTODEPLOY.md`

Flujo:

1. actualizar el clon `/opt/centenario/app` a `origin/dev`;
2. ejecutar `deploy-srv01-from-pages.sh` con el SHA vivo;
3. verificar SHA-256 externo e interno;
4. generar backup previo si existe versión instalada;
5. instalar;
6. ejecutar smoke autenticado;
7. preparar regresión QA;
8. cerrar QA-001..QA-025;
9. corregir P0/P1;
10. recién entonces congelar UAT.

### Siguiente incremento funcional

Issue #97 continúa siendo el gate operacional de despliegue físico/QA. El Sponsor / Product Owner mantiene autorización expresa para continuar desarrollo funcional en paralelo sin atribuir aceptación operacional al código no desplegado.

El flujo reglamentario de insinuaciones ya está integrado por PR #106 y el Cuadro Mensual de Tesorería por PR #112. El incremento funcional activo es **Hospitalaria del Taller + Gran Hospitalaria**, PR #114, reutilizando el módulo existente y el Consejo auditable conforme al Art. 12.13 y matrices vigentes de Drive.

No reutilizar la RC1 histórica ni evidencia de un SHA anterior para atribuir aceptación al código vivo.


## 15. Secretaría integral — estado integrado y reglas de continuidad

El flujo integral de **Secretaría del Taller + Régimen Interior + Gran Secretaría** quedó integrado mediante PR #105. Merge SHA: `88e6fd70493b972467759fddc1d6180eb07927d1`.

Reglas funcionales vigentes:

- **Cuadro del Taller:** Secretaría puede cargar hermanos activos individualmente o por XLSX; la carga histórica admite fechas desconocidas sin inventarlas; RI aprueba, observa o rechaza y sólo la aprobación modifica el Cuadro oficial.
- **Identidad histórica:** RUT y número institucional identifican transversalmente al hermano; el grado actual puede quedar validado aunque falten fechas exactas de hitos.
- **Tenidas:** estados Programada, Realizada y Cancelada; modalidad Presencial o Virtual.
- **Plancha de trabajo del hermano:** opcional, PDF/DOCX, asociada al hermano autor; puede cargarse antes o después de la Tenida; no existe para iniciación, aumento de salario ni exaltación.
- **Extracto de Acta:** PDF remitible a Gran Secretaría únicamente después de que la Tenida esté Realizada.
- **Acta completa:** PDF/DOCX opcional y privada del Taller.
- **Reuniones y Consejos:** privados del Taller; no se remiten a Gran Secretaría.
- **Gran Secretaría:** accede sólo a datos básicos de Tenidas remitidas y al Extracto PDF; no accede a plancha del hermano, acta completa, asistencia, votaciones, enlace virtual, Reuniones ni Consejos.
- **Plancha de Gran Secretaría:** documento formal separado de Decreto. Puede ser comunicado formal (`formal_communication`) o autorización formal de ceremonia (`ceremony_authorization`). La Plancha de Autorización de Ceremonia no constituye Decreto.
- **Gestión documental:** reutiliza MinIO/S3, versionado, integridad/hash, ClamAV y permisos del Taller.
- **No regresión:** Tenidas, Consejo y Gestión Documental existentes se reutilizan; no se duplican entidades ni repositorios.

Fuentes técnicas canónicas del incremento:

- `docs/PMGM-ARCH-009-secretaria-flujo-integral.md`
- `changelog/2026-09-18-secretaria-flujo-integral-v1.md`
- `changelog/2026-09-18-secretaria-flujo-integral.md`
- PR #105.

La Línea Base Maestra de Google Drive contiene el mismo acuerdo en su sección **32. Secretaría integral — Cuadro del Taller, Tenidas y Gran Secretaría**.

> Nota de frescura: este apartado describe reglas integradas. El SHA operativo vigente debe obtenerse siempre del HEAD vivo de `dev`; los SHA históricos citados aquí no son punteros de trabajo.


## 16. Regla funcional aprobada — cierre documental de Tenidas

Por decisión del Sponsor / Product Owner se fija para continuidad la siguiente regla:

- el flujo funcional objetivo de una Tenida es **Programada → Realizada → Cerrada**;
- **Realizada** significa que la Tenida se efectuó, pero todavía puede estar completando documentación;
- **Cerrada** significa cierre documental definitivo.

### Tenida regular / no ceremonial

Para cerrar una Tenida regular, el único documento obligatorio es el **Extracto de Acta en PDF**.

La Plancha de trabajo del hermano continúa siendo opcional. El Acta completa continúa siendo opcional y privada del Taller.

### Tenida ceremonial

Para cerrar una Tenida de **Iniciación, Aumento de Salario o Exaltación** son obligatorios:

1. **Extracto de Acta en PDF**; y
2. **Plancha de Autorización de Ceremonia emitida por Gran Secretaría**, vinculada/adjunta a esa misma Tenida.

La Plancha de Autorización no es una Plancha de trabajo ni un Decreto. Debe corresponder al Taller y a la ceremonia autorizada y conservar la trazabilidad con la solicitud y las aprobaciones previas.

El sistema deberá impedir el cierre cuando falte cualquiera de los documentos exigidos.

Trazabilidad objetivo de ceremonia:

`solicitud → aprobaciones → Plancha de Autorización → Tenida Realizada → Extracto de Acta → Tenida Cerrada`

**Estado de implementación:** integrado en `dev` mediante PR #110, merge funcional `3833418b8875bd97607557bec07006c924aa56d4`. El backend separa Realizada/Cerrada, bloquea cierres incompletos, vincula la Plancha oficial de Gran Secretaría por referencia y audita el cierre. La migración normaliza los antiguos `closed` a `held` preservando la fecha en `HeldAtUtc`. El frontend y el mock de Pages muestran los requisitos documentales y aplican el mismo flujo. El kit QA incorpora QA-022 y QA-023, pasando a 23 controles. Los gates pre-merge y PMGM CI/Showcase/QA Installable/Pre-UAT post-merge quedaron en `success`. Pages publicó el mismo merge SHA y el ZIP QA público `Proyecto-Centenario-QA-srv01-3833418b8875.zip` con SHA-256 `5d115390bc531cde3c485a2f429f8b099e10d9a487b8086f97315cde66783d50`. El despliegue físico srv01 y la regresión 23/23 siguen pendientes en Issue #97.



## 17. Incremento integrado — Cuadro Mensual de Tesorería y segregación de funciones

El PR #112 `feat(tesoreria): segregar Cuadro Mensual Taller y Gran Tesorería` continúa la automatización financiera desde las fuentes institucionales 2026, reutilizando el dominio Treasury ya existente.

Fuentes verificadas:

- Constitución/Reglamento, art. 12.12: el Tesorero es guardián/depositario del tesoro del Taller e integra las cotizaciones del Cuadro completo en Gran Tesorería dentro de los primeros diez días de cada mes;
- `CUADRO PAGO GRAN TESORERÍA.xlsx`: Cuadro completo, valor de cuota, rebajas respaldadas, transferencias/depósitos y Diferencia;
- Matriz Funcional Normativa y Matriz Perfiles/Vistas/Firmas: Tesorero responsable financiero del Cuadro Mensual.

Reglas del incremento:

- Tesorero del Taller prepara/genera el Cuadro de su propia organización;
- transferencias y depósitos se registran antes del envío;
- el envío se bloquea mientras `DifferenceAmount != 0` o existan identidades pendientes;
- una vez enviado, el Taller no puede agregar pagos silenciosamente;
- Gran Tesorería puede listar/revisar los Cuadros enviados y conserva la conciliación institucional;
- sólo la conciliación institucional genera/actualiza `FinancialRegularitySnapshot`;
- Ceremonias continúa consumiendo la regularidad derivada, sin duplicar comprobantes;
- la demo distingue perfil Tesorero del Taller de Gran Tesorero;
- QA-024 protege la segregación y eleva la matriz srv01 a 24 controles.

Estado integrado:

- PR #112 fusionado a `dev`;
- merge SHA funcional: `f2679b7cccd652d7cbb9fcd7688eee4d0c3a4bc3`;
- PMGM CI post-merge: `success`;
- Showcase/Pages post-merge: `success`;
- QA srv01 Installable: `success`;
- Pre-UAT Installable: `success`;
- ZIP QA público: `Proyecto-Centenario-QA-srv01-f2679b7cccd6.zip`;
- SHA-256 ZIP público: `cae2bae623554ec0b42daedc78dda3703dd1042a63d47b059d480485b45ba159`;
- artifact QA Actions ID `10575826365`, digest `sha256:3447dbabb50194cd2a0da38c24d66e5c08028c4f296653d6f9db187d5d1ed640`;
- Pages artifact ID `10575473010`, digest `sha256:a7c152f4674fc466f9fab80e7ccd6f79f3a0472d1189ec44cc714d06743f3b4d`;
- kit de regresión vigente: **QA-001..QA-024**, total 24 controles;
- Issue #97 y Línea Base Maestra de Drive actualizados al corte funcional.

El despliegue físico en `srv01`, smoke real, regresión 24/24 y UAT continúan pendientes y no se declaran ejecutados desde este chat.

Siguiente bloque funcional: **Hospitalaria del Taller + Gran Hospitalaria**, respetando independencia del Tronco de Beneficencia respecto de Tesorería, Art. 12.13 y fuentes documentales vigentes de Drive.


## 18. Incremento integrado — Hospitalaria integral Taller + Gran Hospitalaria

PR #114 `feat(hospitalaria): flujo integral Taller y Gran Hospitalaria`.

Fuentes verificadas:

- Constitución y Reglamento General, art. 12.13;
- Matriz Funcional Normativa de Cargos de Taller;
- Matriz Perfiles/Vistas/Firmas Proyecto Centenario;
- Línea Base Maestra vigente.

Reglas implementadas en la rama:

- el Tronco de Beneficencia permanece independiente de Tesorería;
- Hospitalario registra aportes, movimientos y socorros de su Taller;
- todo egreso requiere respaldo y nace pendiente de autorización;
- Venerable Maestro puede inspeccionar y aprobar sin editar el libro del Hospitalario;
- el Consejo puede autorizar socorros sólo mediante acuerdo real `benevolence_aid_proposal` aprobado y por monto coincidente;
- Secretaría del Taller no administra Hospitalaria;
- Gran Hospitalaria no tiene acceso al detalle local de beneficiarios/ayudas;
- la rendición mensual exige revisión Hospitalaria del Consejo;
- la proyección superior contiene sólo agregados, reposiciones, comprobante y referencias institucionales;
- Gran Hospitalaria observa o concilia;
- la conciliación genera `HospitalariaRegularitySnapshot`, reutilizado por Ceremonias;
- el endpoint manual histórico de regularidad se conserva para compatibilidad/excepción;
- QA-025 eleva la regresión a 25 controles.

Frontera de privacidad:

- local reservado: referencia interna, destino resumido, respaldo y observación minimizada;
- Gran Hospitalaria: no recibe `memberReference`, destino, observación ni detalle de beneficiario;
- no se registran diagnósticos médicos detallados como parte de este incremento.

Estado integrado:

- PR #114 fusionado a `dev`;
- merge funcional: `44b6cc90a56e508c8c45e85d040e928738e1b5d8`;
- PMGM CI post-merge: `success`;
- Showcase/Pages post-merge: `success`;
- QA srv01 Installable: `success`;
- Pre-UAT Installable: `success`;
- ZIP QA público: `Proyecto-Centenario-QA-srv01-44b6cc90a56e.zip`;
- SHA-256 ZIP público: `c5474a135c879e7df99768bc19130f7774e0583b2e8f06560e99f11bf2d2a6e6`;
- artifact QA Actions ID `10576091439`, digest `sha256:33556345f71ccbfcfdf87eea7acc646db0423848ca4d87ec53cbcb6819fc64d7`;
- Pages artifact ID `10576321235`, digest `sha256:c44b93d565c8cfba3557d3544e1191473961e485ca75d362d3848f74203231dd`;
- Pre-UAT artifact ID `10576206258`, digest `sha256:747436181f673c14538ca8171cc5085443ad0fe8e49742647c35199d26a7b9d6`;
- kit de regresión vigente: **QA-001..QA-025**, total 25 controles;
- Issue #97 y Línea Base Maestra de Drive actualizados al corte funcional.

El despliegue físico en `srv01`, smoke real, regresión 25/25 y UAT continúan pendientes y no se declaran ejecutados desde este chat.

El siguiente incremento funcional debe seleccionarse sólo después de reconsultar backlog vigente, documentos oficiales de Drive y HEAD vivo de `dev`; no se fija por conversaciones antiguas.

## 20. Incremento activo — navegación operativa de Secretaría por cargo

El 22-09-2026 se inicia `feature/secretariat-role-navigation` desde `dev` `822fd25b88caafdf5a01d89c27c53b6cd000f183`.

Alcance:

- menú lateral único **Secretaría** para Secretaría del Taller;
- menú lateral único **Gran Secretaría** para Gran Secretaría;
- navegación interna a las tareas existentes de cada cargo;
- conservación del circuito aprobado de insinuaciones, ceremonias, Tenidas, extractos, correspondencia y pendientes;
- sin ampliación de permisos ni mezcla con Tesorería, Hospitalaria o Docencia;
- Planchas, Decretos y demás documentos oficiales se describen y se cargan en PDF después de su firma física; el sistema no los genera ni firma.

Referencia: `docs/PMGM-ARCH-013-secretaria-navegacion-por-cargo.md`. Prueba: QA-030 / UI QA v0.58. Validación local inicial: 153 pruebas frontend y build productivo aprobados. El incremento aún requiere PR, CI exact-head, Demo y paquete instalable del mismo SHA.

## 21. Corrección de segregación — Tesorero del Taller y Secretaría

La capacidad `canManageLodgeTreasury` habilita únicamente el espacio financiero del Taller. No habilita Gestión Logial, Secretaría, Tenidas, asistencia, actas, correspondencia, pendientes, retiros, expedientes de insinuación, Circuito de Iniciación, Cuadro del Taller, Ficha del Taller ni Gestor Documental general.

El Tesorero conserva las vistas transversales mínimas del usuario autenticado y el menú **Tesorería**, con Resumen, Cuotas y Cobranzas, Ingresos y Egresos, Cuadro mensual, Configuraciones y Reportes. Los egresos pendientes no reducen la caja hasta la autorización del Venerable Maestro; los pagos de cuotas se contabilizan desde su comprobante para evitar duplicar ingresos. El backend ya separa `CanManageLodgeTreasury` de `CanManageLodgeOperations`, `CanReadLodgeSecretariat`, `CanManageLodgeSecretariat` y `CanManageDocuments`; QA-031 exige la misma separación en frontend y Demo.

## 19. Incremento activo — Tesorería operacional del Taller

El 21-09-2026 se inició `feature/treasury-completion-20260921` desde el HEAD vivo de `dev` `5704400c6fdd0b787dcb4ec17e36be9e69f4484a`, manteniendo sin cambios el candidato aceptado de Secretaría/Gran Secretaría y la QA física de `srv01` diferida.

Alcance del primer corte:

- menú operativo único **Tesorería**, separado de Gestión Logial y de **Gran Tesorería**;
- consulta de cargos individuales del período, saldo y cartola resumida;
- registro de pagos parciales o totales con medio, referencia y comprobante correlativo;
- registro de egresos con descripción y referencia del PDF de respaldo;
- egreso siempre pendiente hasta autorización del Venerable Maestro;
- Venerable puede consultar y autorizar, pero no editar la operación de Tesorería;
- Gran Tesorería deja de tener permiso para administrar la Tesorería local y conserva revisión/conciliación del Cuadro mensual;
- demo Pages con datos exclusivamente ficticios y contratos equivalentes al backend.

Validación local: 149 pruebas frontend aprobadas y build de producción exitoso. El backend deberá compilarse y probarse en PMGM CI porque el entorno local de esta intervención no dispone del SDK .NET. Este corte todavía no está integrado en `dev`, publicado en Pages ni empaquetado para QA: requiere commit, PR draft, CI exact-head y gates de publicación.

---

**Este documento es la referencia canónica de continuidad funcional/técnica del Proyecto Centenario.**

## 22. Derechos ceremoniales por expediente — integrado en `dev`

El 24-09-2026 se inicia `feature/ceremony-rights-ledger` desde `dev@d7b931b323c191733a09f392c74759f7994e844b`, atendiendo la continuación priorizada en Drive: enlazar el pago/conciliación de derechos ceremoniales con cada expediente y su elegibilidad. `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` permanece intacta.

El alcance registra abonos parciales o totales en un libro ligado a `CeremonyRequest`; fija monto y moneda desde el Decreto N.º 1.759; emite comprobante y registra actor/auditoría; aplica idempotencia; presenta monto pagado y saldo en una vista financiera mínima de Gran Tesorería y en la evaluación del expediente; y bloquea la autorización mientras haya saldo. Sólo Gran Tesorería registra este derecho institucional; el Tesorero local no obtiene acceso a la bandeja de ceremonias de la Orden. El mock de Pages usa exclusivamente datos ficticios. QA-039 / `docs/qa/PMGM-QA-V070-DERECHOS-CEREMONIALES.md` define aceptación física.

El incremento quedó incorporado en `dev` por el commit `8522b0dfd3e9db6eb964f6fdce5e8479c2a3525c`. El HEAD vivo revisado es `42a415ea9dbd235bde58454a5789eb352f952b06`; `main` permanece en `6dfb9546a4873baff15955cf86abfd7d47e3d111`. La integración preserva los pagos parciales, libro asociado a `CeremonyRequest`, montos CLP del Decreto N.º 1.759, comprobante, actor/auditoría, idempotencia, bloqueo de autorización con saldo y separación de Gran Tesorería frente a Tesorería del Taller. QA-039 queda como aceptación física pendiente.

Gates exact-head del `dev` vivo: PMGM CI #1519, Showcase/Pages #776, QA Installable #414 y Pre-UAT #348, todos SUCCESS. El Showcase publicado usa datos ficticios y sus capturas incluyen Gran Tesorería en 390×844, 768×1024 y 1440×900; la vista móvil muestra el acceso a Derechos ceremoniales sin desbordamiento horizontal global. Pages artifact #10829655132 (`sha256:2290457be3647fe5ad229f1845aa95683874ea07d5b4fa91c1e0fa8fbf21919c`); evidencia responsive #10828807432 (`sha256:9883852182184238ea3068c992b9f735bb833336a81d4f19b31bd8c3ece94158`). QA artifact #10829506011 (`sha256:15177174ec8090a78cb3a83401e371574444a22e99d51ac1dc0f3a9c6397a99a`) fue descargado y su `BUILD-INFO.txt` confirma `SOURCE_SHA=42a415ea9dbd235bde58454a5789eb352f952b06`; el manifiesto debe verificarse al instalarlo.

La integración y publicación no cierran Issue #97: despliegue físico en `srv01`, verificación del manifiesto, smoke autenticado, regresión QA-001..QA-040 y UAT institucional siguen pendientes/diferidos. No promover a `main` ni declarar aceptación operacional hasta completar esos pasos.

## 23. Corte de continuidad y seguimiento — 25-09-2026

Corte vivo revisado: `dev@7aba5c9f43df49d2d6d47bf2f522913dfa8863d3`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` permanece intacta.

### Incrementos integrados
- **PR #162 — cargos y abreviaciones:** sincronizados en la Línea Base Maestra de Google Drive y la documentación de perfiles. Cargos acordados:
  - Dignidades: Venerable Maestra/Maestro — `V:. M:.`; Primer Vigilante — `P:. V:.`; Segundo Vigilante — `S:. V:.`.
  - Oficiales mayores: Oradora/Orador — `Orad:.` o `Or:.`; Secretaria/Secretario — `Sec:.` o `Secr:.`; Tesorera/Tesorero — `Tes:.`; Hospitalaria/Hospitalario — `Hosp:.`.
  - Oficiales menores: Maestra/Maestro de Ceremonias — `M:. de C:.`; Maestra/Maestro de Armonía — `M:. de Arm:.` o `M:. A:.`; Guarda Templo Interno — `G:. T:. I:.`; Guarda Templo Externo — `G:. T:. E:.`.
- **PR #163 — alta de postulante desde Secretaría:** integrada en `dev`. En Secretaría → Insinuados se abre expediente de iniciación privado en borrador, limitado a Talleres autorizados. La ficha oficial existente se completa dentro del mismo expediente; no se publica antes de la revisión de Gran Secretaría. El alta evita duplicar expedientes activos y aplica la espera de un año ante rechazos reglamentarios de tercer grado/balotaje.

### Validación exacta del SHA integrado
PR #163 se integró por squash como `7aba5c9f43df49d2d6d47bf2f522913dfa8863d3`. Sobre ese mismo SHA terminaron SUCCESS:
- PMGM CI #1541;
- Showcase/Pages #805, incluido despliegue de Pages;
- QA Installable #443;
- Pre-UAT Installable #355.

Estos resultados confirman compilación, pruebas automatizadas, generación/publicación del showcase y paquetes; **no equivalen a instalación ni aceptación física en srv01**. PR #164 dejó `dev@bdcfa6efa12dd7ab6cf167302506121082a40dcb`; PR #165 avanzó el handoff documental a `dev@3f13e3c58c6a609cdfc075cd48b0ea4fc7bcd1ae`. Sobre este último HEAD, el comentario más reciente de Issue #97 registra CI #1545, Showcase/Pages #811, QA Installable #449 y Pre-UAT #357 como SUCCESS. El paquete físico, smoke, regresión institucional y UAT siguen pendientes; los gates automáticos no sustituyen esas verificaciones.

### Seguimiento bloqueante
Issue #97 continúa abierto. Pendiente: desplegar el SHA exacto en `srv01`, verificar checksum/manifiesto, ejecutar smoke autenticado, regresión institucional y UAT. Mantener `main` sin cambios y no declarar QA/UAT cerradas hasta registrar evidencia de esos pasos. La prioridad QA puede exceptuarse sólo con autorización expresa del Product Owner para un alcance funcional concreto, como ocurrió con el alcance acotado de PR #163.

Fuente de seguimiento y siguiente acción: `docs/PMGM-NEXT-001-siguiente-corte-tecnico.md` e Issue #97.


## Decisión vigente del Sponsor — 25-09-2026

Por instrucción del Sponsor / Product Owner, `srv01` queda pendiente y no se montará hasta nuevo aviso. Mientras esta pausa esté vigente, no iniciar instalación, despliegue, smoke autenticado, regresión física ni UAT. Issue #97 permanece abierto; la pausa no equivale a aceptación QA/UAT ni autoriza promoción a `main`.

Al reanudarse el trabajo, tomar el HEAD vivo de `dev` y verificar la paridad entre Pages, `qa-current.json`, `BUILD-INFO`, checksum y `MANIFEST` antes de planificar el despliegue. No abrir otro incremento funcional mientras Issue #97 siga bloqueante, salvo autorización expresa del Product Owner con alcance concreto.


## Mejora autorizada — Reportes contables de Tesorería del Taller — 25-09-2026

Desde el HEAD vivo `dev@12b87c2e56ee99d7f96fdfd491b85b7dff67ea17`, el Product Owner autorizó mejorar control y auditoría contable sobre el módulo de Tesorería del Taller existente. El alcance mantiene caja y Cuadro Mensual institucional separados, evita duplicar pagos de cuota, excluye egresos pendientes del saldo calculado y no cambia permisos ni reglas de autorización.

La implementación se registra en el PR #167 hacia `dev`: añade al detalle y CSV el ID de origen y trazabilidad de registro/aprobación (sujeto y UTC), una lectura directa del estado de cuadratura/pendientes y protección CSV ante inyección de fórmulas. El PR conserva los checks exact-head y el estado de revisión vigentes. La aceptación física de srv01/UAT sigue diferida por instrucción del Sponsor; `main` permanece estable.


### Corte integrado PR #168 — continuidad de auditoría

PR #168 se integró por squash en `dev` como `85fc5a5816910ae9c477a0aecc1121aca21429b8`; actualiza BASE, NEXT y QA-V067 con la integración del PR #167 y evidencia verificable de su artefacto. Sus checks exact-head terminaron SUCCESS; Pages post-merge / `qa-current.json` permanecen por confirmar. `srv01` continúa pausado y Issue #97 sigue abierto.

### Corte integrado PR #169 — conciliación de caja/banco

Tras revisar el “Sistema Logial de Ejemplo - solo como referencia”, PR #169 incorporó al reporte del Taller el guardado inmutable de cada arqueo, su diferencia reproducible, hora UTC, responsable y referencia documental opcional. El cálculo se hace desde los libros bajo snapshot transaccional PostgreSQL RepeatableRead y separa egresos pendientes. El semáforo/conciliación mensual de aportes no se duplica porque ya pertenecen al Cuadro institucional de Gran Tesorería. Se descartó la proyección de caja de la referencia porque supone cobranza íntegra y no modela de forma fiable apertura y obligaciones. No cambian permisos, aprobaciones, cuotas ni monedas.

PR #169 se integró por squash en `dev` como `2db812f37c2080d166b74692f0118f566879138c`, con base `85fc5a5816910ae9c477a0aecc1121aca21429b8`. La conciliación guarda importes calculados por el servidor, cantidad de movimientos, saldo contado, diferencia, referencia/nota, sujeto y UTC; los nuevos conteos conservan las evidencias anteriores. El historial por rango muestra hasta 50 registros y QA-041 documenta las pruebas físicas pendientes. Post-merge: PMGM CI #1559 (run 36205450888), Showcase/Pages #829 (run 36205450889), QA Installable #467 (run 36205450901) y Pre-UAT #361 (run 36205450882) SUCCESS sobre el SHA integrado. BUILD-INFO/SOURCE_SHA coincide; el artefacto QA Actions tiene digest `sha256:673d107bdb5de4cafcc265437177f22074d4c490ffe9fe5148a15dff8dc1c1cb` y MANIFEST válido. `qa-current.json` de Pages registra el mismo SHA y el ZIP servido con SHA-256 `0a8989a5aaac3bf8fc2a5ecb13dc2ca16a9b9127b30de8eccfc1774323a942be`; su BUILD-INFO y MANIFEST también validan. Los ZIP Pages y Actions se generaron por separado y tienen hashes distintos, pero ambos corresponden al mismo SOURCE_SHA. `main` sigue intacta; no se declara QA/UAT aceptada ni se interviene `srv01`.

## 24. Identidad visual institucional — actualización 25-09-2026

El Product Owner autorizó aplicar a la interfaz la *Guía de uso del logotipo de la GLMCh* y la plantilla de papelería distribuidas por Publicaciones el 18-09-2026. Para estructura/composición siguen vigentes los mockups; para el uso institucional de logo, colores y tipografías prevalecen la guía y la plantilla oficiales.

- Azul oficial del mandil/banda y color principal: `#06148E`.
- Azul complementario: `#004AD4`; azul claro: `#B4D0F4`.
- Dorados de identidad: `#F3C609` y `#FBAE17`, usados como acento/selección con texto e iconos azul oscuro para mantener contraste.
- Cambria es la familia editorial institucional de la plantilla (12 pt en documentos); la interfaz adopta Cambria con alternativas locales compatibles. Arial Narrow y rojo `#C42E00` corresponden al nombre dentro del logotipo oficial; no se debe recomponer ese logotipo con texto ni alterar su archivo, proporción, colores o espacio de protección.
- Textos alineados a la izquierda, sin justificar. Verde, rojo y otros tonos quedan para estados semánticos, no como paleta de marca.

La implementación sustituye la antigua paleta `#102c54/#173b6e/#b48a37` y las fuentes Aptos/Inter por tokens institucionales en el tema global, los estilos de módulos y controles de regresión. Se mantiene la composición aprobada y el logotipo SVG oficial SHA-256 `d8e4660f95ffbdccb8c62fdc39eb8acd8f1aa5f27e8c17845c4bda64853d24bb`. Este cambio se desarrolla en `feature/institutional-brand-system-20260926`; Pages y el paquete instalable se actualizarán desde el mismo SHA integrado. `srv01` sigue pausado y `main` no se modifica.


### Aclaración de contraste — iconografía sobre azul — 26-09-2026

En las superficies institucionales sólidas azul marino o azul corporativo, los símbolos e iconos insertos se muestran en dorado `#F3C609` (o dorado fuerte `#FBAE17` cuando corresponda), para conservar contraste y concordancia con la identidad visual. Esta regla corrige las tarjetas de estado del portal de miembros: los mosaicos permanecen azules y los glifos de tesorería/hospitalaria pasan a dorado. Los acentos dorados con texto sobre fondo dorado conservan texto azul marino por legibilidad; los colores semánticos de estado no cambian.


### Corte integrado PR #172 — iconografía dorada en superficies azules

PR #172 corrigió el contraste de los mosaicos de estado del portal de miembros: Tesorería y Hospitalaria mantienen sus fondos azules y sus símbolos insertos quedan dorados. La regla se extiende a iconos de llamados sobre el mismo fondo azul, sin afectar cifras de calendario, estados semánticos ni texto azul marino sobre botones dorados. La norma visual se añadió a PMGM-UI-001 y cuenta con una prueba de regresión.

Integrado en `dev@9931df6c8b2199f0c2b17edf1d31f6fa2f762886`. Checks exact-head SUCCESS: PMGM CI #1573, Showcase/Pages #846, QA Installable #484 y Pre-UAT #364. Pages y QA-current corresponden al mismo SOURCE_SHA; los paquetes BUILD-INFO/MANIFEST validaron 754/754 entradas. Captura responsiva `mi-ficha-1440x900.png` confirma el signo monetario dorado en el mosaico azul.

`main@6dfb9546a4873baff15955cf86abfd7d47e3d111` sigue sin cambios. `srv01` permanece pausado: no se ejecutó instalación, smoke autenticado en servidor, regresión institucional ni UAT. QA/UAT no se consideran aceptadas.

## Alcance autorizado — Resumen del Taller y acceso de consulta delegado — 27-09-2026

La decisión posterior del Sponsor reemplaza la alternativa «Libro de Oro» por **Resumen del Taller**. Se reutiliza la proyección existente de Ficha de Taller; no se crea una portada o fuente de datos paralela. La vista de consulta corresponde a los ocho cargos del Consejo de Administración establecidos en el Art. 10.1 de la Constitución y Reglamento, cada uno en el ámbito de su Taller.

El Venerable Maestro puede delegar y revocar el acceso de sólo lectura a un hermano Maestro con membresía activa en el mismo Taller. El sistema registra fundamento, actor y fecha; verifica en cada lectura que la membresía siga activa y el grado efectivo siga siendo Maestro; y conserva el historial tras una revocación, baja o cambio de grado. La delegación no incorpora al Consejo ni habilita Tesorería, Hospitalaria, Secretaría, edición, firma o autorización. Sólo el Venerable del Taller administra la delegación; administradores técnicos no la sustituyen. Esta atribución manual es una regla de producto aprobada, no una cita de la Constitución.

PR #183 quedó integrada por squash en `dev@f625a0c1c7e7d4010051b5fe2ed0d7fa26a2809b`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` permanece intacta. El menú «Resumen del Taller» reutiliza Ficha de Taller; el Consejo tiene consulta en su Taller y el Venerable puede delegar/revocar lectura a un Maestro activo de ese mismo Taller, con fundamento, auditoría y verificación continua de elegibilidad. La delegación no otorga pertenencia al Consejo ni permisos en otros módulos.

Gates post-merge exact-head de `f625a0c`: PMGM CI #1598 (run 36283920282), Showcase/Pages #882 (run 36283920245), QA Installable #520 (run 36283920204) y Pre-UAT #374 (run 36283920260), todos SUCCESS. Showcase completó build, evidencia responsive y Deploy testing showcase. Pages publicó `qa-current.json` con `sourceSha=f625a0c1c7e7d4010051b5fe2ed0d7fa26a2809b`, archivo `Proyecto-Centenario-QA-srv01-f625a0c1c7e7.zip` y checksum `sha256:2b0278074b0d36046c74eb7a0437b2325e3154635fab2dd3c160e235cf0044bf`; BUILD-INFO en Pages y QA confirma el mismo SOURCE_SHA. MANIFEST validó 762/762 entradas en ambos paquetes.

Artifact Pages Actions #10919578545, digest `sha256:25e4e9e3af1ecbe4f21b91d6789c0373f0731097d93ee0cecc5dea3070794f85`. Artifact QA Actions #10919279685, digest `sha256:784c82463fa9d299b69f58fc8efe0b045b58afe00e498bdb55dc01c155229f2b`. Artifact Pre-UAT #10920025972, digest `sha256:a342808632d9434ec951335111d7b7ff88a389ba346831a040b9e11e8bbb0790`. Son artefactos automatizados y evidencias de publicación; no equivalen a instalación física, aceptación QA ni UAT.

`srv01` continúa en pausa: no se ejecutó instalación, despliegue manual, smoke autenticado en el servidor ni regresión física/UAT. Issue #97 sigue abierto como seguimiento operacional.


## Handoff post-merge — 27-09-2026

La cuenta propietaria fusionó PR #187, #189 y #192. HEAD verificado: `dev@316db1bf65507a0af25f8f9a391bda2064818e00`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111`, intacta. PMGM CI #1618 / run 36346169507 falló dos veces en “First implementation authenticated smoke” al descargar `public.ecr.aws/aws-cli/aws-cli:2.32.25`, HTTP 429 “Data limit exceeded”. Revisión del job: backend/tests, frontend, piloto y configuración de infraestructura SUCCESS. Showcase #908 SUCCESS; QA Installable #546 y Pre-UAT #380 SUCCESS como artefactos únicamente. No hay despliegue Pages confirmado en esta consulta, no hubo instalación ni UAT; `srv01` permanece pausado (Issue #97). Issue #188/#191 abiertos.

Se abre PR de corrección para usar la imagen oficial AWS CLI desde Docker Hub manteniendo la versión fijada, y para aclarar que una autorización del Product Owner ya dada no requiere un segundo aprobador de proyecto. Pendiente verificar CI exact-head; no fusionar con gates fallidos. Consultar protección real de GitHub en cada merge; no inventar revisión externa. `main` y `srv01` permanecen fuera de alcance.


## CIERRE POST-MERGE — PR #193 — 27-09-2026

PR #193 se fusionó por squash: `435a0a6870a7db645d98256a7b8fbdac411d307d`. HEAD vigente verificado: `dev@435a0a6870a7db645d98256a7b8fbdac411d307d`; `main@6dfb9546a4873baff15955cf86abfd7d47e3d111` sin cambio. PMGM CI #1620 SUCCESS, incluido backend/tests, frontend, “First implementation authenticated smoke”, piloto HTTPS/OIDC/recovery e infraestructura. Showcase #911 SUCCESS con artifact Pages y Deploy showcase SUCCESS. QA Installable #549 y Pre-UAT #381 SUCCESS como artefactos. No hubo instalación/UAT; `srv01` permanece pausado (Issue #97). Issues #188/#191 siguen abiertos para sus pendientes.

PR #193 reemplazó en CI `public.ecr.aws/aws-cli/aws-cli:2.32.25` por la imagen oficial `amazon/aws-cli:2.32.25`; el smoke exact-head y post-merge pasó. Formalizó que no se exige aprobación de tercero para PR a `dev` cuando el Product Owner ya autorizó el alcance e indicó integrarlo si está listo. No pedir confirmación redundante; validar gates exact-head y bloqueos técnicos reales de GitHub. Checks verdes por sí solos no dan autorización. `main` y srv01 conservan decisiones separadas.
