# Handoff — Correo del Hermano en «Fichas de miembros» para Gran Secretaría (23-dic-2026)

Agente: claude. Encargo del Sponsor: «Agregar al menú Gran Secretaría la ficha miembros mostrando el correo del hermano».

- El menú ya incluía «Fichas de miembros» para Gran Secretaría (App.tsx, grupo Personas); no se tocó.
- La ficha no mostraba el correo porque `MemberProfilePrivacy.CanReadContact` solo lo entrega a Gran Logia Admin, Régimen Interior, Privacidad y la Secretaría del propio Taller.
- Cambio: nuevo `MemberProfilePrivacy.CanReadEmailOnly` (rol Gran Secretaría con alcance Orden). Las dos proyecciones de ficha (`MembershipEndpoints`) devuelven `contact = { email, phone: null, address: null }`, `contactVisible = true` y `contactEmailOnly = true`. `CanReadContact` no cambia (el teléfono y la dirección siguen reservados).
- Frontend: `MemberDirectoryPage` oculta Teléfono y Dirección cuando `contactEmailOnly`. La demo ya mostraba el correo.
- Pruebas: `MemberProfilePrivacyTests` (2 nuevas) y `MemberDirectoryLoadedMember.test.tsx`.
- Decisión del Sponsor implícita: solo el correo (no teléfono ni dirección). Si quiere más datos, es otro cambio.
