# Biblioteca física, parte 2: préstamos (#1323)

**Decisión del Sponsor (30-12-2026):** partir con 30 días, 1 renovación de 15 días y máximo 2 libros; el Bibliotecario puede cambiarlo después.

## Qué hace
- **Q:.H:.**: «Pedir este libro» y menú «Mis libros» (pedidos, plazo, «Pedir más días», «Anular pedido»).
- **Bibliotecario**: «Mesa de préstamos» (Prestar, Devolver, Renovar, pedidos, apartados) y «Parámetros»; reportes «En préstamo» y «Últimos préstamos».
- **Avisos internos**: listo para retirar, préstamo, vencimiento próximo, día de vencimiento, atraso y 7 días de atraso. Una vez por etapa. No hay envío por correo.
- Un apartado que nadie retira se libera solo.

## Reglas en el servidor
- Valores iniciales: 30 / 15 / 1 / 2 libros / aviso 3 días antes / 7 días para retirar / atraso bloquea. Fila única `physical_loan_settings`.
- Un ejemplar tiene un solo préstamo abierto (índice único parcial y bloqueo por fila). El grado y la membresía se validan al pedir y al entregar.
- El catálogo muestra disponibilidad y fecha, **nunca quién tiene el libro**. Solo el Bibliotecario ve nombres.
- Un libro prestado o apartado no se puede dar de baja.

## Migraciones (aditivas)
`20261230150000_AddPhysicalLoans` (PmgmDbContext) y `20261230151000_AddPhysicalLoanNotification` (NotificationDbContext).

## Pendiente
- QA glmdch no está actualizado con la Biblioteca física (partes 1 y 2).
- Por decidir: tiempo de conservación del historial con nombre (Ley 21.719), correo, retiros con libros pendientes, conteo físico.
- Probar una etiqueta impresa con un lector físico.
