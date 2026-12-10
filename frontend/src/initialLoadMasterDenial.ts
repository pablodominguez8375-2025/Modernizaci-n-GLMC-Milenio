// Carga diferida (import dinámico) para no engordar el bundle inicial.
const masterDenialTexts: Record<string, string> = {
  IMPERSONATION_DENIED: 'Está en el modo «Ver como». Salga de ese modo e ingrese con la cuenta Máster.',
  MASTER_ROLE_REQUIRED: 'Su sesión no trae el rol de superadministrador de la plataforma. Ingrese con la cuenta Máster (admin).',
  MASTER_ACCOUNT_REQUIRED: 'Su sesión no coincide con la cuenta Máster registrada en el servidor. Ingrese con la cuenta Máster (admin).',
  MASTER_ISSUER_MISMATCH: 'El emisor de su sesión no coincide con el registrado para el Máster en el servidor. Hay que revisar la configuración del servidor.',
  MASTER_REGISTRATION_UNAVAILABLE: 'El servidor todavía no tiene registrada la cuenta Máster (falta su configuración). Hay que completarla en el servidor.',
  AUTHORITY_NOT_CONFIGURED: 'El servidor no tiene configurado el emisor de identidad para validar al Máster. Hay que revisar la configuración del servidor.',
  AUTHORITY_ISSUER_MISMATCH: 'El emisor de su sesión no coincide con el configurado en el servidor. Hay que revisar la configuración del servidor.',
  AUTHENTICATION_REQUIRED: 'Su sesión no es válida para esta operación. Ingrese de nuevo.',
}
/** Motivo (sin datos internos) por el que el servidor no reconoció al Máster; vacío si el código no se conoce. */
export function describeMasterDenial(code: string | undefined): string | null { return code ? masterDenialTexts[code] ?? null : null }


/** Mensaje completo para un 403 con motivo; null si el código no se conoce (se usa el texto general). */
export function describeMasterDenialMessage(code: string | undefined): string | null {
  const reason = describeMasterDenial(code)
  return reason ? `No fue posible revisar los archivos. ${reason}` : null
}
