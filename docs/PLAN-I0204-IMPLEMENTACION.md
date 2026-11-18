> Actualización18.11.2026: implementación backend55 completada; ver [cierre](PASO-055-IMPLEMENTACION-REHACER.md). Los apartados iniciales de componentes son históricos. GUI/manual56 y entrega49 Windows siguen pendientes.

# I-02.04 · Implementación del alcance pendiente

18.11.2026. Estado: implementación backend completada; GUI/manual56 y entrega49 Windows pendientes. El punto55 no se da por terminado con componentes aislados ni se recorta el catálogo33/8. D y las demás instalaciones se conservan.

**Especificación:** contratos52/53/54 y matriz de guardas, sin redefinir sus permisos, revisiones, reservas o causalidad. Reutilizar fixtures nativas PG17, Npgsql directo, runtime restringido y los tests v1. SDK10.0.401 fijado, sin dependencias nuevas, binlogs privados por invocación, sin commits/push.

**Arquitectura:** separar transporte de evidencia (integridad de una sección) de semántica de filas, almacenamiento transaccional, consentimiento/autoridad y aplicación de inversas. Un hash/UTF8 válido no prueba la identidad de una fila ni autoriza restauración. Estado del emisor, journal y metadatos causales se validan en servidor; no snapshots del navegador.

## Primera tanda: bases reutilizables

- [x] Transporte incremental de secciones, partes≤65536, contexto/digests, UTF8 estricto y sin límite heredado8MiB. Pruebas previas al código y tamaños grandes generados sin agregado global.
- [x] Catálogo cerrado33 y perfiles de efecto: capacidad según Undo/Redo; C20 exige resolver causalidad, no supone edit.
- [x] Almacén Npgsql con savepoint propio, publicación de manifiesto después de partes, FK/completitud diferidas y rol SELECT/INSERT. DDL de componente en `database/components/`, todavía fuera del migrador/instalador; ensayo explícito en DB nueva.
- [x] Revisión distinta y registro de los límites de estos componentes. No equivalen a evidencia completa v2 ni nuevas inversas disponibles.

## Continuación obligatoria del mismo punto55

- [x] Productores server-owned de evidencia completa por comando/variante, con anclas, perfiles de filas, manifiesto raíz entre secciones y adaptación v1; registrar migración aditiva sólo al integrar el camino completo.
- [x] Metadatos causales/autorizantes por operación, digest versionado y protocolo de locks antes de cliente; conservar replay v1 y autorización antes de replay nuevo.
- [x] Preview/ACK/consentimiento servidor con TTL, epoch, conjunto exacto de reservados, consumo/recibo/auditoría atómicos y cancelación/incertidumbre sin secretos en journal.
- [x] Inversas de puertos y grupos pendientes V02/V05–V08, sin normalizar filas/alias/decimales ni dividir un mixto.
- [x] Rehacer y cadenas tipadas propias de todas las variantes admitidas, sin invertir un recibo arbitrario o saltarse revisiones.
- [x] Inversas restantes de entidades/jerarquía/movimientos/órdenes/duplicados/perfiles/plantillas, con capacidad según efecto, subgrafo exacto y ocupación actual.
- [x] Inversas de cables/lotes/reconexión/metadatos, con dos extremos exactos, reservas y sin desplazar terceros.
- [x] DTO/transporte/OpenAPI y controles de tamaño por tipo, sin ampliar indiscriminadamente los límites de otros comandos; comprobar los3072/9216IDs contractuales.
- [x] Regresión v1 y pruebas específicas de persistencia, permisos, conflictos, replay/rollback/concurrencia por familia antes de dar implementación por completa;56 amplía integración GUI/manual y57 revisa el cierre global.

Cada tanda debe registrar archivos propios, rojo/verde real y revisión, manteniendo pendientes explícitos. El crédito5/12 del punto55 sólo procede al cumplir su alcance; aquí no se concede crédito fraccionado por contar clases, pruebas o variantes.

Primera tanda revisada: [dictamen](../evidence/s1-20261118/i02-04-implementacion/review/DICTAMEN.md). Sólo bases de transporte/efectos/almacén; las tareas de integración siguientes permanecen abiertas y el punto55 no recibe crédito.

Segunda tanda revisada: [perfiles y raíz documental](PLAN-I0204-SEMANTICA-02.md) y [resultados](../evidence/s1-20261118/i02-04-semantica/RESULTADOS.md). Reconocedor de una fila48 y verificador documental de doce secciones; todavía separados y sin productor/lector semántico en flujo, relaciones o persistencia de raíz. Las casillas de continuación siguen abiertas y no hay crédito adicional.
