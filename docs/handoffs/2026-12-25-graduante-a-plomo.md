# Graduante a plomo con el Tesoro del Taller (25-dic-2026)

Reglamento Art. 3.2 a: para ser propuesto a Aumento de Salario o Exaltación el graduante debe estar **a plomo con el Tesoro de la Logia**. Decisión del Sponsor: «a plomo» = al día en las cuotas del Taller. Antes solo se verificaba el Taller con Gran Tesorería; no se miraba al hermano.

## Qué hace
- Nuevo requisito `graduate_treasury_standing` («Graduante a plomo con el Tesoro del Taller») solo en `wage_increase` y `exaltation`.
- Misma noción de mora que la ficha personal (saldo vencido): cuotas mensuales (`LodgeMemberCharge`) de meses **anteriores al mes en curso** (hora de Chile) con saldo impago, en el Taller de la solicitud. El mes en curso no cuenta; un pago parcial sí deja la cuota vencida.
- Con cuotas vencidas queda **Observado** (corregible pagando) y la solicitud no se puede autorizar (`/autorizar` da 409). Sin graduante identificado (`MemberId` nulo) también queda Observado.
- Lo leen `GET /elegibilidad`, `POST /autorizar` (`CeremonyEndpoints.BuildEligibilityContextAsync`) y la matriz de Gran Maestría. Lector: `GraduateDuesStandingReader` (`CountOverduePeriods` es puro y tiene prueba). Política: `CeremonyEligibilityPolicy.Evaluate(..., graduateDues:)`; `null` = no evaluado (compatibilidad).
- Sin migración. Demo: fila aprobada en la solicitud de Aumento de ejemplo (`pmgmApi.ts`). Ficha `solicitar-ceremonia-ascenso`: tip nuevo.

## Límites conocidos
- La bandeja de revisión (`CeremonyReviewQueueEndpoints`) y `CeremonyEligibilityService` no incluyen este requisito (la bandeja tampoco evalúa hoy el avance); la autorización y la elegibilidad sí.
- Una cuota impaga de un hermano cuyo estado institucional no genera cuotas no existe como cargo, por lo tanto no bloquea.
- Iniciación, afiliación e incorporación no lo usan (el graduante aún no es miembro o viene de otro Taller).

Pruebas: `GraduateDuesStandingTests` (unitarias, 10 casos).
