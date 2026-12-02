# I-05 · pasos66–71 · conexiones, reconexión y cables

Plan01.12.2026. Ejecución por tandas con verificación y revisión independiente; continuar la implementación existente, sin otro piloto o rediseño.

**Especificación:** I-05 congelado en PLAN-CIERRE-RACKCLICK.json; S-15–S-21/S-23 en ACEPTACION.md y CONTRATO-SERVIDOR-v0.1.md. Criterio: todas las variantes prometidas conservan extremos, identidad, atributos, atomicidad y Click-Click, con pruebas/revisión y QA visibles vinculados a versión.

**Arquitectura y herramientas:** candidata completa49 ya verificada en I03/I04 (77archivos), arneses Windows/Edge/CDP existentes, PostgreSQL17.11 nuevo, runtime separado sin DDL. Npgsql y GUI existentes; no dependencias nuevas. Reutilizar el worktree identificado .local/github-installable-20261112/worktree y laboratorios .local propios. D y todas las VM se conservan; sin instalación, commits o publicación.

## Tareas y dependencias

- [x] **66 / I-05.01.** Conciliar pruebasAPI, grupos/roles, lote57 y topología anterior. Nuevo foco GUI de Click-Click local/cross-rack/sala, reserved sin/con confirmación y origen revalidado; comprobar caras/IDs reales y ámbitos, persistencia y rechazos sin subconjunto.
- [x] **67 / I-05.02.** En el mismo foco, reconexión cancelada, ocupado/disabled/faulty/reserved/ajeno; conservar UUID/color/nota/patch y extremo previo ante rechazo. Positivo reservado confirmado en transacción única. Cancelación sin comando.
- [x] **68 / I-05.03.** Dos sesiones editan desde GUI el mismo destino. Controlar el orden de envío para observar un éxito y conflicto explicado; conservar intención/borrador sin duplicación ni pérdida. Aprovechar carrera API existente para la competencia real de transacciones; no presentar el orden GUI controlado como simultaneidad del kernel.
- [x] **69 / I-05.04.** Foco independiente de color manual frente automático/paleta y notas/labels literales en UI e informes pertinentes EN/DE/ES. Comparar IDs/extremos y persistencia, otra cuenta y recarga/reinicio. Atribuir exactamente los informes ejecutados.
- [x] **70 / I-05.05.** Corregir sólo fallos de producto reproducidos (test antes de cambiar). Fallos de expectativas/observador quedan separados y conservados. Reutilizar lote57/edición58 sobre candidata final sólo donde afecten, sin suites completas duplicadas. Registrar build reutilizado, revisión y guiones visibles con disponibilidad real.
- [x] **71 / I-05.06.** Revisor distinto contrasta cada checkpoint, fuentes/recibos, conservación y criterio completo. Sólo aplicar los seis créditos tras dictamen suficiente. Actualizar continuidad/changelog, guías, ledger/configuración y generadores; secretos/manifiestos y conservación final. Aceptación manual/adopción e integración instalada49 siguen con su propio estado.

Interfaces:66/67/68 consumen el mismo snapshot/IDs y APIdecomandos pero cada foco usa laboratorio propio;69 es independiente.70 reúne recibos/pines,71 sólo acredita trabajo probado. No editar arneses históricos ni retirar sus aserciones. Los tests nuevos de comportamiento existente pueden pasar inicialmente; no inventar fase roja. Si aparece un fallo, aplicar diagnóstico sistemático y una corrección mínima con negativo reproducido.

## Archivos propios y revisión

Nuevos test_i05_connections_gui.py/browser-i05-connections.mjs para66–68; test_i05_cable_literal_gui.py/browser-i05-cable-literal.mjs para69; adaptador nuevo de57/58 si el entorno49 lo exige. Documentación y evidencia en docs/PASOS-066-071-CIERRE-CONEXIONES.md y evidence/s1-20261201/i05-066-071/. Revisor dueño sólo de review/; coordinación conserva ledger/QAcatálogo.

Foco: origen reservado que cambia antes del segundo clic; cancelar no hace POST; ocupado no sustituye cable; extremos reales cross-rack/sala sin cruce de cliente; conflicto conserva intención y permite revisión explícita; color elegido no reemplazado por automático; HTML/Unicode como datos también en informes. No afirmar prueba física táctil o seguridad de hardware por SVG/fixture.

## Investigación antes de implementar

Reutilizar contratos y evidencia55–59, I03/I04 actuales y fuentes existentes. Documentación oficial consultada01.12.2026: PostgreSQL17, Explicit Locking (https://www.postgresql.org/docs/17/explicit-locking.html), bloqueos incompatibles serializan escrituras; MDN If-Match (https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/If-Match), una precondición no satisfecha retorna412 y evita actualizaciones perdidas. Se mantiene la implementación existente y se prueban sus resultados: no se añade biblioteca/licencia/dependencia ni se cambia versión. La documentación no acredita que el producto implemente correctamente esas garantías; lo verifican los focos de esta tanda.

Cierre técnico01.12.2026:66–71 acreditados tras revisión distinta, con límites y QA local visibles; aceptación final/instalación pendientes.
