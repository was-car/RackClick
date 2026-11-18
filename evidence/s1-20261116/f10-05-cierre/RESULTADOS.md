# F-10.05 · revisión conjunta de política y administración MFA

16.11.2026 · **Cerrado técnicamente con revisión independiente favorable.** Fecha del informe según el cliente. Se conservan los recibos y fechas originales del12.11; no se atribuyen esas ejecuciones al16.11.

## Criterio contrastado

Panel y servidor administran el factor propio y los métodos de otra persona conforme a la decisión confirmada:45días para lectores, técnicos y administradores de clientes; altas desde creación, cuentas anteriores desde activación persistida. La exención propia del administrador global depende de ambas capacidades globales. Desactivar no reinicia el plazo ni cancela un reenrolamiento pendiente.

Los pasos34–37 cubren acciones, autoridad, reautenticación, revisión/idempotencia/auditoría, último administrador, revocación de sesiones/desafíos, concesiones sin elevar sesiones password-only, concurrencia/rollback, transición y rutas de autenticación. Se conserva la GUI aprobada, sus idiomas EN/DE/ES y los nombres de usuario sin traducir. La [matriz](MATRIZ-CIERRE.md) vincula cada condición con código, casos y límites.

## Qué se ha verificado ahora

La nueva comprobación de lectura `audit.py` contrasta26fuentes distintas de los manifiestos de los cuatro bloques,48SQL con el artefacto Quality,14referencias previas distintas, cuatro dictámenes sellados y los TRX reales con sus contadores/casos/hashes. Comprueba ausencia de diff de producto/SQL/frontend/herramientas desde la base25c6226 y preservación de QA180. No lee credenciales, transcripciones ni binlogs.

Los binarios actuales conservan servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, pruebas `3ed633483a1da58ab7b092e7555ea40711888c5e26787a4e20e5ffe7edfc84f6` y frontend `03537b7f59e0d71ef83f45401a95377578f716ce26030ab9ff6086570c017ef4`. No se compiló ni implementó producto. El primer intento del auxiliar privado de integridad tuvo un error de sintaxis Python al usar `pass` como palabra clave de un diccionario; se corrigió antes de cualquier comprobación/escritura. No es prueba fallida de producto.

### Pruebas reutilizadas, sin doble cómputo

| Evidencia conservada | Resultado registrado | Cómo se cuenta |
|---|---|---|
| Regresión del paso37 |44/44PG,0omitidos | Incluye administración, transición, exigibilidad, HTTP, recuperación restringida y último administrador. |
| Concurrencia del paso35 |7casos disjuntos, todosPASS | Se añaden por identidad de caso; los otros26de aquella regresión ya están dentro de los44. |
| Unión técnica PostgreSQL |**51casos distintos**, todosPASS | No es una suite51ejecutada hoy ni una suma de24+33+31+44. Los auxiliares/hashes prueban la reutilización por fuente invariante. |
| Adaptador/textos del paso34 |66/66Node,0omitidos | Contadores releídos del log conservado y contrastados con el recibo. |
| GUI del paso34 |1recorrido Edge/Kestrel/PG,8comprobaciones | TRX y fuente del guion conservados; dos intentos previos fallidos siguen documentados. No es otro recorrido hoy. |
| Revisores de34–37 |2/2,7/7,5/5,6/6propios, respectivamente | Repeticiones distintas atribuidas a sus dictámenes, no nuevos casos ni puntos. |

Los otros intentos fallidos de preparación de fixtures se conservan. No se convierten en defectos del producto ni se borran para aparentar una secuencia siempre verde.

## Contenido de la candidata20

Se recalculan los cinco ZIP fijados (bundle, payload, envoltorio nativo, core y transportador online), los tres metadatos de aplicación y sus76archivos de carga —58servidor/18frontend—. Bundle y core contienen las79entradas exactas de distribución. Se comprueban además las relaciones ZIP anidado: bundle dentro de payload, payload dentro del envoltorio nativo y core dentro del online.

Perfil `schema48-admin-data-01`; manifiesto `f7b971f31dd5f424dbce35c9c18a4c6c75c8968f31d10c5df8bbfe215e5b8a53`. El contenido que lleva la candidata es el mismo servidor/frontend contrastado por F-10. La [integridad](INTEGRIDAD.json) conserva rutas, tamaños, hashes y relaciones; no se necesita extraer ni ejecutar el instalador.

**Integración en candidata significa aquí contenido de artefacto20 coherente y completo para este módulo.** No significa New20 ejecutado, reinicio nativo, Restore48, adopción de servidor ni autorización para actualizar D. El recibo de empaquetado conserva `installed=false` y `adopted=false`; el documento de publicación declara que no hubo ensayo nativo20. Esta precisión no altera el alcance operativo pendiente de F-07/F-08/F-09 ni acredita F-11.

## Windows y aceptación manual: atribución y pendientes

- B19 conserva observación nativa tras reinicio de proveedor disponible, política45 y exención global, pero factor `none`; no demuestra TOTP en B ni instalación20. Su frontend difiere del20. Sólo sirve como contexto previo.
- La guía histórica `QA-MFA10-WASCAR.md` registra satisfacción de Wascar al probar su cuenta administrativa en C/edición10. Es aceptación parcial de aquel recorrido; no completa los negativos del criterio actual. No se vuelven a abrir sus instrucciones ni a operar C/D.
- **Aceptación completa de Wascar y operación instalada20 permanecen pendientes.** El ensayo futuro debe usar el laboratorio que corresponda, conservando D: New20, arranque/reinicio/HTTPS con proveedor real y revisión manual del comportamiento actual, sin atribuir al usuario casillas que no haya confirmado. No modificar el reloj ni las cuentas de D para simular45días.
- La recuperación de pérdida de claves, portabilidad/custodia externa, instalación/Restore48 y endurecimiento F-11 conservan sus propios criterios y responsables. El cierre de F-10 no los sustituye.

En esta tanda no se accedió a VM, servicios, cuentas instaladas ni bases de datos. Los ensayos previos de HTTP usan DI/material sintético donde así se declaró; no se convierten en pruebas nuevas de DPAPI, token SCM o TLS nativo.

## Conciliación final

Tras revisión conjunta favorable se acredita únicamente F-10.05 pending→done con su1/2existente:2447/84→2489/84, **29,13→29,63/100 del cierre restante**. No es porcentaje global del producto. Hitos conciliados de F-10: definición, implementación, pruebas, revisión y contenido integrado en candidata20 `done`; aceptación del objetivo `pending`, con límites operativos anteriores explícitos.

Los hitos no añaden puntos. Baselinev4,53resultados,280checkpoints,100puntos, IDs, pesos, decisiones y demás tareas se conservan. Sin commits, push, publicación ni adopción. Próximo paso numerado:39/F-11.01, según el plan estable.

[Plan](../../../docs/PLAN-F1005-CIERRE-MFA.md) · [matriz](MATRIZ-CIERRE.md) · [reutilización](REUTILIZACION.json) · [integridad](INTEGRIDAD.json).
