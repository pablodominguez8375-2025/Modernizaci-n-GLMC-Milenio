/** Nombres de cargos en español para mostrar a las personas (los códigos internos vienen en inglés). */
const labels: Record<string, string> = {
  venerable_maestro: 'Venerable Maestro', inmediato_ex_venerable_maestro: 'Inmediato Ex Venerable Maestro',
  primer_vigilante: 'Primer Vigilante', segundo_vigilante: 'Segundo Vigilante', orador: 'Orador',
  secretario: 'Secretario/a', hospitalario: 'Hospitalario/a', tesorero: 'Tesorero/a',
  maestro_de_ceremonias: 'Maestro de Ceremonias', guarda_templo_interno: 'Guarda Templo Interno',
  guarda_templo_externo: 'Guarda Templo Externo', maestro_de_armonia: 'Maestro de Armonía',
  worshipful_master: 'Venerable Maestro',
  venerable_master: 'Venerable Maestro',
  immediate_past_master: 'Inmediato Ex Venerable Maestro',
  first_warden: 'Primer Vigilante',
  second_warden: 'Segundo Vigilante',
  orator: 'Orador',
  secretary: 'Secretario/a',
  hospitalaria: 'Hospitalaria',
  treasurer: 'Tesorero/a',
  first_deacon: 'Primer Diácono',
  second_deacon: 'Segundo Diácono',
  master_of_ceremonies: 'Maestro de Ceremonias',
  inner_guard: 'Guarda Templo Interno',
  outer_guard: 'Guarda Templo Externo',
  master_of_harmony: 'Maestro de Armonía',
  // Cargos de la Orden (Gran Logia)
  gran_maestro: 'Gran Maestro', gran_orador: 'Gran Orador/a', gran_secretario: 'Gran Secretario/a', gran_tesorero: 'Gran Tesorero/a',
  gran_hospitalario: 'Gran Hospitalario/a', gran_archivero: 'Gran Archivero/a', bibliotecario: 'Bibliotecario/a', comunicaciones: 'Comunicaciones',
  regimen_interior: 'Régimen Interior', jefatura_departamento_docencia: 'Jefe/a del Departamento de Docencia Masónica',
  jefatura_departamento_accion: 'Jefe/a del Departamento de Acción Masónica', jefatura_departamento_publicaciones: 'Jefe/a del Departamento de Publicaciones',
  delegado_regional: 'Delegado/a Regional o Especial',
}

export function officeLabel(code: string): string {
  const key = code.trim().toLowerCase()
  return labels[key] ?? code.replaceAll('_', ' ').replace(/\b\w/g, char => char.toUpperCase())
}
