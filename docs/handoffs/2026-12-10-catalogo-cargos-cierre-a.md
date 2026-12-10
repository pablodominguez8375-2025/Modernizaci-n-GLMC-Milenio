# Cierre A — catálogo dinámico de cargos

Este frente da continuidad al issue #1140 y al PR #1139.

## Alcance

- El preflight de `CargosVigentes.csv` usa el catálogo activo persistido, incluyendo cargos adjuntos creados por la administración.
- Preview y apply consultan el mismo conjunto de códigos activos para evitar que un cargo pase la vista previa y falle al aplicar, o al revés.
- El endpoint de catálogo valida campos, protege cargos base contra desactivación, tolera la carrera de códigos duplicados y registra creación, edición y desactivación en auditoría.

La asignación de cargos a hermanos y la exportación CSV permanecen como frentes posteriores del issue #1140; este PR no las presenta como terminadas.
