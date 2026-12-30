# PMGM-UI-001 · Identidad visual y diseño responsivo

## Estado
Aprobado como requisito obligatorio por Product Owner.

## Fuente visual de verdad
Las presentaciones ejecutivas y mockups funcionales entregados para Proyecto Milenio / Proyecto Centenario constituyen la referencia de estructura y composición. Para logotipo, colores y tipografía institucional prevalece la *Guía de uso del logotipo de la GLMCh* y la plantilla institucional de papelería distribuidas por Publicaciones el 18-09-2026.

Referencias principales:
- `Proyecto_Milenio_Mapa_QA_Mockups.pptx`
- `Proyecto_Milenio_QA_Ejecutivo_v0_22_actualizado.pptx`

## Principios visuales obligatorios

1. **Paleta institucional**
   - La fuente vigente es la *Guía de uso del logotipo de la GLMCh*, distribuida por Publicaciones el 18-09-2026. Esta edición reemplaza los valores de color anteriores de este documento.
   - Azul oficial del mandil y la banda del Maestro: `#06148E`; se usa en navegación, títulos y elementos principales.
   - Azul complementario: `#004AD4`; se usa en acciones primarias, enlaces y énfasis funcional.
   - Azul claro: `#B4D0F4`; se usa en fondos y bordes secundarios con texto de alto contraste.
   - Dorados institucionales `#F3C609` y `#FBAE17`; se reservan para acentos, indicadores y selección. Sobre estos fondos el texto y los iconos deben usar azul oscuro para conservar contraste.
   - Sobre superficies sólidas azul marino o azul corporativo, la iconografía inserta (símbolos e iconos) debe ser dorada `#F3C609` / `#FBAE17`. Esta regla es independiente de la anterior: texto e iconos usan azul oscuro cuando el fondo es dorado.
   - Aplicación verificada: el mosaico azul de acceso a Biblioteca Virtual por grado en `Mi ficha` lleva el libro en dorado institucional.
   - Blanco y neutros suaves forman las superficies de lectura. Verde, rojo y otros colores quedan reservados para estados semánticos y no reemplazan la paleta institucional.
   - En la cabecera se usa la versión para tamaños reducidos V2 (azul oficial) sobre placa blanca con 1/4 X de protección (PMGM-QA-V072). El original a color se reserva para usos grandes.
   - El nombre institucional en Arial Narrow y rojo `#C42E00` es parte del logotipo autorizado. La aplicación utiliza el archivo oficial sin modificar; no se recompone el logotipo con texto, no se recolorea y se conserva su proporción, versión autorizada y área de protección.
   - **Ícono de pestaña y de app (favicon), decisión del PO del 03-10-2026.** La guía no incluye una versión «solo símbolo», así que el PO instruyó crearla. Se usa el símbolo del vector oficial «Tamaño reducido V2 azul», tomado sin modificar, sin el nombre y sobre una placa blanca redondeada (`frontend/public/brand/favicon-glmch.svg`, `favicon-32.png` y `apple-touch-icon.png`). No reemplaza al logotipo y solo se usa como ícono del navegador o del dispositivo. Si Publicaciones entrega una versión oficial de solo símbolo, debe reemplazarse por esa.

2. **Tipografía**
   - La guía institucional identifica Arial Narrow para el nombre oficial dentro del logotipo. La plataforma usa el SVG oficial y no intenta reconstruir ese nombre tipográficamente.
   - La plantilla oficial de papelería establece Cambria 12 pt para documentos, interlineado 1,15 y alineación izquierda sin justificar. La interfaz aplica Cambria con alternativas serif compatibles como familia operativa común; títulos y controles heredan esa familia salvo el nombre institucional contenido en el logotipo.
   - No se usan fuentes remotas ni decorativas; los textos permanecen alineados a la izquierda y no justificados.

3. **Iconografía**
   - Producción usa iconos SVG lineales, consistentes en tamaño, trazo y estilo.
   - Objetivo: 20–24 px, trazo visual homogéneo, color heredado del contexto.
   - La navegación principal, el Dashboard y los avisos utilizan el componente reutilizable `InstitutionalIcon` cuando corresponde.
   - No usar emojis ni glifos Unicode dependientes del sistema operativo como iconografía de producto.

4. **Navegación**
   - Escritorio: navegación lateral azul oscuro, activa en dorado.
   - En todos los tamaños, el acceso activo del menú mantiene fondo dorado institucional (`#F3C609` / `#FBAE17`) con texto e iconos azul oscuro (`#06148E`); los demás accesos conservan la navegación azul.
   - Tablet y móvil (≤ 980 px): barra inferior fija (Inicio, Pendientes/Mi ficha, Agenda, Avisos, Menú) y hoja de menú a pantalla completa con los grupos del escritorio (PR #242 y #263). Reemplaza la rejilla de tres o dos columnas usada antes.
   - El contenido principal debe ser visible inmediatamente debajo de la navegación en pantallas pequeñas, incluso para perfiles con muchos módulos como Gran Logia.
   - Ningún módulo debe quedar inaccesible por depender de arrastre horizontal.

5. **Tarjetas y paneles**
   - Superficies blancas, bordes finos, sombras suaves y radios moderados.
   - Jerarquía por espacio, tipografía y acento; evitar exceso de color.

6. **Tablas y formularios**
   - Deben permanecer utilizables en ancho reducido.
   - En móvil, las tablas pueden usar desplazamiento horizontal interno; nunca debe desplazarse horizontalmente toda la página.
   - Controles táctiles con altura mínima aproximada de 44 px.

## Breakpoints de aceptación

La interfaz debe validarse al menos en:
- 360 × 800 px — celular pequeño.
- 390 × 844 px — celular típico.
- 768 × 1024 px — tablet vertical.
- 820 × 1180 px — tablet compacta en vertical.
- 1024 × 768 px — tablet horizontal / notebook pequeño.
- 1366 × 768 px — notebook estándar.
- 1440 × 900 px — escritorio.
- 1920 × 1080 px — escritorio Full HD.

## Criterios de aceptación visual

La responsividad es un requisito permanente para todos los módulos y flujos: computador, tablet y teléfono celular. La matriz representativa de capturas debe cubrir cada módulo en móvil, tablet y escritorio; las vistas de alto uso operativo, incluida Tesorería del Taller, deben tener cobertura específica de las acciones principales. Una captura de Mi ficha o de la portada por sí sola no acredita la responsividad del resto de la aplicación.

Una pantalla se considera aprobable sólo si:
- conserva la paleta, jerarquía y lenguaje visual de los mockups;
- no presenta scroll horizontal global;
- navegación y acciones principales siguen accesibles en móvil;
- el menú móvil no desplaza innecesariamente el contenido crítico fuera de la primera pantalla;
- textos no se cortan ni se superponen;
- tarjetas cambian de columnas a filas cuando corresponde;
- tablas quedan contenidas y desplazables internamente;
- botones e inputs son operables con tacto;
- foco de teclado es visible;
- iconografía final es SVG consistente;
- no hay estilos aislados que contradigan el sistema de diseño global.

## Implementación

El archivo `frontend/src/institutional-theme.css` concentra los tokens derivados de la guía oficial, el contraste accesible y reglas globales de adaptación. Se carga al final de los estilos base para actuar como capa institucional sobre módulos existentes.

El archivo `frontend/src/InstitutionalIcon.tsx` concentra la iconografía SVG de navegación y acciones institucionales. Así el mismo icono mantiene geometría y aspecto en Windows, Android, iOS, macOS y Linux.

Las capas `ppt-fidelity.css`, `dashboard-ppt-fidelity.css`, `archive-ppt-fidelity.css`, `regularity-ppt-fidelity.css` y `secretariat-ppt-fidelity.css` refinan pantallas específicas contra los mockups aprobados sin modificar reglas de negocio. `member-responsive-fix.css` contiene correcciones de composición detectadas mediante evidencia visual en tablet y notebook pequeño. `mobile-nav-compact.css` limita la altura de la navegación institucional en tablet y móvil, manteniendo disponibles todos los módulos mediante scroll vertical propio y sin alterar la lógica RBAC.

El archivo `frontend/src/institutional-theme.test.ts` actúa como gate automatizado del contrato PMGM-UI-001 dentro del `npm test` del CI. Verifica paleta, breakpoints, prevención de scroll horizontal global, tablas contenidas, controles táctiles y preferencia de reducción de movimiento.

El workflow `PMGM Showcase Demo` levanta el build demostrativo y publica el artefacto `pmgm-responsive-visual-evidence`. La captura multipantalla se ejecuta mediante `.github/scripts/capture-showcase-views.mjs`, que controla Chrome por DevTools, cambia el perfil QA desde el selector real y abre cada módulo mediante la navegación real sin introducir rutas ni parámetros exclusivos de testing en el runtime del producto.

## Matriz de evidencia automática

El artefacto visual conserva la matriz de **80 capturas PNG** para Mi ficha y las vistas representativas en los ocho breakpoints de aceptación, y agrega una auditoría celular exhaustiva:

- **Mi ficha:** matriz completa en los ocho tamaños de aceptación.
- **Matriz de módulos y operación:** 360 × 800, 390 × 844, 768 × 1024, 820 × 1180, 1024 × 768, 1366 × 768, 1440 × 900 y 1920 × 1080 para Inicio, Biblioteca Virtual, Gestión Logial, Tesorería del Taller (incluida Cuotas y Cobranzas), autorización del Venerable, Gran Tesorería (incluidos Derechos ceremoniales), Gran Hospitalaria, Gran Secretaría y Gran Archivero.
- **Todos los perfiles demo:** la automatización recorre cada perfil disponible en el selector, todos sus menús habilitados y las vistas con navegación interna (pestañas, áreas, modos segmentados y filtros de vista) a 360 × 800 px. Cada estado genera captura identificable por perfil y menú/vista.
- La auditoría móvil exige que cada botón de navegación mida al menos 44 px, que todos los accesos del menú sean alcanzables con desplazamiento vertical propio, que las imágenes, video, canvas y SVG (incluidos logos vectoriales en línea) permanezcan dentro de su contenedor y que la página no tenga desbordamiento horizontal global.

**Mi ficha** conserva su matriz amplia en los ocho tamaños de aceptación: 360 × 800, 390 × 844, 768 × 1024, 820 × 1180, 1024 × 768, 1366 × 768, 1440 × 900 y 1920 × 1080. En la matriz operativa se verifica que la acción «Registrar pago» sea visible y táctil, que las seis columnas/etiquetas permanezcan legibles según el breakpoint y que no exista scroll horizontal global en ninguno de los ocho tamaños. La cobranza del Taller usa tarjetas de datos hasta 1180 px para mantener visibles sus campos y acciones cuando la navegación lateral reduce el espacio disponible. El flujo de Derechos ceremoniales valida la tarjeta, los cuatro campos del formulario, el botón táctil y el borde derecho dentro del viewport.

El workflow exige al menos 180 capturas, y la auditoría completa valida no menos de 100 estados de menú/vista en celular antes de considerar satisfactoria la validación visual automática. Cada captura se guarda después de abrir el módulo mediante la navegación real y de ejecutar las aserciones de contenido/acción correspondientes. Inicio valida las columnas de sus indicadores para evitar texto comprimido o recortado en tablet horizontal. En Cuotas y Cobranzas y Derechos ceremoniales, la captura posiciona la fila o formulario de pago para mostrar su acción; el gate falla si el botón queda oculto por la navegación, recortado o fuera del viewport. Los PNG se conservan temporalmente como artefacto de GitHub Actions para revisión de PR y UAT.

## Validación visual observada

La evidencia automática ya produjo hallazgos concretos y correcciones verificables:

1. La primera matriz completa detectó solapamiento entre la ficha personal e institucional en 768 × 1024 y 1024 × 768. `member-responsive-fix.css` corrigió la composición y una nueva ejecución confirmó ausencia de invasión entre tarjetas.
2. La matriz multipantalla detectó que, en 390 × 844 y con perfil de Gran Logia, la cantidad de módulos consumía una proporción excesiva de la primera pantalla antes de mostrar el contenido. `mobile-nav-compact.css` redujo la navegación a una zona scrollable de altura controlada; la revisión posterior confirmó que el contenido de Gestión Logial, Tesorería, Hospitalaria, Secretaría y Gran Archivero aparece inmediatamente debajo sin perder acceso a los módulos.
3. El frente quedó posteriormente validado de extremo a extremo con `PMGM CI #827` y `PMGM Showcase Demo #151` sobre el SHA técnico que abrió el UAT.

## Avance de comparación contra PPT

Con fidelidad específica aplicada y evidencia visual representativa:
- Dashboard / Inicio.
- Mi ficha del hermano.
- Biblioteca Virtual.
- Gran Archivero.
- Gran Tesorería.
- Gran Hospitalaria.
- Gran Secretaría.
- Gestión Logial, cuyo cockpit institucional azul/dorado fue preservado y revisado en móvil/escritorio sin rediseño innecesario.

## Gobierno de aprobación visual

La aprobación técnica y la aprobación institucional son estados distintos:

- `PMGM-UAT-VISUAL-001.md` define la revisión visual formal, la matriz de pantallas, el registro de observaciones y la decisión del Product Owner.
- `PMGM-UI-BASELINE-001.md` registra el SHA, evidencia y decisión que pasan a ser referencia institucional una vez aprobado el UAT.
- Una ejecución verde de CI/Showcase **no** marca por sí sola la baseline como aprobada.
- Si el SHA cambia antes de la aceptación, la nueva cabeza debe volver a quedar técnicamente validada y el acta debe identificar el SHA realmente aprobado.

## Pendientes antes de aprobación visual institucional

- Completar la decisión del Product Owner en `PMGM-UAT-VISUAL-001.md`.
- Registrar observaciones visuales institucionales, si existen, con severidad y decisión.
- Fijar el SHA aprobado en `PMGM-UI-BASELINE-001.md`.
- Integrar el PR aprobado a `dev` y verificar el despliegue real de GitHub Pages.
- Ampliar la matriz representativa a tablet para módulos específicos sólo si el UAT detecta una necesidad adicional; los siete tamaños de aceptación ya se mantienen cubiertos por Mi ficha.

## Lenguaje de menús, vistas y textos (instrucción del Sponsor, 30-12-2026)

Los textos de menús, vistas, ayudas y explicaciones siguen el lenguaje de las presentaciones y manuales de la Orden:

- Registro respetuoso y formal; **evitar el tuteo** («tú», «puedes», «haz clic») y usar fórmulas impersonales o de respeto («se puede», «el Q:.H:. puede», «presione»).
- Para dirigirse al hermano: **«querido hermano»**, abreviado **Q:.H:.**; plural **QQ:.HH:.**; para hermanas **Q:.Ha:.** (plural según uso de la Orden). Sin abusar: en párrafos y explicaciones, no en etiquetas cortas de botones o columnas.
- Hablar de la institución en primera persona plural: **«para nuestra Orden»**, **«para nuestro Taller»**.
- Mantener la terminología oficial de AGENTS.md §8.1 y la grafía de abreviaturas masónicas con los tres puntos (`:.`).
- Toda ficha del Centro de ayuda, aviso y texto nuevo debe respetarlo; los textos existentes se adecúan por etapas, sin romper pruebas ni la paridad demo = sistema.
