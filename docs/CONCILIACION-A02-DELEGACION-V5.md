# A-02 · ejecución delegada del paso86 · conciliación v5

01.12.2026. Wascar pregunta: «Podemos continuar sin hacer estas pruebas, o mas bien, podrías hacerlas tu mismo?». Se adopta su segunda opción: Codex realiza el recorrido y documenta sus resultados, reutilizando la evidencia válida. No se le exige a Wascar repetir ahora los controles técnicos. La instrucción no declara aceptación de resultados todavía no presentados.

## Cambio limitado

El texto congelado de A-02.01 reservaba la ejecución a Wascar. Para reconocer su delegación sin cambiar silenciosamente el criterio, la revisión v5 sustituye sólo el actor:

- v4: «Wascar recorre usuario→pertenencias→efectivos y grupo→miembros/concesiones; ambas clases de grupo, homónimos y varios padres explícitos sin herencia AD.»
- v5: «Wascar o Codex por delegación expresa de Wascar recorre usuario→pertenencias→efectivos y grupo→miembros/concesiones; ambas clases de grupo, homónimos y varios padres explícitos sin herencia AD.»

Se conservan recorrido, peso1/4, relaciones explícitas, ambos tipos y sentidos, homónimos, UUID y revisión distinta. Otros279subpasos, otras52tareas, pesos, áreas, dependencias, títulos, criterios y cierre final permanecen iguales. La baseline cambia de `RC-CIERRE-20261112-v4` a `RC-CIERRE-20261201-v5`; la copia v4 y sus hashes se guardan **en la evidencia nueva**, sin añadir archivos a la evidencia anterior sellada.

El rebase no concede puntos. Sólo una ejecución completa atribuida a la candidata y una revisión independiente favorable permitirán acreditar86. Los87–89 ya acreditados no vuelven a sumar.90 y `target_acceptance` de A-02 siguen pendientes: Codex no marca la casilla de Wascar ni crea un Pass en sus resultados personales. No se adopta producto ni despliegue. Esta conciliación no modifica las reglas de aceptación de otras tareas.

## Método y atribución

Se reutilizan candidata51-A01-01 y las pruebas actuales de A-01/A-02. El intento de control nativo Windows permitió observar guía y página de login local, pero el guard de entrada rechazó los clics por actividad del usuario. No se declara login ni recorrido nativo completado; no se deshabilita ese guard ni se interfiere con la actividad de Wascar.

El foco dedicado usa el harness de pruebas Edge/CDP ya presente, un navegador de prueba aislado y PostgreSQL nuevo con owner/runtime distintos. Es automatización de pruebas por protocolo más inspección de capturas, **no una sesión manual de Wascar ni control nativo Computer Use**. Los recibos identifican fuente ejecutada, método de clic/teclas, destino UUID, foco, candidata, entorno y parada del laboratorio. No se trasladan credenciales ni sesiones a D o a las VM.

Investigación proporcional: se reutilizan el fixture relacional, soporte CDP y verificaciones ya contrastadas; guías oficiales WHATWG de controles y Web Interface Guidelines consultadas en la tanda anterior. No se copia una biblioteca nueva ni se cambia versión/dependencia. Los enlaces y sus relaciones se comprueban en el producto existente, sin rediseñar administración como AD.

## Contabilidad condicionada a la evidencia

Antes:91/2=45,50/100,111done/168pending/1in_progress. Si se completa86 bajo v5:183/4=45,75/100,112done/168pending/0in_progress;18resultados puntuados completos.53tareas/50puntuadas/280subpasos/100puntos. El incremento sería1/4, no un porcentaje global nuevo del producto.

El resultado real, el dictamen y la decisión contable definitiva quedan en [evidencia nueva](../evidence/s1-20261201/a02-delegado-086/RESULTADOS.md). La [evidencia A02 anterior](../evidence/s1-20261201/a02-086-090/RESULTADOS.md) conserva su atribución original y permanece sellada.
