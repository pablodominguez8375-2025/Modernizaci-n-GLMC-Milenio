# QA525 corte v2 - plantillas de texto de autorizacion por gate (D2b, BORRADOR; NO son autorizaciones)

Un texto canonico real se genera SOLO cuando existan los hashes reales (plan, extra, driver, GO, nonce, ventana de epoch) y
tras el cotejo de ChatGPT. Formato: archivo `docs/qa/QA525-<GATE>-AUTORIZACION.txt`, ASCII, un solo parrafo, sin salto final,
sin acentos, sin comillas inversas; se presenta en bloque de 4 comillas inversas; el Sponsor lo pega o adjunta; Claude verifica
byte a byte (cmp + sha256) y lo registra en #525/#1095 ANTES de ejecutar. Sigue el esquema de QA525-G6-REVIEW-AUTORIZACION.txt:
alcance de efectos (solo lectura / escrituras exclusivas), pasos numerados de a un comando, ventana de epochs del reloj de glmdch,
hash de este texto como --authorization-sha256, salida esperada, sudo -k al final, STOP sin reintento, y lista de exclusiones.

Campos comunes de TODA plantilla: `<GATE>`, `<EFECTO: SOLO LECTURA | escrituras exclusivas listadas>`, `<GO: id corto, nonce,
op_sha256, driver sha256, namespace>`, `<VENTANA epochs y hora Chile>`, `<COMANDO UNICO exacto>`, `<SALIDA ESPERADA exacta>`,
`<EXCLUSIONES>`, `<HASH_DE_ESTE_TEXTO>`.

| Gate | Efecto declarado | Comando unico (forma) | Salida esperada | Exclusiones clave |
|---|---|---|---|---|
| P3-a reloj | solo `date -u +%s` | `date -u +%s` | epoch entero | nada mas |
| P3-b G6 (x3: backup, restore, review) | escrituras G6 exclusivas | `--g6 <cmd> ...` (driver G6 instalado) | PASS del propio G6 | produccion, corte, migrator |
| P3-c captura RO | un archivo O_EXCL de registro | script de captura pinado | `CAPTURE_PASS <sha256 del registro>` | red, docker compose, escritura en /opt /srv |
| P3-d instalacion | escribe solo los archivos pinados listados (root 0600, O_EXCL) | instalador pinado | `INSTALLED=<n>` | sobrescribir, borrar |
| P3-e driver upgrade | un archivo nuevo versionado | instalador DRIVER-INSTALL pinado | hash del driver v2 == pin | tocar 0ff26bf6 |
| P3-f Keycloak | lifespan 300->7200 s con respaldo y readback | comando propio | readback 7200 | usuarios, clientes, claves |
| P3-g A0 | solo lectura | `--a0 --pins-sha256 H` | `A0_OVERALL=A0_PASS_READ_ONLY_EVIDENCE` | todo lo demas |
| P4 corte | EF 100->104, grants, API/WEB, UAT GET | `--cut --authorization-sha256 H --pins-sha256 H --extra-sha256 H --go P --go-sig P` | `QA525_MANUAL_CUT=PASS UAT_PASS` | datos reales, ApplyEnabled, prune, down |
| P5 Keycloak | 7200->300 s | comando propio | readback 300 | idem P3-f |
| P6 smoke Talleres | datos FICTICIOS | UAT/clic guiado | altas/consultas OK | datos reales |
| P7 ApplyEnabled | `InitialLoad:ApplyEnabled=true` con respaldo del valor previo | comando propio | readback true | otras banderas |
| P8 subida | el Sponsor sube 3 CSV | scp/ssh propio | tamanos+sha registrados por el Sponsor (opcional) | lectura por IA |
| P9 PREVIEW | solo lectura | endpoint de PREVIEW | informe sin datos personales; 0 escrituras | APPLY |
| P10 APPLY | una transaccion | endpoint de APPLY | conteos | repetir sin autorizacion |
| P11 validacion | solo lectura | consultas de conteo | cuadra con PREVIEW | Cerrar sin decision del Sponsor |

Cada texto real nombra explicitamente que NO autoriza ninguno de los otros gates (condicion 5 de ChatGPT).
