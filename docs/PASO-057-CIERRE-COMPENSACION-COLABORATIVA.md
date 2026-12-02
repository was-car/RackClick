# Paso 57 · cierre de compensación colaborativa y Rehacer

19.11.2026. Expediente técnico I-02.06 en fuentes49/laboratorio. Estado formal y dictamen: [resultados](../evidence/s1-20261119/i02-06-cierre/RESULTADOS.md). Se conserva D. InstaladorWindows49 y aceptación/adopción de Wascar pendientes; no confundir con WindowsOnline20/esquema48.

## Tabla completa actual

Todos los comandos y variantes siguientes tienen originales/Undo/Redo positivos y QA automatizada real de navegador reutilizados de55/56, y un negativo nuevo de cambio ajeno por cada dirección. Los82rechazos412 sólo prueban protección de cambios ajenos; no sustituyen los positivos. La tabla de52 y la matriz de54 son baselines históricos inmutables, no el estado actual.

| ID | Comando / variante | Fuentes49 | Windows48: ampliación | Cambio ajeno Undo/Redo |
|---|---|---|---|---|
| C01 | `building.create` | Soportado/probado | No instalada | PASS / PASS |
| C02 | `building.delete` | Soportado/probado | No instalada | PASS / PASS |
| C03 | `building.update` | Soportado/probado | No instalada | PASS / PASS |
| C04 | `connections.create` | Soportado/probado | No instalada | PASS / PASS |
| C05 | `connections.createBatch` | Soportado/probado | No instalada | PASS / PASS |
| C06 | `connections.disconnect` | Soportado/probado | No instalada | PASS / PASS |
| C07 | `connections.reconnect` | Soportado/probado | No instalada | PASS / PASS |
| C08 | `connections.update` | Soportado/probado | No instalada | PASS / PASS |
| C09 | `device.create` | Soportado/probado | No instalada | PASS / PASS |
| C10 | `device.createFromCatalog` | Soportado/probado | No instalada | PASS / PASS |
| C11 | `device.createFromPrivateTemplate` | Soportado/probado | No instalada | PASS / PASS |
| C12 | `device.createFromSharedTemplate` | Soportado/probado | No instalada | PASS / PASS |
| C13 | `device.createHardware` | Soportado/probado | No instalada | PASS / PASS |
| C14 | `device.delete` | Soportado/probado | No instalada | PASS / PASS |
| C15 | `device.editPortGroups` | Soportado/probado | No instalada | PASS / PASS |
| C16 | `device.move` | Soportado/probado | No instalada | PASS / PASS |
| C17 | `device.reorder` | Soportado/probado | No instalada | PASS / PASS |
| C18 | `device.update` | Soportado/probado | No instalada | PASS / PASS |
| C19 | `devices.delete` | Soportado/probado | No instalada | PASS / PASS |
| C20 | `operations.compensate` | Soportado/probado | No instalada | PASS / PASS |
| C21 | `ports.update` | Soportado/probado | No instalada | PASS / PASS |
| C22 | `rack.assignRoom` | Soportado/probado | No instalada | PASS / PASS |
| C23 | `rack.create` | Soportado/probado | No instalada | PASS / PASS |
| C24 | `rack.createHardware` | Soportado/probado | No instalada | PASS / PASS |
| C25 | `rack.delete` | Soportado/probado | No instalada | PASS / PASS |
| C26 | `rack.duplicate` | Soportado/probado | No instalada | PASS / PASS |
| C27 | `rack.update` | Soportado/probado | No instalada | PASS / PASS |
| C28 | `room.create` | Soportado/probado | No instalada | PASS / PASS |
| C29 | `room.delete` | Soportado/probado | No instalada | PASS / PASS |
| C30 | `room.update` | Soportado/probado | No instalada | PASS / PASS |
| C31 | `site.create` | Soportado/probado | No instalada | PASS / PASS |
| C32 | `site.delete` | Soportado/probado | No instalada | PASS / PASS |
| C33 | `site.update` | Soportado/probado | No instalada | PASS / PASS |
| V01 | `ports.update · status/label/color/face/poe/watts y alias RJ45 derivado` | Soportado/probado | No instalada | PASS / PASS |
| V02 | `ports.update · powerRole/properties editables según reglas del forward` | Soportado/probado | No instalada | PASS / PASS |
| V03 | `device.editPortGroups · crecimiento puro` | Soportado/probado | No instalada | PASS / PASS |
| V04 | `device.editPortGroups · reducción pura` | Soportado/probado | No instalada | PASS / PASS |
| V05 | `device.editPortGroups · mezcla de altas y bajas` | Soportado/probado | No instalada | PASS / PASS |
| V06 | `device.editPortGroups · renombre/prefijo/orden de grupos o puertos retenidos` | Soportado/probado | No instalada | PASS / PASS |
| V07 | `device.editPortGroups · cambio compatible de tipo/familia permitido por el editor genérico` | Soportado/probado | No instalada | PASS / PASS |
| V08 | `device.editPortGroups · restaurar enlaces sobre extremos actualmente reservados` | Soportado/probado | No instalada | PASS / PASS |

Las referencias exactas por fila, motivos y casosPassed están en [COBERTURA-FINAL-33-8.json](../evidence/s1-20261119/i02-06-cierre/COBERTURA-FINAL-33-8.json). C20 significa la cadena tipada O→U→R→U2/R2, sin invertir recursivamente cualquier recibo.

## Criterios contrastados

- **Tabla soportado/no soportado:** catálogo33/8 sin recorte; límites y motivo explícitos en el JSON. Lecturas, imports/merge, backup/restore y seguridad conservan sus contratos separados.
- **S-14 y S-30 / cambios ajenos:** 82casos nuevos en PostgreSQL17.11, runtime restringido: consentimiento válido, commit real de otroactor, rechazo412 y estado posterior exacto, incluidos recibos/auditoría/consumo.
- **§6 / no snapshot global:** evidencia tipada, revisión/capacidades/locks, identidad, consentimientos nuevos y causalidad; positivos33/8 y pruebas de UUID/corrupción/concurrencia/replay/rollback de55/56 conservadas.
- **QA:** Edge real en55/56, EN/DE/ES y recarga/segunda sesión/persistencia; matriz normal anterior al pequeño delta de errorACK y foco final separados por hashes. No se declara una matrizGUI nueva ni QA manual de Wascar.
- **Integración de entrega:** backend/frontend/SQL49 identificados en fuentes; falta candidataWindows49 completa. Los casos187–189 permanecen planned y los resultados personales no se tocan.

## Reproducción y continuación

Las suites existentes se reproducen con [el guion de55](I02-04-VERIFICACION-REPRODUCIBLE.md). El nuevo caso está en `development/server/tests/RackClick.Quality.Tests/CompensationClosureScopeGuardTests.cs`; con el mismo laboratorio del verificador, el filtro es `FullyQualifiedName~CompensationClosureScopeGuardTests`. El detalle de adaptación de rutas/filtro, SDK, pins y salidas está en el recibo de82casos. Los binlogs/conexiones quedan privados. Ningún comando se dirige a D o una base existente.

[Manual EN/DE/ES](MANUAL-DESHACER-REHACER-49.md) · [revisión independiente](../evidence/s1-20261119/i02-06-cierre/review/DICTAMEN-FINAL.md). Siguiente subpaso del plan:58/I-03.01; empaquetado/ensayo49 y adopción conservan su trabajo pendiente.

Estado formal: I-02.06 done tras revisión independiente favorable; cierre restante2999/84=35,70/100. IntegraciónWindows49 y aceptación de Wascar pendientes.
