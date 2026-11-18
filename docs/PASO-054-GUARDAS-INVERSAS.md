# Paso 54 · I-02.03 · Guardas por inversa

18.11.2026. **I-02.03 concretado y revisado independientemente; implementación pendiente.**

Se concreta el criterio «Por cada inversa incluida: comparar after completo/estado actual, identidad, revisión, autorización y locks; no UPSERT ni desplazar cables actuales». La separación de52/53 sitúa aquí el protocolo contrastado y en55 su implementación pendiente. No se afirma que una tabla demuestre ejecución de nuevas inversas.

- [Matriz completa](MATRIZ-GUARDAS-INVERSAS-I02.json): las33órdenes/8variantes conservadas, estado actual y guardas por efecto en ambas direcciones. Incluye permisos distintos para borrar/restaurar entidades, grupos con read+edit y enlaces de borde/ocupaciones/montajes.
- [Protocolo concreto](CONTRATO-GUARDAS-INVERSAS-I02.md):12guardas, igualdad de filas/conjuntos completos y ausencia/identidades; secuencia transaccional compatible con permisos/replay/locks/TTL; noUPSERT, cascade ajeno, liberación de reservas ni desplazamiento de otro cable.
- [Evidencia](../evidence/s1-20261118/i02-03-guardas/RESULTADOS.md): contraste de código y prueba previa atribuida, cálculo de límites de transporte, investigación primaria y revisión separada.

Se distingue el camino actual de V01/V03/V04 del nuevo: systemhaus SHARE antes de cliente, evidencia v2, consentimiento, adaptador, DTO y digests son obligaciones de implementación, no funciones activadas aquí. Los límites de memoria/HTTP no excluyen silenciosamente los3072puertos o9216IDs de reserva del contrato.

D, todas las VM, fuentes, DB/SQL, paquetes, catálogo/guías QA y resultados personales se conservan. No build, nuevas pruebas de producto, instalación o publicación por54.

Con revisión favorable se acredita I-02.03 done con peso fijo5/12: **953/28→1447/42 =34,04→34,45/100 del cierre restante**, 77done/203pending. Hitos sin cambios (sólo definición done),12resultados técnicos completos. No aceptación de Wascar, cierre deI02 o porcentaje global nuevo.

Siguiente: **55/I-02.04**, implementar el alcance contractual pendiente sin recorte. Pruebas/integración GUI/manual y revisión conjunta permanecen en56–57.

[Revisión independiente](../evidence/s1-20261118/i02-03-guardas/review/DICTAMEN.md). Sólo protocolo I-02.03; no nuevas inversas, ejecución de producto o aceptación de I02 completo.
