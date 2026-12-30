# Biblioteca física: avisos de préstamo también por correo (30-12-2026) — Issue #1323

**Pedido del Sponsor (30-12-2026 12:38):** el software ya envía correos; aprovecharlo para las notificaciones de la Biblioteca física.
**Decisión del Sponsor (12:42):** el historial de préstamos con nombre se conserva por ahora sin límite («histórico»); más adelante el Bibliotecario podrá parametrizar cuánto se conserva (Ley 21.719). Aún no se construye ese parámetro.

## Qué hace
- Los avisos de préstamo (listo para retirar, préstamo, vence pronto, vence hoy, atraso, pedido vencido) siguen yendo a la bandeja y ahora también al **correo registrado del Hermano**, una sola vez por aviso.
- Parámetro nuevo en «Parámetros» de la Mesa de préstamos: «Enviar los avisos también al correo del Hermano» (activo por defecto; migración aditiva `20261230160000_AddPhysicalLoanEmailNotices`, columna `EmailNotices`).
- `PhysicalLoanMailWorker` (cada 5 min) envía las entregas de correo en cola **solo de esta plantilla** (`physical_library.loan`) con el correo del sistema (Google SMTP de «Parámetros del sistema»). Si ese correo no está configurado, los avisos quedan en cola y se reintenta. Hasta 5 intentos (espera de 15 a 60 min); luego quedan como `dead_letter`. No se registra el correo ni el detalle del servidor.
- El texto lleva la firma «Biblioteca física de nuestra Orden · Proyecto Centenario» y aclara que es un aviso automático.

## Importante
El canal de correo de las notificaciones solo dejaba entregas en cola: no existía un despachador general. Este worker **no despacha otros avisos** (ceremonias, soporte), para no enviar correos viejos de golpe. Extenderlo a otras plantillas es una decisión aparte.

## Verificación
Pruebas `PhysicalLoanMailTests` (reglas puras), Biblioteca física (42), vitest, tsc y lint. El envío real depende del correo del sistema en QA.

## Para el corte a QA
Una migración aditiva más: `AddPhysicalLoanEmailNotices` (después de las tres de la Biblioteca física).
