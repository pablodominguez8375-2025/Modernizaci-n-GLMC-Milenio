# Máster registra, edita y asigna «Cargos de la Orden» (31-dic-2026)
Pedido del Sponsor: «El Master también puede asignar cargos de la orden… Editar y asignar».
El servidor ya autoriza al Máster (`CanEditOrderOffices`). La pantalla exigía además la vista `secretariat`; ahora el Máster (`canBootstrapInstitutional`) queda exento de esa condición en `App.tsx` (`canOrderOffices`). Sin cambios de servidor ni migraciones.
