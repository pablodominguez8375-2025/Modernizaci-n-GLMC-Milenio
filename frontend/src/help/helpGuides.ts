/* Centro de ayuda (etapa 1) · guías paso a paso en lenguaje simple.
   Cada guía solo se muestra a quien puede hacer lo que explica (`needs`). Sin datos personales ni de ningún Taller.
   Los nombres de menús y botones son los que se ven en pantalla. */

export type HelpAccessKey =
  | 'everyone' | 'member' | 'calendar' | 'notifications' | 'lodgeSecretariat' | 'grandSecretariat'
  | 'systemAdmin' | 'supportView' | 'library' | 'regimen' | 'calendarPublish' | 'inventory' | 'orderOffices' | 'lodgeTreasury' | 'lodgeHospitalaria'

export type HelpAccess = Record<Exclude<HelpAccessKey, 'orderOffices' | 'lodgeTreasury' | 'lodgeHospitalaria'>, boolean> & { orderOffices?: boolean; lodgeTreasury?: boolean; lodgeHospitalaria?: boolean }

export type HelpTarget =
  | 'dashboard' | 'memberPortal' | 'memberPayments' | 'memberAttendance' | 'calendar' | 'notifications'
  | 'privacy' | 'platformAccount' | 'lodge' | 'secretariat' | 'system' | 'library' | 'regimen' | 'candidates' | 'inventory' | 'orderOffices' | 'lodgeTreasury' | 'hospitalaria'

export type HelpTopic = 'Primeros pasos' | 'Mi espacio' | 'Mi Taller' | 'Gran Logia' | 'Sistema'

export type HelpGuide = {
  id: string
  topic: HelpTopic
  title: string
  summary: string
  needs: HelpAccessKey
  steps: string[]
  tip?: string
  target?: { view: HelpTarget; label: string }
  keywords?: string
  /** Fecha (AAAA-MM-DD) en que la función se instaló; solo funciones nuevas, nunca correcciones. Alimenta «Novedades» del Inicio. */
  novelty?: string
}

export const helpTopics: HelpTopic[] = ['Primeros pasos', 'Mi espacio', 'Mi Taller', 'Gran Logia', 'Sistema']

export const helpGuides: HelpGuide[] = [
  {
    id: 'cargos-de-la-orden', novelty: '2026-12-15', topic: 'Gran Logia', needs: 'orderOffices',
    title: 'Registrar un cargo de la Orden',
    summary: 'Permite registrar, editar y cerrar los cargos de toda la Orden (Gran Maestro, Comunicaciones, Bibliotecario, Docencia, Gran Archivero y demás) con su respaldo normativo.',
    steps: ['Abre «Cargos de la Orden» en Gran Logia.', 'Busca al Hermano por nombre, elígelo y selecciona el cargo y la fecha de inicio.', 'Completa motivo, tipo, referencia, fecha y autoridad del respaldo; luego pulsa «Registrar cargo». Para corregir usa «Editar»; para terminar el cargo usa «Cerrar».'],
    tip: 'Solo Máster, Régimen Interior y Gran Secretaría pueden registrar, editar o cerrar estos cargos. El cargo vigente confiere únicamente los menús de su rol y se suma a los cargos de Taller del mismo Hermano; un cargo de la Orden no da poderes en otros Talleres.',
    target: { view: 'orderOffices', label: 'Abrir Cargos de la Orden' },
    keywords: 'cargos orden gran maestro tesorero hospitalaria respaldo decreto resolución acta autorización',
  },
  {
    id: 'novedades', novelty: '2026-12-11', topic: 'Primeros pasos', needs: 'everyone',
    title: 'Ver las novedades de la plataforma',
    summary: 'En el Inicio aparece «Novedades» con las funciones nuevas que puedes usar con tu cargo.',
    steps: [
      'Entra al Inicio: si hay funciones nuevas para ti, verás la tarjeta «Novedades».',
      'Pulsa el botón de la función para abrirla, o «Ver cómo se usa» para leer su guía paso a paso.',
      'Cuando ya la conozcas, pulsa «Marcar como ya visto» (o «Marcar todo como ya visto»).',
    ],
    tip: 'Solo aparecen funciones nuevas (no correcciones) de los menús a los que tienes acceso. Lo ya visto se recuerda en este navegador.',
    target: { view: 'dashboard', label: 'Ir al Inicio' },
    keywords: 'novedades nuevas funciones avisos qué hay de nuevo inicio',
  },
  {
    id: 'buscar', novelty: '2026-12-21', topic: 'Primeros pasos', needs: 'everyone',
    title: 'Encontrar una pantalla o una función con el buscador',
    summary: 'Si no sabes en qué menú está algo, o cómo se hace, escríbelo y el sistema te lleva o te explica el paso a paso.',
    steps: [
      'Arriba, en la barra azul, haz clic en el campo «Buscar módulo, función o hermano».',
      'Escribe una o dos palabras, por ejemplo «pagos», «agenda» o «templo»; o lo que quieres hacer, por ejemplo «ver mis pagos» o «cambiar el tamaño de letra».',
      'Elige el resultado de la lista. Si es una pantalla, se abre sola; si es una guía de «Ayuda», se abre el paso a paso.',
    ],
    tip: 'Solo aparecen las pantallas y las guías que tu cargo puede usar. No distingue mayúsculas ni tildes.',
    keywords: 'buscar lupa encontrar donde esta menu funcion como se hace guia',
  },
  {
    id: 'letra', topic: 'Primeros pasos', needs: 'everyone',
    title: 'Hacer más grande la letra',
    summary: 'Cambia el tamaño del texto para leer con comodidad.',
    steps: [
      'En la barra azul de arriba busca el botón «Aa» («Tamaño de letra»).',
      'Haz clic y elige el tamaño que te acomode.',
      'El cambio se aplica de inmediato en todo el sistema.',
    ],
    keywords: 'letra tamano texto grande leer vista aa',
  },
  {
    id: 'celular', topic: 'Primeros pasos', needs: 'everyone',
    title: 'Usar el sistema desde el celular',
    summary: 'Abre el mismo sistema en el navegador del teléfono.',
    steps: [
      'Abre el navegador del celular e ingresa a la dirección del sistema que te entregó tu Taller.',
      'Ingresa con tu cuenta personal, igual que en el computador.',
      'Abajo verás atajos a las pantallas más usadas. El botón de menú abre el resto de las opciones.',
    ],
    keywords: 'celular movil telefono tablet',
  },
  {
    id: 'ingreso-rut-correo', novelty: '2026-12-06', topic: 'Primeros pasos', needs: 'everyone',
    title: 'Ingresar con tu RUT o con tu correo',
    summary: 'En la pantalla de ingreso puedes escribir tu RUT o el correo con que te registraron.',
    steps: [
      'En la pantalla de ingreso, escribe tu RUT o tu correo en el campo «RUT o correo electrónico».',
      'El RUT puedes escribirlo con o sin puntos, con guion y con la K en mayúscula o minúscula.',
      'Escribe tu contraseña y pulsa para ingresar.',
      'Si la olvidaste, usa «¿Olvidaste tu contraseña?» y escribe tu RUT o tu correo: te llega un enlace para crear una nueva.',
    ],
    tip: 'Las cuentas nuevas parten con tu RUT como usuario y el correo sigue funcionando. Las cuentas antiguas pueden seguir entrando con su correo hasta que se migren. Desde la salida al servidor real, para un Hermano la nueva contraseña debe tener al menos 8 caracteres y puede ser una frase fácil de recordar; el Máster y los Superusuarios de soporte mantienen la exigencia reforzada de 14 caracteres con mayúscula, minúscula, número y símbolo. En el ambiente de pruebas (QA) esta política todavía no rige.',
    keywords: 'ingresar login rut correo usuario contraseña olvide clave acceso entrar',
  },
  {
    id: 'inicio', topic: 'Primeros pasos', needs: 'everyone',
    title: 'Volver a Inicio',
    summary: 'La pantalla de resumen, a un clic desde cualquier lugar.',
    steps: [
      'Haz clic en «Inicio», al comienzo del menú, o en el nombre «Proyecto Centenario» de la barra azul.',
      'Revisa las tarjetas: cada una resume un tema y se abre con un clic.',
    ],
    target: { view: 'dashboard', label: 'Ir a Inicio' },
    keywords: 'inicio resumen pendientes tareas volver',
  },
  {
    id: 'ficha-foto', topic: 'Mi espacio', needs: 'member',
    title: 'Ver mi ficha y cambiar mi foto',
    summary: 'Revisa tus datos y sube o quita tu foto de perfil.',
    steps: [
      'En el menú, dentro de «Mi espacio», abre «Mi ficha».',
      'Revisa tus datos. Tu RUT se ve completo solo aquí.',
      'Para la foto, pulsa «Subir foto» (o «Cambiar foto» si ya tienes una) y elige una imagen JPG o PNG.',
      'Si ya no quieres foto, pulsa «Quitar foto»: se muestra un círculo con tus iniciales.',
    ],
    tip: 'Si un dato está mal, pide la corrección a la Secretaría de tu Taller.',
    target: { view: 'memberPortal', label: 'Abrir Mi ficha' },
    keywords: 'ficha foto perfil datos rut cambiar quitar',
  },
  {
    id: 'editar-mis-datos', novelty: '2026-12-13', topic: 'Mi espacio', needs: 'member',
    title: 'Editar mis datos personales',
    summary: 'Cada Hermano actualiza su correo, teléfono, domicilio, fecha de nacimiento y profesión.',
    steps: [
      'Abre «Mi ficha» y pulsa «Editar mis datos».',
      'Corrige correo, teléfono, domicilio, fecha de nacimiento o profesión.',
      'Pulsa «Guardar cambios». Queda registrado con auditoría.',
    ],
    tip: 'Número institucional, grado, Taller, estado y fechas masónicas no se editan aquí: los mantiene la Secretaría o Régimen Interior.',
    target: { view: 'memberPortal', label: 'Abrir Mi ficha' },
    keywords: 'editar mis datos fecha nacimiento profesión teléfono domicilio correo ficha',
  },
  {
    id: 'mi-menu-por-cargo', novelty: '2026-12-14', topic: 'Mi espacio', needs: 'member',
    title: 'Mi menú según mi cargo',
    summary: 'Tu cargo vigente en el Taller (Venerable, Ex Venerable, Vigilantes, Orador, Secretaría) abre solo el menú que le corresponde.',
    steps: [
      'Tu Secretaría o Régimen Interior registra tu cargo vigente en «Cargos».',
      'Al volver a entrar, el menú muestra las vistas de tu cargo, igual que en la demo aprobada.',
      'Cuando termina tu cargo, el menú vuelve al de Hermano.',
    ],
    tip: 'Tesorería y Hospitalaria se habilitan aparte, con motivo y fecha de término.',
    target: { view: 'memberPortal', label: 'Abrir Mi ficha' },
    keywords: 'menu cargo venerable vigilante orador secretaria permisos vistas',
  },
  {
    id: 'pagos', topic: 'Mi espacio', needs: 'member',
    title: 'Ver mis pagos y mi cartola',
    summary: 'Consulta tus cuotas, lo que adeudas y los comprobantes.',
    steps: [
      'En «Mi espacio», abre «Mis pagos».',
      'Verás separadas la Tesorería y la Hospitalaria.',
      'Pulsa «Ver mi cartola completa» para ver todas tus cuotas mes a mes.',
      'En Hospitalaria, pulsa «Ver detalle y decretos» para ver cada reposición con su decreto.',
    ],
    tip: 'Aquí solo consultas. Los pagos los valida el Tesorero o el Hospitalario.',
    target: { view: 'memberPayments', label: 'Abrir Mis pagos' },
    keywords: 'pagos cuotas cartola deuda saldo tesoreria hospitalaria comprobante',
  },
  {
    id: 'asistencias', topic: 'Mi espacio', needs: 'member',
    title: 'Revisar mis asistencias',
    summary: 'Mira a qué tenidas e instrucciones asististe.',
    steps: [
      'En «Mi espacio», abre «Mis asistencias».',
      'Revisa la lista por fecha.',
    ],
    target: { view: 'memberAttendance', label: 'Abrir Mis asistencias' },
    keywords: 'asistencia tenidas instruccion justificada',
  },
  {
    id: 'agenda', topic: 'Mi espacio', needs: 'calendar',
    title: 'Mirar la Agenda',
    summary: 'Las tenidas, instrucciones y actividades que te corresponden.',
    steps: [
      'Abre «Agenda» desde el menú o desde el atajo de abajo en el celular.',
      'Verás lo de tu grado y los grados inferiores, más lo que es general.',
      'Haz clic en una actividad para ver el detalle.',
    ],
    target: { view: 'calendar', label: 'Abrir la Agenda' },
    keywords: 'agenda calendario tenida evento instruccion grado',
  },
  {
    id: 'agregar-actividad-calendario', novelty: '2026-12-06', topic: 'Mi espacio', needs: 'calendar',
    title: 'Agregar una actividad a mi calendario (Google u Outlook)',
    summary: 'Lleva una actividad de la Agenda a tu calendario personal, para que te llegue el recordatorio en tu celular.',
    steps: [
      'Abre «Agenda» y busca la actividad. También puedes entrar desde un aviso de actividad nueva en «Avisos» y pulsar «Agregar a mi calendario».',
      'En la tarjeta de la actividad pulsa «Agregar a mi calendario».',
      'Elige dónde guardarla: «Google Calendar», «Outlook.com», «Outlook (Microsoft 365)» o «Descargar archivo .ics».',
      'Se abre tu calendario con los datos ya escritos. Confirma allí con «Guardar».',
    ],
    tip: 'Google y Outlook reciben solo el título, la fecha y el lugar, y únicamente cuando tú pulsas. Si cambian la actividad, vuelve a agregarla. Las actividades canceladas, en borrador o con datos protegidos no ofrecen el botón.',
    target: { view: 'calendar', label: 'Abrir la Agenda' },
    keywords: 'agregar calendario google outlook ics importar recordatorio celular actividad agenda',
  },
  {
    id: 'publicar-actividad', novelty: '2026-12-06', topic: 'Mi espacio', needs: 'calendarPublish',
    title: 'Publicar una actividad y avisar a los hermanos',
    summary: 'Comunicaciones publica para toda la Obediencia y la Secretaría del Taller para su Taller. Cada hermano recibe el aviso solo si puede ver la actividad por su grado.',
    steps: [
      'Abre «Agenda» y pulsa «Publicar actividad».',
      'Escribe el «Título», la «Fecha», «Desde» y «Hasta» (hora de Santiago) y, si corresponde, el «Lugar».',
      'En «Para» elige «Toda la Obediencia» (Comunicaciones) o tu Taller (Secretaría del Taller). En «Grado» elige quiénes la ven: todos, Aprendices, Compañeros o Maestros.',
      'Deja marcado «Avisar a los hermanos que pueden ver esta actividad según su grado» y pulsa «Publicar actividad».',
      'Cada hermano recibe el aviso en «Avisos», con el botón «Agregar a mi calendario».',
    ],
    tip: 'Si el aviso falla, la actividad igual queda publicada y el sistema lo reintenta solo; también puedes pulsar «Avisar de nuevo», que no duplica los avisos ya enviados. Solo reciben aviso los hermanos con cuenta en el sistema.',
    target: { view: 'calendar', label: 'Abrir la Agenda' },
    keywords: 'publicar actividad avisar comunicaciones secretaria obediencia grado aviso calendario evento',
  },
  {
    id: 'avisos', topic: 'Mi espacio', needs: 'notifications',
    title: 'Leer mis avisos',
    summary: 'Los mensajes del sistema para ti, como las respuestas a tus solicitudes.',
    steps: [
      'Haz clic en la campana de la barra azul, o en «Avisos» del menú.',
      'La campana muestra cuántos avisos tienes sin leer.',
      'Ábrelo para leer el detalle.',
    ],
    target: { view: 'notifications', label: 'Abrir Avisos' },
    keywords: 'avisos campana notificaciones alertas',
  },
  {
    id: 'privacidad', topic: 'Mi espacio', needs: 'everyone',
    title: 'Mis datos y mis derechos (Ley 21.719)',
    summary: 'Qué datos guardamos, quién puede verlos y qué puedes pedir.',
    steps: [
      'En «Mi espacio», abre «Privacidad y mis datos».',
      'Lee cada tarjeta: qué guardamos, para qué, quién puede verlo y cómo lo cuidamos.',
      'Más abajo están tus derechos y el correo de contacto para pedir una copia, una corrección o la eliminación de un dato.',
    ],
    target: { view: 'privacy', label: 'Abrir Privacidad y mis datos' },
    keywords: 'privacidad datos personales derechos ley 21719 copia eliminar acceso de soporte',
  },
  {
    id: 'biblioteca', novelty: '2026-12-22', topic: 'Mi espacio', needs: 'library',
    title: 'Leer en la Biblioteca Virtual y elegir portadas',
    summary: 'Libros, planchas, revistas y boletines según tu grado; los PDF se leen en pantalla con «Ver» y cada publicación puede tener su portada.',
    steps: [
      'Abre «Biblioteca» en el menú y elige una categoría.',
      'En los documentos PDF pulsa «Ver» para leerlos aquí mismo; «Descargar» los guarda en tu equipo. Los archivos Word, Excel o PowerPoint solo se descargan.',
      'Si tu navegador no muestra el PDF dentro de la ventana (algunos celulares), usa «Abrir en otra pestaña» o «Descargar».',
      'Bibliotecario: en cada tarjeta pulsa «Elegir portada» (o «Cambiar portada») y escoge una imagen PNG o JPG de hasta 2 MB; «Quitar portada» vuelve al ícono de la categoría. Comunicaciones lo hace solo en Revista y Boletín.',
    ],
    tip: 'La portada se ve solo para quienes pueden leer esa publicación. Si un Hermano no ve «Ver», el archivo no es PDF.',
    target: { view: 'library', label: 'Abrir la Biblioteca' },
    keywords: 'biblioteca libros planchas revistas boletines leer ver pdf visor portada imagen',
  },
  {
    id: 'inventario-taller', novelty: '2026-12-14', topic: 'Mi Taller', needs: 'inventory',
    title: 'Inventario del Taller: altas, bajas y estado de los bienes',
    summary: 'El Maestro de Ceremonias lleva el inventario del Taller. El Venerable Maestro, Tesorería, el Orador y el Gran Orador lo consultan.',
    steps: [
      'Abre «Inventario del Taller» en el menú «Mi Taller».',
      'Para registrar un bien nuevo, pulsa «Registrar alta»: indica nombre, categoría, cantidad, estado y si fue compra, donación o ya existía antes del sistema.',
      'Para cambiar el estado o corregir un dato, abre el menú de la fila y elige «Editar».',
      'Cuando un bien deja de estar en el Taller, elige «Registrar baja» e indica el motivo (deterioro, donación a otro Taller o extravío), la fecha y, si fue donación, a qué Taller.',
      'Usa «Vigentes», «Dados de baja» o «Todos» para ver cada lista.',
    ],
    tip: 'Los bienes que ya existían antes del sistema se registran como «Existente» y sin fecha: no se inventa una historia desconocida. Quienes solo consultan no ven los botones de registro.',
    target: { view: 'inventory', label: 'Abrir Inventario del Taller' },
    keywords: 'inventario bienes taller maestro de ceremonias alta baja deterioro donacion extravio memoria',
  },
  {
    id: 'plancha-autorizacion-pdf-firmado', novelty: '2026-12-22', topic: 'Gran Logia', needs: 'grandSecretariat',
    title: 'Subir la Plancha de Autorización firmada de una ceremonia',
    summary: 'La Plancha que autoriza una ceremonia es el PDF firmado por Gran Secretaría: se sube a la plataforma, ya no la genera el sistema.',
    steps: [
      'Abre «Gran Secretaría» › «Bandeja de trabajo» y busca la ceremonia autorizada en «Plancha de Autorización de Ceremonia».',
      'Pulsa «Subir Plancha firmada (PDF)» y elige el PDF con las firmas (hasta 15 MB). Se revisa que sea un PDF real y que no tenga virus.',
      'Al subirlo la ceremonia queda con su Plancha emitida y el Taller recibe acceso para descargarla.',
      'La Secretaría del Taller la descarga en «Mi Taller» › «Documentos de Tenidas» y la vincula a la Tenida ceremonial.',
    ],
    tip: 'Solo Gran Secretaría y la Secretaría del Taller de esa ceremonia ven el PDF; ningún otro Taller. Se exige que la ceremonia esté formalmente autorizada y, cuando corresponde, los anexos verificados.',
    target: { view: 'secretariat', label: 'Abrir Gran Secretaría' },
    keywords: 'plancha autorizacion ceremonia pdf firmado subir gran secretaria aumento salario exaltacion iniciacion descargar vincular tenida',
  },
  {
    id: 'votaciones-afiliacion-incorporacion', novelty: '2026-12-24', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Registrar la votación de tercer grado y el balotaje de una afiliación',
    summary: 'En el expediente de afiliación o incorporación, el tercer grado se resuelve a mano alzada con los dos tercios de los Maestros presentes, y el balotaje de primer grado es secreto, con balotas.',
    steps: [
      'Abra el expediente y elija «Decisión de tercer grado» o «Balotaje secreto de primer grado».',
      'En el tercer grado indique los Maestros presentes y los votos a favor y en contra; se aprueba con dos tercios de los presentes.',
      'En el balotaje indique los hermanos que participaron y las balotas blancas y negras; tres o más negras rechazan.',
      'Anote la fecha y el acta, y registre: el resultado lo calcula el sistema con los conteos.',
    ],
    tip: 'Nunca se registran votos individuales, solo los totales. Reglamento General, art. 2.4.',
    keywords: 'afiliacion incorporacion tercer grado dos tercios mano alzada balotaje balotas negras blancas votacion maestros presentes expediente',
  },
  {
    id: 'carta-solicitud-afiliacion', novelty: '2026-12-23', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Adjuntar la solicitud de afiliación o incorporación',
    summary: 'La solicitud de ceremonia de afiliación o incorporación lleva, como evidencia del expediente, la Carta de Retiro Voluntario, la carta con que el Hermano pide al Taller afiliarse o incorporarse y el Formulario de Solicitud de Ceremonias 2026 dirigido a la Gran Secretaría.',
    steps: [
      'Abre el expediente en «Admisiones» y ve a la sección de evidencia documental.',
      'En «Tipo» elige «Carta de Retiro Voluntario» (PDF con firma de puño y letra) y sube el archivo.',
      'Repite con «Carta de solicitud del Hermano al Taller» y con «Formulario de Solicitud de Ceremonias 2026» (PDF o Word, hasta 15 MB cada uno).',
      'Gran Secretaría revisa cada documento. Mientras falte alguno, el procedimiento figura como no cumplido y no se puede solicitar la ceremonia.',
      'Con la ceremonia autorizada por la Plancha, al realizarse el juramento se informa la fecha y el expediente se cierra.',
    ],
    tip: 'Los tres documentos son obligatorios tanto en afiliación como en incorporación, según el Protocolo 2026 de la Gran Secretaría.',
    target: { view: 'lodge', label: 'Abrir Gestión Logial' },
    keywords: 'afiliacion incorporacion carta solicitud formulario solicitud ceremonias retiro voluntario evidencia subir secretaria admision expediente juramento',
  },

  {
    id: 'documentos-solicitud-iniciacion', novelty: '2026-12-23', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Subir los documentos de la solicitud de iniciación',
    summary: 'Aprobado el balotaje, la Secretaría sube en el expediente del insinuado los documentos que exige el Protocolo 2026 de la Gran Secretaría.',
    steps: [
      'Abre el expediente del insinuado una vez aprobado el balotaje de 1.er grado.',
      'En «Documentos de la solicitud de ceremonia (Protocolo 2026)» sube cada archivo: Formulario de Solicitud de Ceremonias, Cuadro del Taller con la cuota, derecho de ceremonia, Fondo de Defunción, Hospitalidad (Santiago) y antecedentes con cédula.',
      'Acepta PDF, Word, JPG o PNG de hasta 15 MB. Para corregir un documento, súbelo de nuevo: reemplaza al anterior.',
      'Gran Secretaría, Régimen Interior, Tesorería y Hospitalaria descargan los documentos desde la solicitud para dar su visto bueno.',
    ],
    tip: 'Los documentos obligatorios son requisito: mientras falte alguno, la ceremonia aparece «Observada». El candidato debe tener 18 años cumplidos a la fecha de la ceremonia.',
    target: { view: 'candidates', label: 'Abrir Insinuados' },
    keywords: 'iniciacion protocolo 2026 documentos anexos formulario solicitud ceremonias cuadro taller comprobante fondo defuncion hospitalidad antecedentes cedula subir archivo',
  },

  {
    id: 'documentos-solicitud-afiliacion-incorporacion', novelty: '2026-12-24', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Subir los documentos de la solicitud de afiliación o incorporación',
    summary: 'Al crear la solicitud de ceremonia de un expediente de admisión, la Secretaría sube los documentos que exige el Protocolo 2026; son obligatorios para que Gran Secretaría autorice.',
    steps: [
      'Abre el expediente en Admisiones una vez creada la solicitud de ceremonia.',
      'En «Documentos de la solicitud de ceremonia (Protocolo 2026)» sube cada archivo: Formulario de Solicitud de Ceremonias, Cuadro del Taller con la cuota, derecho de ceremonia, Fondo de Defunción, Hospitalidad (Santiago) y antecedentes con cédula.',
      'En una incorporación sube además los documentos legalizados por la Obediencia de procedencia (fecha, logia y Obediencia de iniciación, aumento y exaltación, y grado).',
      'Acepta PDF, Word, JPG o PNG de hasta 15 MB. Para corregir un documento, súbelo de nuevo: reemplaza al anterior.',
    ],
    tip: 'Mientras falte un documento obligatorio la ceremonia aparece «Observada» y Gran Secretaría no puede autorizarla. La Carta de Retiro Voluntario sigue siendo evidencia del expediente.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'afiliacion incorporacion protocolo 2026 documentos anexos formulario solicitud ceremonias obediencia legalizados fondo defuncion hospitalidad subir archivo',
  },

  {
    id: 'declarar-dispensa-ascenso', novelty: '2026-12-26', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Declarar la dispensa del artículo 3.4 en una solicitud de ascenso',
    summary: 'Si la Cámara del Medio otorgó una dispensa en un Aumento de Salario o una Exaltación, se declara en la solicitud como en el Formulario oficial, y Régimen Interior la revisa.',
    steps: [
      'En la solicitud (borrador u observada), pulsa «Declarar dispensa».',
      'Indica la instancia (Cámara del Medio), el acta, la fecha y el tipo de requisito dispensado.',
      'Escribe el requisito dispensado y la reducción autorizada, por ejemplo «Se dispensa la asistencia a tenidas a un 50 %».',
      'Con la dispensa declarada puedes enviar la solicitud aunque falten asistencias o planchas. Mientras no se apruebe, puedes corregirla o retirarla.',
    ],
    tip: 'La dispensa solo cuenta cuando Régimen Interior la aprueba. Si la rechaza, corrígela o retírala y vuelve a enviar.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'dispensa articulo 3.4 aumento de salario exaltacion camara del medio requisito reduccion regimen interior',
  },
  {
    id: 'seguimiento-circuito-iniciacion', novelty: '2026-12-26', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Seguir el Circuito de Iniciación de un insinuado',
    summary: 'El Circuito de Iniciación muestra, etapa por etapa, el avance real del expediente de cada insinuado: deliberación, publicación, entrevistas, 3.er grado, balotaje, aprobaciones de los departamentos, plancha y ceremonia.',
    steps: [
      'En el menú, abre «Circuito de Iniciación» y elige al insinuado en la lista.',
      'Revisa la barra de avance y la etapa en curso, marcada en azul.',
      'Pulsa una etapa para ver quién la resuelve, la evidencia exigida y su situación actual.',
      'Para registrar una etapa, abre el expediente en «Insinuaciones e Iniciación»: este seguimiento solo muestra el avance.',
    ],
    tip: 'Una etapa observada o rechazada detiene el avance hasta que se corrige en el expediente.',
    target: { view: 'candidates', label: 'Abrir Insinuados' },
    keywords: 'circuito iniciacion insinuado seguimiento expediente etapas avance publicacion entrevistas balotaje plancha',
  },
  {
    id: 'juramento-afiliacion', novelty: '2026-12-26', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Subir el Juramento de afiliación firmado',
    summary: 'En afiliaciones e incorporaciones, el juramento se hace en el formato oficial de la Orden. Al subirlo firmado al expediente se cierra el proceso y el Hermano queda activo.',
    steps: [
      'La Secretaría completa el «Juramento de afiliación 2026» tal cual está en la carpeta «Documentos Oficiales de la Orden» (formato y logos oficiales).',
      'El Hermano lo firma en Tenida.',
      'En «Adjuntar evidencia» elige «Juramento de afiliación firmado», indica la fecha de la Tenida y sube el archivo.',
      'Al subirlo, el expediente se cierra y la pertenencia queda activa.',
    ],
    tip: 'Sin el juramento firmado no se puede cerrar el expediente. Lo ven el Taller propio y los revisores de la Orden.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'juramento afiliacion incorporacion firmado respaldo subir cerrar hermano activo',
  },
  {
    id: 'comision-informe-admision', novelty: '2026-12-26', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Registrar la conclusión de la comisión de tres Maestros',
    summary: 'En incorporaciones y afiliaciones por activación, el informe de la comisión queda en el Taller; a la Orden solo se registra si fue favorable o no.',
    steps: [
      'En el expediente, nombra la comisión con «Nombrar comisión de tres Maestros».',
      'Cuando entregue su informe, elige «Registrar conclusión de comisión» y marca «Informe favorable» o «Informe desfavorable».',
      'El acta es opcional y no hay observaciones: el contenido del informe no se sube al sistema.',
    ],
    tip: 'Un informe desfavorable es solo informativo: la Cámara de Tercer Grado igual decide por dos tercios.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'comision tres maestros informe favorable desfavorable afiliacion incorporacion art 2.5',
  },
  {
    id: 'requisitos-tesoreria-admision', novelty: '2026-12-24', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Ver los requisitos de Tesorería de una afiliación o incorporación',
    summary: 'El expediente de admisión muestra si el Taller está a plomo y si el derecho de ceremonia está pagado.',
    steps: [
      'Abre el expediente en Admisiones una vez creada la solicitud de ceremonia.',
      'En «Requisitos de Tesorería para la ceremonia» revisa «Gran Tesorería» (Taller a plomo) y «Derecho de ceremonia» (pago registrado).',
      'Si alguno figura Pendiente, regulariza con la Tesorería del Taller antes de pedir la autorización.',
    ],
    tip: 'Son los mismos requisitos que Gran Secretaría evalúa al autorizar.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'admision afiliacion incorporacion tesoreria plomo derecho ceremonia pagado',
  },

  {
    id: 'cartas-de-retiro-adjuntas', novelty: '2026-12-23', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Adjuntar las cartas de un retiro del Hermano',
    summary: 'Al informar un retiro, la Secretaría sube la carta de retiro del Taller y la carta con que el Hermano pidió retirarse.',
    steps: [
      'Abre «Gestión Logial» › «Secretaría» › «Cartas de retiro» y pulsa «Registrar carta de retiro».',
      'Elige al Hermano, el tipo de retiro, la fecha y escribe la causal.',
      'Adjunta la «Carta de retiro del Taller» y la «Carta de solicitud del Hermano» (PDF o Word, hasta 15 MB). En el retiro voluntario ambas son obligatorias.',
      'Si una carta falla o hay que cambiarla, usa «Subir» o «Reemplazar» en el trámite mientras esté pendiente. «Descargar» abre la carta cargada.',
    ],
    tip: 'Solo la Secretaría de ese Taller, Régimen Interior y Gran Secretaría pueden descargar las cartas; ningún otro Taller. Cuando el retiro se resuelve ya no se pueden cambiar.',
    target: { view: 'lodge', label: 'Abrir Gestión Logial' },
    keywords: 'retiro voluntario forzoso carta retiro solicitud hermano subir adjuntar pdf word secretaria taller sueño',
  },
  {
    id: 'subir-documentos-tenida', novelty: '2026-12-22', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Subir el acta, el extracto y la plancha de una Tenida',
    summary: 'El acta ya no se escribe en la plataforma: se sube como archivo PDF o Word. La Gran Secretaría recibe solo el extracto.',
    steps: [
      'Abre «Gestión Logial» › «Tenidas y actas» y selecciona la Tenida.',
      'Pulsa «Subir extracto, acta y plancha». Se abre el archivo del Taller con esa Tenida ya elegida.',
      'Carga el «Extracto» (solo PDF; es obligatorio para cerrar y remitir la Tenida) y el «Acta completa» (PDF o Word, opcional).',
      'Si hubo plancha de trabajo, elige al Hermano autor, escribe una descripción breve y carga el archivo (PDF o Word).',
      'Cuando la Tenida esté realizada, pulsa «Remitir a Gran Secretaría»: recibe solo los datos básicos y el extracto.',
    ],
    tip: 'El acta completa y la plancha de trabajo son privadas del Taller; la Gran Secretaría nunca las ve. Las actas escritas antes de este cambio siguen visibles solo para lectura.',
    target: { view: 'lodge', label: 'Abrir Gestión Logial' },
    keywords: 'acta tenida subir archivo pdf word extracto plancha trabajo remitir gran secretaria privada',
  },
  {
    id: 'reservar-templo-tenida', novelty: '2026-12-22', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Registrar la Tenida y reservar el templo automáticamente',
    summary: 'Al registrar la Tenida eliges hora de inicio, duración y uno de los templos libres: queda reservado al instante, sin pedir aprobación.',
    steps: [
      'Abre «Gestión Logial» › «Tenidas» y pulsa «Registrar tenida».',
      'Indica la fecha, la «Hora de inicio» (hora de Chile) y la «Duración» (3 horas por defecto).',
      'En «Reservar templo automáticamente» elige uno de los templos «disponibles»; los «ocupados en ese horario» no se pueden elegir. Si prefieres otro lugar, deja «No reservar» y escríbelo.',
      'Pulsa «Crear Tenida». El templo queda reservado para ese horario. Si otro Taller lo tomó un segundo antes, el sistema te avisa y eliges otro.',
      'Si la Tenida no se hará, selecciónala y pulsa «Cancelar Tenida»: el templo queda libre de inmediato.',
      'Para solo mirar qué hay libre, entra a «Secretaría del Taller» › «Templos y salas» › «Disponibilidad de templos y salas», elige desde/hasta y pulsa «Consultar».',
    ],
    tip: 'Solo ves los templos y salas de la ciudad de tu Taller; Gran Secretaría asigna la ciudad al crear cada espacio. Solo los templos se reservan así: las salas de Secretaría se siguen pidiendo a la Gran Secretaría con «Solicitar templo o sala». Solo una Tenida programada se puede cancelar.',
    target: { view: 'lodge', label: 'Abrir Gestión Logial' },
    keywords: 'tenida registrar templo reservar reserva automatica hora duracion disponible ocupado cancelar liberar disponibilidad salas',
  },
  {
    id: 'pedir-espacio', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Pedir un templo o una sala a la Gran Secretaría',
    summary: 'Solo la Secretaría del Taller hace la solicitud. No se necesita la firma del Venerable Maestro.',
    steps: [
      'Abre «Secretaría del Taller» en el menú.',
      'Entra a «Templos y salas» y pulsa «Solicitar templo o sala».',
      'Indica el día y la hora, y para qué lo necesitas (tenida, docencia, ceremonia u otro).',
      'Confirma. La solicitud queda «En revisión» y se envía a la Gran Secretaría.',
      'Cuando responda, te llega un aviso. La reserva solo queda confirmada si dice «Aprobada».',
    ],
    tip: 'Mientras esté en revisión puedes pulsar «Cancelar solicitud». Si la rechazan, verás el motivo.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'templo sala solicitar pedir reserva espacio secretaria taller',
  },
  {
    id: 'alta-hermano-secretaria', novelty: '2026-12-06', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Solicitar el alta de un hermano',
    summary: 'La Secretaría del Taller pide registrar a un hermano vigente. Régimen Interior la aprueba o la rechaza.',
    steps: [
      'Abre «Secretaría del Taller» y entra a la pestaña «Alta de hermanos».',
      'Pulsa «Solicitar alta de hermano».',
      'Completa «Nombres», «Apellidos», «RUT», «Grado», «Inicio de pertenencia al Taller» y la «Referencia documental» (por ejemplo, el acta de tenida). El correo es opcional.',
      'Pulsa «Enviar solicitud». Queda «Pendiente de Régimen Interior».',
      'En «Trámites del Taller» ves si quedó «Aprobada» o «Rechazada», con la resolución.',
    ],
    tip: 'El hermano queda registrado con pertenencia activa en tu Taller solo cuando Régimen Interior aprueba. Revisa bien el RUT antes de enviar.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'alta hermano nuevo registrar afiliar secretaria taller rut grado pertenencia solicitud regimen',
  },
  {
    id: 'imprimir-ficha-insinuado', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Imprimir la ficha de un insinuado',
    summary: 'La Secretaría del Taller imprime la ficha del candidato en una hoja, con su foto y su firma.',
    steps: [
      'Abre «Insinuaciones e Iniciación» en el menú y entra a «Carga».',
      'En «Solicitudes de iniciación», elige al candidato.',
      'Revisa que la ficha esté guardada. Si hiciste cambios, pulsa «Guardar cambios y reenviar» primero: se imprime lo guardado.',
      'Arriba a la derecha, pulsa «Imprimir ficha».',
      'En la ventana de impresión elige tu impresora o «Guardar como PDF», y confirma.',
      'Firma la hoja en «Firma Secretaría del Taller».',
    ],
    tip: 'El botón se activa solo cuando la ficha está guardada. La hoja no incluye las observaciones internas ni el resumen de entrevista, y debe quedar bajo custodia de la Orden.',
    target: { view: 'candidates', label: 'Abrir Insinuaciones e Iniciación' },
    keywords: 'imprimir ficha insinuado candidato postulante hoja papel pdf secretaria taller',
  },
  {
    id: 'historia-hermano-secretaria', novelty: '2026-12-14', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Registrar cargos y completar la historia de un hermano',
    summary: 'La Secretaría y el Venerable del Taller registran y editan los cargos de un hermano, sin aprobación. Las fechas de iniciación, aumento de salario y exaltación las propone la Secretaría y las aprueba Régimen Interior.',
    steps: [
      'Abre «Fichas de miembros» en el menú y elige al hermano.',
      'Baja hasta «Historia del hermano». En «Cargos en este Taller» pulsa «+ Registrar cargo» e indica cargo, período y fecha de inicio.',
      'Si no pones fecha de término, el cargo vence solo a los 2 años desde su inicio, salvo el de Venerable y el de Secretaría: esos no vencen solos y se cierran al entregar el cargo, poniendo la fecha de término. Para cambiarlo, pulsa «Editar» en el cargo y corrige las fechas.',
      'Para las fechas masónicas pulsa «Completar o corregir fechas masónicas», escribe la fecha, anota la fuente o respaldo y el motivo.',
      'Pulsa «Enviar a Régimen Interior». Esa ficha cambia solo cuando lo aprueban.',
    ],
    tip: 'El Venerable también registra y corrige los cargos de su Taller desde la misma sección, por la entrega de cargos. Los cambios de cargos quedan auditados.',
    keywords: 'historia hermano cargos registrar editar vence dos años fecha iniciación aumento salario exaltación corregir completar ficha secretaria venerable taller',
  },
  {
    id: 'declarar-retiro-forzoso', novelty: '2026-12-26', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Declarar que la persona tiene una Carta de Retiro Forzoso',
    summary: 'Si quien pide afiliarse o incorporarse fue retirado antes con una Carta de Retiro Forzoso, la Secretaría lo declara en el expediente para que Régimen Interior revise el artículo 2.2.',
    steps: [
      'Abre el expediente y entra a «Tramitación y decisiones».',
      'En «Registrar actuación» elige «Declarar Carta de Retiro Forzoso (art. 2.2)».',
      'Marca que la persona tiene la carta, elige la causa (inasistencia, falta de pago o falta de espíritu masónico) e indica la fecha de la carta.',
      'Escribe la carta o el documento que lo respalda y registra. Si te equivocaste, vuelve a registrar la declaración desmarcando la carta.',
    ],
    tip: 'Mientras Régimen Interior no apruebe la revisión del art. 2.2, el expediente no puede avanzar a la solicitud de ceremonia.',
    target: { view: 'lodge', label: 'Abrir Secretaría del Taller' },
    keywords: 'carta retiro forzoso declarar reintegro articulo 2.2 afiliacion incorporacion causa fecha secretaria taller',
  },
  {
    id: 'reintegro-retiro-forzoso', novelty: '2026-12-26', topic: 'Gran Logia', needs: 'regimen',
    title: 'Revisar el reintegro de un hermano con Carta de Retiro Forzoso',
    summary: 'Si el hermano que pide afiliarse o volver tiene una Carta de Retiro Forzoso, Régimen Interior registra la revisión del artículo 2.2 en su expediente.',
    steps: [
      'Abre el expediente en «Afiliaciones e incorporaciones» y entra a «Tramitación y decisiones».',
      'En «Registrar actuación» elige «Reintegro tras Retiro Forzoso (art. 2.2)».',
      'Indica la causa de la carta y su fecha. Inasistencia: debe haber pasado un año. Falta de pago: marca que las cuotas están canceladas. Falta de espíritu masónico: marca la resolución favorable de la Cámara del Medio que emitió la carta.',
      'Escribe la carta, acta o resolución que lo respalda y registra. El sistema muestra de inmediato si se cumple y, si no, qué falta.',
    ],
    tip: 'Pasados dos años desde la carta, si el Taller que la emitió ya no está en actividad, basta la autorización del Gran Maestro, que la registra él mismo en este mismo paso.',
    target: { view: 'regimen', label: 'Abrir Régimen Interior' },
    keywords: 'reintegro retiro forzoso articulo 2.2 carta inasistencia falta de pago espiritu masonico camara del medio gran maestro afiliacion',
  },
  {
    id: 'alta-hermano-regimen', novelty: '2026-12-06', topic: 'Gran Logia', needs: 'regimen',
    title: 'Resolver las altas de hermanos que piden los Talleres',
    summary: 'Régimen Interior aprueba o rechaza las altas solicitadas por las Secretarías de los Talleres.',
    steps: [
      'Abre «Régimen Interior» y entra a «Altas de hermanos».',
      'En «Solicitudes de todos los Talleres» lee cada solicitud: Taller, datos del hermano, grado, inicio de pertenencia y referencia documental.',
      'Escribe la «Resolución» (mínimo 10 caracteres) con el fundamento de tu decisión.',
      'Pulsa «Aprobar alta» o «Rechazar».',
    ],
    tip: 'Al aprobar, el hermano queda registrado con pertenencia activa en su Taller. La resolución queda a la vista de la Secretaría que lo pidió.',
    target: { view: 'regimen', label: 'Abrir Régimen Interior' },
    keywords: 'alta hermano aprobar rechazar regimen interior solicitudes talleres resolucion',
  },
  {
    id: 'historia-hermano-regimen', topic: 'Gran Logia', needs: 'regimen',
    title: 'Aprobar cambios en la historia de un hermano',
    summary: 'Régimen Interior revisa lo que propone la Secretaría del Taller sobre cargos y fechas masónicas y lo aprueba, observa o rechaza.',
    steps: [
      'Abre «Informes» y entra a «Control de miembros».',
      'En «Cambios de cargos y fechas por aprobar», lee cada propuesta: verás el valor anterior tachado y el nuevo, con el respaldo y el motivo.',
      'Si todo está correcto, pulsa «Aprobar y actualizar ficha» y confirma.',
      'Si algo no calza, pulsa «Observar o rechazar», escribe el motivo y elige «Observar» o «Rechazar».',
    ],
    tip: 'Nada cambia en la ficha del hermano hasta que apruebes. El motivo de una observación o rechazo es obligatorio y le llega a la Secretaría del Taller.',
    keywords: 'historia hermano aprobar observar rechazar cargos fechas iniciación exaltación régimen interior control de miembros',
  },
  {
    id: 'responder-espacio', topic: 'Gran Logia', needs: 'grandSecretariat',
    title: 'Aprobar o rechazar una solicitud de templo o sala',
    summary: 'Responde las peticiones de los Talleres desde «Templos y salas».',
    steps: [
      'Abre «Gran Secretaría» y entra a «Templos y salas».',
      'En «Solicitudes de espacio» verás las peticiones de los Talleres.',
      'Para aceptar, pulsa «Aprobar», elige el espacio y confirma con «Aprobar y reservar». Si hay choque de horario, el sistema te lo avisa.',
      'Para negar, pulsa «Rechazar», escribe el motivo y confirma con «Rechazar solicitud».',
      'El Taller recibe un aviso con tu respuesta.',
      'Para ver quién reservó qué, mira «Reservas de templos y salas» en la misma pestaña: están agrupadas por día con el Taller y el horario. Las reservas de Tenidas son automáticas.',
    ],
    target: { view: 'secretariat', label: 'Abrir Gran Secretaría' },
    keywords: 'aprobar rechazar solicitud templo sala gran secretaria reserva',
  },
  {
    id: 'padron', topic: 'Gran Logia', needs: 'regimen',
    title: 'Revisar el Padrón de la Gran Asamblea',
    summary: 'Qué falta para cerrar el padrón y dónde ver los listados.',
    steps: [
      'Abre «Régimen Interior» en el menú.',
      'Entra a «Informe y revisiones» para ver qué falta para cerrar el padrón.',
      'Entra a «Padrón de la Gran Asamblea» para ver los listados de asambleístas y de quienes pueden votar.',
    ],
    tip: 'Los saldos los registran Gran Tesorería y Gran Hospitalaria; Régimen Interior los evalúa y cierra el padrón.',
    target: { view: 'regimen', label: 'Abrir Régimen Interior' },
    keywords: 'regimen interior padron asamblea cerrar informe asambleistas votar saldo bloqueo',
  },
  {
    id: 'catalogo-cargos', novelty: '2026-12-10', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Administrar cargos institucionales',
    summary: 'Crear, activar, desactivar y exportar cargos de los Talleres.',
    steps: [
      'Abre «Parámetros del sistema» y entra a «Cargos».',
      'Para crear un cargo, escribe su código técnico, nombre visible, elige «Administrativo» o «Ritual», agrega una descripción opcional y marca «Cargo adjunto» cuando corresponda. Esta opción identifica un apoyo del cargo principal y no le concede sus permisos. Luego pulsa «Crear cargo».',
      'Para modificar un cargo, pulsa «Editar» en su fila, cambia los campos permitidos y guarda los cambios. El código queda bloqueado durante la edición para conservar sus referencias. Usa «Activar» o «Desactivar» solo para cargos institucionales adicionales. Los cargos base no se pueden desactivar.',
      'Pulsa «Exportar CSV» para descargar el catálogo vigente, sin datos personales.',
    ],
    tip: 'Crear o modificar un cargo no asigna permisos técnicos ni lo asigna automáticamente a un hermano. La asignación se propone desde la ficha del hermano y la resuelve Régimen Interior.',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'cargos catalogo institucional adjunto tesorero secretario hospitalaria exportar csv activar desactivar',
  },
  {
    id: 'restablecer-acceso', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Ayudar a alguien que no puede ingresar',
    summary: 'Restablecer el acceso de un usuario, sin conocer su clave.',
    steps: [
      'Abre «Parámetros del sistema» y entra a la sección de usuarios.',
      'Busca a la persona y pulsa «Restablecer acceso».',
      'Elige «Enviar enlace de acceso» (llega a su correo y sirve una vez) o «Generar clave temporal» (se muestra una sola vez).',
      'Confirma. Si usaste la clave temporal, cópiala y entrégala de forma segura.',
    ],
    tip: 'Nadie puede ver la clave de otra persona.',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'restablecer acceso clave olvide no puede ingresar usuario enlace temporal',
  },
  {
    id: 'cambiar-correo-superusuario', novelty: '2026-12-11', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Cambiar el correo de un Superusuario de soporte',
    summary: 'El Máster corrige el correo con el que ingresa una cuenta de soporte.',
    steps: [
      'Entra como Máster a «Parámetros del sistema» y abre la sección de usuarios.',
      'Busca la cuenta de Superusuario de soporte y pulsa «Cambiar correo».',
      'Escribe el correo nuevo y el motivo (10 a 200 caracteres).',
      'Confirma. Desde ese momento la persona ingresa con el correo nuevo y la misma clave; se cierran sus sesiones.',
    ],
    tip: 'El correo de un Hermano no se cambia aquí: se corrige en su ficha. Un correo que ya usa otra cuenta no se acepta.',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'cambiar correo superusuario soporte email duplicado cuenta ingreso máster',
  },
  {
    id: 'cambiar-mi-correo-soporte', novelty: '2026-12-28', topic: 'Sistema', needs: 'supportView',
    title: 'Mi cuenta de plataforma: nombre, correo y celular (Máster y Superusuario)',
    summary: 'El Máster y los Superusuarios de soporte administran sus propios datos en una ficha propia, distinta de la ficha de Hermano.',
    steps: [
      'Abre «Mi cuenta de plataforma» en el grupo «Sistema» del menú lateral.',
      'En «Nombre y celular», corrige tu nombre y, si quieres, escribe tu celular (por ejemplo +56 9 1234 5678). Pulsa «Guardar».',
      'En «Correo de la cuenta», escribe el correo nuevo y pulsa «Cambiar el correo». Se cierra tu sesión: ingresa de nuevo con tu misma clave.',
    ],
    tip: 'El Máster conserva su usuario de ingreso («admin»): solo cambia el correo, que recibe los avisos del sistema (como las alertas de respaldo) y sirve para recuperar el acceso. En un Superusuario, el correo es también su usuario de ingreso. Un correo que ya usa otra cuenta no se acepta.',
    target: { view: 'platformAccount', label: 'Abrir Mi cuenta de plataforma' },
    keywords: 'mi cuenta de plataforma cambiar mi correo celular nombre master admin superusuario soporte email ingreso cuenta propio datos',
  },
  {
    id: 'ver-como', topic: 'Sistema', needs: 'supportView',
    title: 'Ver el sistema como un cargo (por perfil)',
    summary: 'Para revisar lo que ve un cargo. Solo lectura, 30 minutos, no pide motivo.',
    steps: [
      'En la barra azul de arriba pulsa «Ver como».',
      'Elige un perfil de la lista: «Perfiles de Taller» (por ejemplo Venerable Maestro o Secretaría) o «Perfiles de Gran Logia».',
      'Navega por las pantallas: solo puedes mirar, no cambiar nada. Una franja fija arriba muestra a quién ves y cuánto tiempo queda.',
      'Para terminar, pulsa «Salir de “Ver como”» en la franja, o «Volver a mi perfil» en el mismo selector. A los 30 minutos se cierra sola.',
    ],
    tip: 'Los perfiles de Taller usan el Taller 00 de soporte, sin datos de Hermanos reales. Por ahora no se pueden hacer descargas desde este modo.',
    keywords: 'ver como perfil soporte mirar cargo solo lectura master superusuario selector',
  },
  {
    id: 'ver-como-hermano', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Ver el sistema como un Hermano concreto (soporte remoto)',
    summary: 'Para ayudar a una persona que no ve algo. Pide motivo y queda registrado.',
    steps: [
      'Abre «Parámetros del sistema» y entra a «Usuarios».',
      'En «Usuarios configurados» busca al Hermano. El botón solo aparece en cuentas de Hermanos.',
      'Pulsa «Ver como» en su fila.',
      'Escribe el motivo (de 10 a 500 caracteres), por ejemplo «El Hermano no ve su Taller en el menú», y pulsa «Ver como este Hermano».',
      'Verás la plataforma como la ve él, solo para mirar y guiarlo, con los montos de Tesorería y Hospitalaria visibles: su RUT, correo, teléfono y domicilio aparecen como «Reservado», no puedes modificar nada y no conocerás su clave. Para terminar usa «Salir de “Ver como”».',
    ],
    tip: 'Dura 30 minutos como máximo. El Hermano lo ve después en «Privacidad y mis datos», en la tarjeta «Acceso de soporte».',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'ver como hermano persona soporte remoto ayudar no ve menu motivo usuarios',
  },
  {
    id: 'crear-usuario-buscar-hermano', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Crear un usuario buscando al Hermano por nombre o Taller',
    summary: 'Con muchos Hermanos, encuentra a la persona escribiendo parte de su nombre o eligiendo su Taller.',
    steps: [
      'Abre «Parámetros del sistema», entra a «Usuarios» y pulsa «Crear usuario».',
      'Si hace falta, elige el Taller en «Filtrar por Taller».',
      'Escribe parte del nombre o apellido en «Buscar Hermano por nombre». No importan las mayúsculas ni las tildes, y puedes escribir las palabras en cualquier orden.',
      'Mira el contador («3 de 500 Hermanos») y elige a la persona en «Hermano activo / Taller».',
      'Revisa el correo registrado en su ficha y pulsa «Crear usuario y enviar clave inicial».',
    ],
    tip: 'La búsqueda es solo por nombre y Taller; no se busca por RUT ni por correo. Si no aparece, revisa que el Hermano esté activo y tenga correo en su ficha.',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'crear usuario cuenta buscar hermano nombre filtrar taller muchos hermanos selector',
  },
  {
    id: 'corregir-contacto-soporte', topic: 'Sistema', needs: 'supportView',
    title: 'Corregir un dato de contacto o reenviar un aviso (soporte)',
    summary: 'Solo con el permiso vigente que da el Máster. Cada acción lleva motivo y queda registrada.',
    steps: [
      'Pide al Máster el «Permiso para corregir datos» (tiene vigencia; cuando vence deja de funcionar).',
      'Abre «Parámetros del sistema» → «Usuarios» y busca al Hermano.',
      'Para corregir, pulsa «Corregir contacto», elige el dato (correo, teléfono o domicilio), escribe el dato correcto y el motivo, y confirma.',
      'Para reenviar, pulsa «Reenviar un aviso», elige el aviso ya emitido y escribe el motivo. Sale al mismo correo registrado.',
    ],
    tip: 'No alcanza a Tesorería, Hospitalaria, firmas ni claves. El Hermano ve qué se corrigió en «Privacidad y mis datos».',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'corregir contacto correo telefono domicilio reenviar aviso soporte superusuario permiso',
  },
  {
    id: 'asignar-perfil', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Asignar un perfil a un usuario',
    summary: 'Darle a una cuenta un perfil técnico, buscándola por nombre o correo.',
    steps: [
      'Abre «Parámetros del sistema» y entra a «Usuarios». Baja hasta «Asignaciones de perfiles a usuarios».',
      'Pulsa «Asignar perfil a un usuario».',
      'En «Buscar usuario» escribe parte del nombre o del correo y elige la cuenta en la lista. No necesitas conocer ningún código.',
      'Elige el «Perfil técnico». Si el perfil es de un Taller, elige también el Taller.',
      'Indica desde cuándo rige y, si quieres, hasta cuándo. Todos los perfiles de la Orden requieren motivo, tipo de respaldo, referencia, fecha y autoridad emisora; el «Hasta» es opcional.',
      'Pulsa «Asignar perfil». Queda auditado y puedes retirarlo después con «Revocar».',
    ],
    tip: 'Si el Hermano no aparece en la lista, primero créale el usuario con «Crear usuario». El identificador a mano es solo para casos avanzados.',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'asignar perfil usuario buscar hermano codigo oidc identificador permisos acceso revocar',
  },
  {
    id: 'permiso-correccion', topic: 'Sistema', needs: 'systemAdmin',
    title: 'Dar a un Superusuario permiso para corregir datos',
    summary: 'Solo el Máster. El permiso es por un tiempo y se puede retirar.',
    steps: [
      'Abre «Parámetros del sistema» → «Usuarios» y busca la cuenta del Superusuario de soporte.',
      'Pulsa «Permiso para corregir datos».',
      'Elige la vigencia y escribe el motivo (de 10 a 500 caracteres). Confirma con «Dar permiso para corregir».',
      'Para retirarlo antes de que venza, pulsa «Retirar permiso» en la línea que aparece bajo su nombre.',
    ],
    tip: 'Cada corrección queda a nombre del Superusuario, con su motivo.',
    target: { view: 'system', label: 'Abrir Parámetros del sistema' },
    keywords: 'permiso corregir datos superusuario master vigencia retirar soporte',
  },
  {
    id: 'solicitar-ceremonia-ascenso', novelty: '2026-12-16', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Solicitar autorización de Aumento de Salario o Exaltación',
    summary: 'La Secretaría prepara la solicitud, el Venerable Maestro confirma el acuerdo del Taller y luego se envía a Gran Secretaría.',
    steps: [
      'Abre «Ceremonias» y pulsa «Solicitar autorización de ceremonia».',
      'Elige «Aumento de Salario» (Aprendiz) o «Exaltación» (Compañero), selecciona al Hermano e indica la referencia del acta y los votos de la Cámara del Medio (Maestros presentes, a favor y en contra): se exigen 2/3 de los Maestros asistentes.',
      'Pulsa «Guardar borrador». La solicitud queda en «Borrador».',
      'El Venerable Maestro la confirma desde «Gestión Logial» con «Confirmar acuerdo del Taller». Ahí mismo ve, en solo lectura, el avance de las demás solicitudes del Taller y el motivo de cualquier observación.',
      'Cuando está confirmada, pulsa «Enviar a Gran Secretaría». Si faltan asistencias, instrucciones o planchas, el envío se detiene y te indica qué falta.',
      'En cada solicitud marca los anexos del protocolo que adjuntas (comprobante de cuota, derecho de ceremonia, Fondo de Defunción, antecedentes y cédula) con su referencia, y pulsa «Guardar anexos». Gran Secretaría los verifica.',
      'Si Gran Secretaría observa la solicitud o pide antecedentes, verás el motivo en la misma tarjeta: corrige y pulsa «Reenviar a Gran Secretaría».',
    ],
    tip: 'Máximo 3 graduantes por ceremonia (misma fecha). Para la Exaltación el Hermano debe tener primero el Aumento de Salario. Solo la Secretaría crea y envía; solo el Venerable confirma el acuerdo. El Hermano debe estar a plomo con el Tesoro del Taller (sin cuotas mensuales vencidas); si no, Gran Secretaría ve «Graduante a plomo» como observado hasta que regularice.',
    keywords: 'aumento salario exaltacion ascenso compañero maestro solicitud ceremonia autorizacion secretaria venerable acta acuerdo plomo cuotas',
  },
  {
    id: 'revisar-ascensos-gran-secretaria', novelty: '2026-12-16', topic: 'Gran Logia', needs: 'grandSecretariat',
    title: 'Revisar una solicitud de Aumento de Salario o Exaltación',
    summary: 'Gran Secretaría puede observar, solicitar antecedentes o rechazar una solicitud, manteniendo el historial del expediente.',
    steps: [
      'Abre «Ceremonias» y busca la solicitud por Taller, hermano o tipo de ceremonia.',
      'Revisa los requisitos vigentes y las constancias de antigüedad, asistencias, instrucciones, planchas y regularidad.',
      'Si falta un antecedente, usa «Solicitar antecedentes» y escribe exactamente qué debe complementar la Secretaría del Taller.',
      'Para una observación general usa «Observar solicitud». Para una decisión terminal usa «Rechazar solicitud». Ambas acciones requieren motivo y quedan auditadas.',
      'Cuando la Secretaría reenvíe el expediente, revisa el historial anterior antes de continuar.',
      'Con todos los requisitos aprobados, autoriza la ceremonia y emite la Plancha de Autorización de Ceremonia. La Plancha no es un Decreto.',
    ],
    tip: 'La bandeja de Gran Secretaría aplica minimización: no muestra la plancha de trabajo, el acta completa, votaciones ni asistencia detallada.',
    target: { view: 'secretariat', label: 'Abrir Gran Secretaría' },
    keywords: 'ceremonias aumento salario exaltacion observar rechazar antecedentes plancha autorizacion gran secretaria',
  },
  {
    id: 'revision-departamento-ceremonias', novelty: '2026-12-24', topic: 'Gran Logia', needs: 'grandSecretariat',
    title: 'Revisar una solicitud como Gran Tesorería o Gran Hospitalaria',
    summary: 'Cada departamento revisa los anexos de la solicitud, la valida o la devuelve al Taller con el motivo. Quien tiene el cargo recibe aviso por correo y en el sistema.',
    steps: [
      'Abre «Ceremonias» y elige la solicitud. Descarga y revisa los documentos de la solicitud (Protocolo 2026).',
      'Pulsa «Revisión de Gran Tesorería» o «Revisión de Gran Hospitalaria» según tu cargo.',
      'Elige «Validar», «Pedir corrección al Taller» o «Rechazar y devolver al Taller». Las dos últimas exigen el motivo.',
      'Al pedir corrección o rechazar, la solicitud vuelve al Taller como «Observada» y se avisa a su Venerable Maestro y a su Secretaría. El Taller corrige y la reenvía.',
      'Solo Gran Secretaría rechaza de forma definitiva. La decisión de un departamento nunca cierra el expediente.',
    ],
    tip: 'Sin tu validación no se puede autorizar ninguna ceremonia; tras una corrección, vuelve a validar.',
    target: { view: 'secretariat', label: 'Abrir Gran Secretaría' },
    keywords: 'ceremonias revision departamento gran tesoreria gran hospitalaria validar corregir devolver taller anexos aviso',
  },
  {
    id: 'vincular-plancha-tenida-ascenso', novelty: '2026-12-16', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Vincular la Plancha a una Tenida de ascenso',
    summary: 'Antes de cerrar una Tenida de Aumento de Salario o Exaltación, selecciona la Plancha vigente del hermano y carga el Extracto PDF.',
    steps: [
      'En «Secretaría del Taller» abre «Documentos de Tenidas» y selecciona la Tenida ceremonial realizada.',
      'En «Plancha de Autorización» elige la autorización emitida por Gran Secretaría. La lista solo muestra autorizaciones vigentes del mismo Taller, tipo y fecha.',
      'Confirma que el nombre del hermano mostrado en la Plancha corresponde a la ceremonia registrada.',
      'Carga el Extracto PDF y cierra la Tenida.',
      'Si falta la Plancha o el Extracto PDF, el sistema impedirá el cierre.',
      'Al remitir la Tenida, Gran Secretaría recibe solo los datos básicos y el Extracto PDF; la plancha de trabajo y el acta completa permanecen privadas del Taller.',
    ],
    tip: 'La Plancha de Autorización es emitida por Gran Secretaría; Secretaría del Taller solo la selecciona y la vincula al registro de la Tenida.',
    target: { view: 'secretariat', label: 'Abrir Secretaría del Taller' },
    keywords: 'tenida aumento salario exaltacion plancha extracto pdf cerrar remitir gran secretaria hermano',
  },
  {
    id: 'reporte-asistencia-hermanos', novelty: '2026-12-28', topic: 'Mi Taller', needs: 'lodgeSecretariat',
    title: 'Ver e imprimir la asistencia a Tenidas por hermano',
    summary: 'La Secretaría del Taller obtiene el resumen de asistencia obligatoria de todos los hermanos o el detalle de uno solo, hasta una fecha de corte.',
    steps: [
      'Entra a «Gestión Logial» y abre la pestaña «Tenidas y actas».',
      'Baja hasta «Asistencia a Tenidas por hermano» y elige el período: «Año en curso», «Año anterior» o «Personalizado» con «Desde» y «Hasta (fecha de corte)».',
      'Sin elegir hermano ves el resumen: grado, Tenidas obligatorias, presentes, excusas, ausentes y % de asistencia real. «Detalle por Tenida» muestra la tabla con cada hermano y cada Tenida (P, J, A).',
      'Si necesitas a una sola persona, elige su nombre en «Hermano»: sale su detalle Tenida por Tenida, con fecha, tipo y su asistencia.',
      'Pulsa «Imprimir o guardar PDF horizontal». Si prefieres un archivo, elige «Guardar como PDF» en el diálogo de impresión.',
    ],
    tip: 'Solo cuentan las Tenidas realizadas o cerradas. Son obligatorias para el hermano las Tenidas de todos los grados y las de su grado o inferiores; el grado es el que tiene a la fecha de corte. % asistencia real = presentes ÷ Tenidas obligatorias; las excusas se informan aparte y un hermano sin registro cuenta como ausente. Los visitantes no se incluyen.',
    target: { view: 'lodge', label: 'Abrir Gestión Logial' },
    keywords: 'reporte resumen asistencia obligatoria tenidas hermano porcentaje presentes excusas ausentes fecha de corte imprimir carta horizontal pdf secretaria',
  },
  {
    id: 'reporte-cobro-tesoreria', novelty: '2026-12-28', topic: 'Mi Taller', needs: 'lodgeTreasury',
    title: 'Imprimir el reporte de cuotas adeudadas por hermano',
    summary: 'Tesorería del Taller imprime, en carta horizontal, los meses que debe cada hermano para usarlo en el cobro.',
    steps: [
      'Entra a «Tesorería» y abre la sección «Reportes».',
      'Elige el mes hasta el cual quieres cobrar y pulsa «Reporte de cobro por hermano».',
      'Revisa la vista previa: cada fila es un hermano con deuda y cada columna un mes adeudado.',
      'Pulsa «Imprimir o guardar PDF horizontal». Si prefieres un archivo, elige «Guardar como PDF» en el diálogo de impresión.',
    ],
    tip: 'Solo aparecen hermanos con cuotas vencidas o del mes con saldo; las cuotas futuras no se cobran. Si hay más de seis meses adeudados, el reporte sigue en más hojas («Parte 1 de 2»).',
    target: { view: 'lodgeTreasury', label: 'Abrir Tesorería' },
    keywords: 'reporte cobro cuotas adeudadas meses deuda hermano imprimir carta horizontal pdf tesoreria morosos',
  },
  {
    id: 'reporte-cobro-hospitalaria', novelty: '2026-12-28', topic: 'Mi Taller', needs: 'lodgeHospitalaria',
    title: 'Imprimir el reporte de reposiciones pendientes por hermano',
    summary: 'Hospitalaria del Taller imprime, en carta horizontal, lo que debe cada hermano por cada hermano fallecido.',
    steps: [
      'Entra a «Hospitalaria del Taller» y abre la pestaña «Reposiciones».',
      'Pulsa «Reporte de cobro por hermano».',
      'Revisa la vista previa: cada fila es un hermano obligado y cada columna un hermano fallecido con su fecha.',
      'Pulsa «Imprimir o guardar PDF horizontal» o elige «Guardar como PDF» en el diálogo de impresión.',
    ],
    tip: 'Al registrar un abono con su comprobante, la deuda baja y el hermano deja de aparecer cuando queda al día.',
    target: { view: 'hospitalaria', label: 'Abrir Hospitalaria' },
    keywords: 'reporte cobro reposiciones fallecido defuncion hermano deuda imprimir carta horizontal pdf hospitalaria',
  },
]

function normalize(value: string): string {
  return value.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim()
}

/** Solo las guías que la persona puede usar con su cargo. */
export function visibleGuides(access: HelpAccess, guides: HelpGuide[] = helpGuides): HelpGuide[] {
  return guides.filter(guide => guide.needs === 'everyone' || access[guide.needs])
}

/** Búsqueda simple sin tildes ni mayúsculas: todas las palabras deben aparecer. */
export function searchGuides(guides: HelpGuide[], query: string): HelpGuide[] {
  const words = normalize(query).split(/\s+/).filter(Boolean)
  if (words.length === 0) return guides
  return guides.filter(guide => {
    const haystack = normalize(`${guide.title} ${guide.summary} ${guide.keywords ?? ''} ${guide.steps.join(' ')}`)
    return words.every(word => haystack.includes(word))
  })
}
