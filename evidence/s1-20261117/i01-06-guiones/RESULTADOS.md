# I-01.06 · Resultados de autor · 17.11.2026

**Revisión independiente favorable.** Criterio literal: «Añadir guiones por botón/campo, habilitados sólo en candidata seleccionada real; conservar resultados.»

## Cambios

- `tools/windows/qa_guide.py`: medición de sólo lectura de la aplicación seleccionada y compuerta `inventoryGroupUndoGui`, específica de QA112–117. No cambia las compuertas históricas, el almacenamiento JS o la selección local.
- `tools/tests/test_qa_group_guide.py`:18 pruebas nuevas; la suite anterior de35 permanece idéntica.
- `docs/QA-CASOS-WASCAR.json`: revisión, seis guiones existentes y registro exacto de candidata;180casos restantes y sus metadatos intactos. Sin IDs nuevos, ni peso adicional.
- Guías manual/RC9 regeneradas por contexto de cada árbol; documentos de plan, guion y paso50. No fuentes de aplicación/SQL/locks o binarios nuevos.

## Ejecuciones

| Prueba | Resultado / alcance |
|---|---|
| Rojo sobre herramienta anterior |17tests:1fallo y17errores (un test tiene dos subcasos). La función nueva aún no existe y `inventoryGroupUndoGui` no es admitida; no se presenta como defecto de producto previo. |
| Verde final Python |53/53, sin fallos/omisiones:18nuevas+35existentes. `python -X utf8 -B -m unittest tools.tests.test_qa_group_guide tools.tests.test_qa_guide -v`. El verde previo de52 se conserva como histórico anterior a la revisión. |
| Corrección de revisión |El revisor reprodujo una medición mezclando dos versiones del manifiesto. Negativo propio añadido falla antes (`True is not false`) y pasa después. Análisis y SHA256 ahora parten del mismo buffer. [Corrección](CORRECCION-MANIFIESTO.md). |
| Sensibilidad en copias privadas finales |Declaraciones sin medición:11fallos; ignorar reparse:2; omitir hashes de payload:1. Todas detectadas, fuente real nunca modificada durante las mutaciones. [MUTACIONES.json](MUTACIONES.json). |
| Selección con bytes reales |Copia completa F12-48-01, manifiesto revisado y76payloads; seis guiones disponibles. Al retirar SQL014, alterar CSS, añadir DLL o declarar otra DLL, seis no disponibles. Copias restauradas y contrastadas al acabar. [CANDIDATA-GUIA.json](CANDIDATA-GUIA.json). |
| Edge Windows/CDP |1recorrido final,8bloques PASS,0excepcionesJS. Perfil y notas sintéticos. Notas/registro exactos tras cambio real del hash de QA112 y disponibilidad; exportar/importar, casos retirados, importación inválida, versiones, separación manual/RC9 y recarga file://. [EDGE-GUIA.json](EDGE-GUIA.json). |

La copia de selección es un fixture con archivos reales y marcador local de roles sintético, sin servidor/DB ni cuentas reales. No se declara una instalación o manualQA completada. Las cuatro selecciones vigentes (raíz/worktree × manual/RC9) no se cambian y mantienen estos seis casos no disponibles. La herramienta no habilita por tener fuentes, manifiesto autodeclarado o DLL/JS declarados correctos sin medir sus bytes.

## Preparación y límites

Se conserva un primer fallo del arnés Edge al faltar su directorio padre de salida; ocurrió antes de abrir navegador, no es fallo de la guía ni negativo de seguridad. Se creó sólo el padre propio y el recorrido final pasó. La primera captura de preservación encontró guía RC9 ausente en el worktree; se registra esa ausencia y se genera nueva.

La medición ocurre al generar y no retiene archivos después. No es una defensa continua frente a cambios posteriores ni prueba de proceso, DB, listener, permisos actuales o autenticidad remota. Regenerar/confirmar contexto antes de la prueba; fallo de disponibilidad → Bloqueado, nunca Pass automático. Se valida la aplicación con su manifiesto pinado; no se valida un instalador ni se exige un paquete nuevo.

El marcador `ready` no prueba cuentas vivas; eso se comprueba al abrir el entorno. Las funciones de interrupción/cambio de contexto conservan sus guiones condicionales: si falta preparación, Bloqueado y nota «No ejecutado». La evidencia49 y anteriores se reutiliza con alcance explícito; aquí no se ejecutan PG, producto, MFA, TLS, SCM o VM. Las observaciones históricas de46 (exit1/raícesfalse) siguen intactas.

D y todas las VM no accedidas. Sin resultados/observaciones personales leídos ni autenticaciones. El generador existente carga la configuración local para seleccionar contexto; sólo utiliza campos no sensibles, sin consultar ni publicar valores de conexión o credenciales. Sin servicios, certificados, cuentas, cambios de selección, instalación, commits, push o publicación. Sólo la herramienta/guiones, documentación y generados asignados.137evidencias previas preservadas. De los snapshots de644fuentes raíz/656worktree,643/655 quedan idénticas y sólo qa_guide.py cambia de forma autorizada en ambos. Verificación final de integridad/ledger al cerrar tras revisión.

## Contabilidad acreditada

Sólo I01.06 pasa pending→done tras revisión:5/14 ya fijados;2729/84→2759/84 (32,49→32,85),73done/207pending,11resultados ponderados completos. I01.07 continúa pendiente, no se cierra el resultado I01 entero ni se inventa porcentaje global.

[Revisión independiente](review/DICTAMEN.md). Disponibilidad condicional de guiones, no aceptación manual ni cierre de I01.07.

El primer contraste final reutilizó erróneamente la regla anterior de «todas las fuentes idénticas», que aquí incluye qa_guide.py, precisamente la herramienta cambiada. Se detuvo sobre esa única ruta; la regla final exige identidad643/655 y para esa excepción exige el hash final revisado. No hubo cambios de aplicación/SQL ni una segunda excepción.
