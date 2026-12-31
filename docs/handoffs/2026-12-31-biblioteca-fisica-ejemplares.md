# Biblioteca física: varios ejemplares de un mismo título (31-12-2026)

Decisión del Sponsor (09:17, 09:20 y 09:33 CLT): mostrar cuántos quedan, y si quedan 0, cuándo regresa el más próximo; ordenar la espera.

- **Catálogo:** «2 de 3 disponibles» (o «1 disponible» si hay un solo ejemplar). Con 0, debajo: «Vuelve el…» si hay un solo ejemplar, o «El más próximo vuelve el…» si hay varios. Con el plazo vencido: «Debía volver el…», porque esa fecha ya pasó. Si está apartado y aún no se entrega, no hay fecha: «Apartado para un hermano».
- **Detalle:** resumen por biblioteca y la misma cantidad al elegir dónde retirarlo.
- **Mesa de préstamos:** «1.º de 2 en espera», por orden de llegada, para el mismo título y biblioteca. Saltarse el orden pide confirmación, no se impide.
- Servidor: `GET /mesa` agrega `queuePosition` y `queueSize`. Sin migraciones.
