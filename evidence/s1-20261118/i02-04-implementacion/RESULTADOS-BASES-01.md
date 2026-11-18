# I-02.04 · Primera tanda de implementación

18.11.2026. **Primera tanda aceptada por revisión independiente. I-02.04 sigue en ejecución, sin crédito.**

## Implementado y ejecutado

1. `InventoryCompensationEffects`: catálogo cerrado de33órdenes y12tipos de efecto, con capacidad distinta para Undo/Redo de creación/borrado de entidades. C20 y valores enum desconocidos fallan cerrado; grupos/conexiones siguen edit. Es metadata, no una concesión de autorización.
2. `CompensationEvidenceTransport`: transporte incremental de una sección, contexto, partes≤65536, hash/raíz pública con encuadre inequívoco y UTF8 estricto con Decoder del runtime. Sin buffer global ni techo8MiB; el foco grande genera más de8MiB sin agregarlos. No valida filas JSON ni la completitud de las12secciones.
3. `CompensationEvidenceStore` y SQL de componente: partes/manifiesto en transacción Npgsql del llamador, savepoint propio, relectura validada antes de retornar y rollback propio ante fallo/cancelación. PK/FK/completitud diferidas, checksum SHA256 de bytea en PostgreSQL; rol de ejecución SELECT/INSERT sin owner/DDL. El caller aún debe confirmar su transacción; retornar manifiesto no es confirmar un guardado al cliente.

Ver [fuentes y binarios medidos](FUENTES-BASES-01.json) y [ejecuciones sanitizadas](EJECUCIONES-BASES-01.json).

- Build final0errores/advertencias, SDK10.0.401 fijado.
- **163 pruebas unitarias PASS**,0fallos/omitidas:55perfiles y108transporte.
- **9 pruebas PASS en PostgreSQL17.11 real**,0fallos/omitidas: persistencia/visibilidad tras commit, scope/contexto, fallos/cancelación con savepoint, destino existente preservado, permisos runtime y rechazo al commit de manifiesto incompleto.
- Clusters nuevos propios detenidos; sin tocar servicios o instalaciones existentes.

## Rojo, correcciones y atribución

Los159focos iniciales fallaron por NotImplementedException de los stubs; cuatro negativos adicionales de enum desconocido fallaron después por el mismo motivo. En PG, el rojo válido tuvo ocho fallos por stub y uno porque el DDL mínimo no rechazaba un manifiesto sin partes. Tras implementar pasan los172focos de ambos grupos.

Dos intentos anteriores fueron preparación fallida, no rojo válido:7errores del analizador xUnit por tokens de cancelación en fixtures, y un primer PG con9errores23502 por resource_id obligatorio omitido en el fixture de auditoría. Se conservaron y se corrigieron los fixtures antes de medir el rojo útil. No se cambió producto para acomodar una expectativa errónea de esos intentos.

Codex coordinó builds/pruebas y almacenamiento; dos agentes backend escribieron exclusivamente perfiles y transporte con sus pruebas. El revisor final es otra persona/agente y registra sus controles propios; los resultados del autor no se presentan como ejecución del revisor. Logs/binlogs y conexiones/credenciales de laboratorio permanecen privados en `.local/`.

## Límites y trabajo que continúa

El SQL está en `database/components/`, fuera del migrador48 y de la copia de SQL del instalador. No se ha asignado una nueva versión de esquema de producto ni se ha instalado este componente. Las partes verificadas no constituyen por sí solas una evidencia de inventario válida: faltan productor/lector semántico de filas, raíz de todas las secciones, anclas, guardas y autorización/causalidad reales.

También siguen pendientes en55: metadatos autorizantes, preview/ACK/consentimiento y epoch, digest/journal, nuevas inversas V02/V05–V08, Rehacer y resto del catálogo33/8, DTO/transporte/API.56integrará GUI/manual y pruebas del alcance,57su revisión/cierre. No se declara ninguna de esas inversas disponible ni se cuenta un rechazo como implementación.

Se preservan227archivos de evidencia previa, las644/656fuentes anteriores y la candidata congelada48/paquetes. Hay siete archivos de código/prueba/SQL nuevos, ningún fuente anterior sustituido. D/VM, endpoint/migrador/dependencias/cuentas/servicios/certificados/QA y resultados personales se conservan. Sin commits, push o publicación.

**Contabilidad:** I-02.04 pasa a in_progress, no done; crédito0. El índice sigue **1447/42 =34,45/100**,77done/202pending/1in_progress. Hitos del resultadoI02 intactos,12resultados técnicos completos. No porcentaje global nuevo, aceptación o cierre de55.

[Dictamen independiente](review/DICTAMEN.md). Sus controles se registran aparte de los172focos del autor; no son ejecución universal o cierre55.
