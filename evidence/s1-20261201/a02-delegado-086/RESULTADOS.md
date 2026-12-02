# A02-86 · recorrido delegado a Codex

01.12.2026. **PASS técnico delegado86, con revisión independiente favorable y conciliaciónv5 registrada.** Wascar delega la ejecución para no tener que repetir ahora las comprobaciones. No se convierte esa instrucción en aceptación final ni en Pass de sus resultados personales.

## Qué se comprobó ahora

- Candidata51-A01-01:79archivos, esquema51, manifiesto `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618`, DLL `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80`, frontend `edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`. Sin reconstrucción ni modificación de producto, SQL o dependencias.
- PostgreSQL17.11, Windows11 y Edge158.0.4370.45. Laboratorio nuevo aislado con runtime distinto del owner; cinco flags de privilegio y tres derechosDDL falsos, más intentoDDL real rechazado. No se usó el laboratorio manual persistente, VM ni D.
- Recorrido usuario→membresías→efectivos: ambos grupos homónimos, UUID del usuario conservado y cuatro orígenes explícitos de permisos. Cuatro enlaces en ambos sentidos: `u1→cg1→u2→cg1→u1`, comprobando tipo, UUID de destino y foco del selector. El segundo grupo de clientes comparte el mismo cliente pero no tiene orígenes/concesiones; no se infiere herenciaAD.
-17eventos de puntero y7selecciones de teclado por CDP Input en navegador aislado, con visibilidad/hit-test y eventos confiables del navegador. La preparación del login usa el harnessDOM existente; no se atribuye al puntero nativo ni a una sesión manual. Cuatro comprobaciones agrupadas, no cuatro nuevas funciones.
- Cero escrituras administrativas y ocho tablas relacionales exactas tras el recorrido; no se afirma igualdad de todas las tablas de autenticación. Sin excepcionesJS. Laboratorio y servidor detenidos; navegador de prueba cerrado por el harness. Cuatro regresiones anteriores no repetidas.

Recibos: [browser/result.json](browser/result.json), [ruta y entradas](browser/delegated-route.json), [resultado de navegador](browser/browser.json). Fuentes nuevas `browser-a02-delegated-relations.mjs` y `test_a02_delegated_relations_gui.py`; sus hashes y los de las dependencias están en el recibo. Logs y credenciales siguen privados en `.local/`.

## Inspección y atribución

El trabajador ejecutó el foco y abrió las seis capturas; el coordinador también inspeccionó las seis: membresías, efectivos, concesionesu1, cg1con dos orígenes, concesionesu2 y cg2sin relaciones. Se ven nombres literales, UUID distintos, foco verde y concesiones diferentes. No se halló un fallo nuevo de producto en este recorrido.

El intento inicial de Windows Computer Use quedó incompleto: guía y página de login observadas, pero los guards rechazaron la entrada por actividad del usuario. No se completó el login ni se alteró ese guard. El PASS anterior procede del **harness de prueba aislado**, no de ese intento. No se afirma control físico manual, accesibilidad universal ni que Wascar haya ejecutado/aceptado el recorrido. La observaciónP3 de la capturaEN390 de la tanda anterior sigue localizada para aceptación final; este foco es de escritorio y no la convierte en resuelta.

La revisión del runner identifica un límiteP3 de manejo de errores: un fallo tardío después de fijarPASS podría conservar ese campo junto con `failureType`. **El recibo acreditado no contiene `failureType`, tiene salida0 y todos los recursos detenidos.** No se acredita a partir de un recibo contradictorio ni se presenta ese camino excepcional como probado.

## Contabilidad y continuidad

[Conciliaciónv5](../../../docs/CONCILIACION-A02-DELEGACION-V5.md): sólo cambia el actor permitido de86, por delegación expresa. No retira recorrido, homónimos, UUID, ambos sentidos ni revisión. El rebase concede0;86completo con revisión distinta añadiría1/4:45,50→45,75/100del cierre restante.90 y aceptación objetivo A02 permanecen pendientes; no bloquean preparar91/A-03.01, que depende deA-01 y sus productores de auditoría.

La resolución definitiva está en [CIERRE.json](CIERRE.json) y el [dictamen nuevo](review/DICTAMEN.md). [Evidencia anterior](../a02-086-090/RESULTADOS.md) y su SHA256SUMS conservados. Guías/casos/resultados anteriores no se sobrescriben. Sin commits, push, publicación, instalación ni cambio de credenciales de las instalaciones.

Resultado contable definitivo: **183/4=45,75/100del cierre restante**,112done/168pending/0in_progress,18resultados puntuados. Sólo86añade1/4; rebase0;90yaceptaciónobjetivo pendientes. No porcentaje global nuevo.
