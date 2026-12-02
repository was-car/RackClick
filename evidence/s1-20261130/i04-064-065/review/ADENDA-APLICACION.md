# Adenda independiente · aplicación administrativa

01.12.2026. **Aplicación verificada, sin hallazgos nuevos.** Esta adenda sustituye únicamente la condición administrativa pendiente del `DICTAMEN-FINAL.md`; mantiene sus límites funcionales y de aceptación.

Ejecuté `C:/Python312/python.exe -B evidence/s1-20261130/i04-064-065/review/check_admin.py`: **21/21 controles PASS**. El auxiliar sólo lee documentos/fuentes y escribe esta carpeta. No ejecuté PG, GUI, launcher, compilaciones, instalaciones o generadores de escritura, ni leí credenciales.

- Ambos ledgers reales ROOT/R se compararon con `ledger-before-ROOT.json` y `ledger-before-R.json`, respectivamente. Sólo los estados `I-04.06/.07` pasan de pending a done. Las otras52 tareas y los cinco checkpoints I04 previos permanecen exactos.
- Se recalculó la congelaciónv4 mediante `scope_fingerprint`: criterios, promesas, cierre y pesos conservados, hash `e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee`. La validación completa del ledger verifica referencias de evidencia/revisión existentes.
- Matemática real en ambos árboles: antes3209/84, delta fijo5/7, después467/12=38,916667 puntos de cierre restante; 88done/192pendientes,280checkpoints,53tareas y15resultados técnicos. No es porcentaje global de producto. El revisor no editó ni aplicó el ledger.
- Integración instalada continúa unknown y aceptación del objetivo pending. Los estados de aceptación no se promocionan por este cierre técnico.
- `GENERADORES.json` contiene exactamente diez pares distintos ROOT/R de los cinco auxiliares autorizados, con write/check exit0; sus hashes coinciden con los scripts actuales. Confirmé estos recibos sin repetir sus ejecuciones. La cuenta y la ausencia de porcentaje global/resultados personales escritos son coherentes.
- Recalculé los hashes de los2837 archivos previosROOT y2268R contra la baseline. Las diferencias coinciden exactamente con los15 documentos/guías administrativos autorizados y el recibo `PRESERVACION.json`. Ningún cambio inesperado; builds anteriores y referencias RC9 conservados.

Evidencia propia: [ADENDA-APLICACION.json](ADENDA-APLICACION.json), que fija los hashes de los ledgers reales, snapshots previos y recibos consultados. Fuente del control: [check_admin.py](check_admin.py). No se repite ni se amplía la aceptación funcional; Wascar conserva QA/adopción final.

La carpeta de revisión queda congelada mediante `SHA256SUMS`, que incluye todos sus archivos salvo el propio manifiesto. El escaneo final y el sellado del expediente general corresponden al coordinador después de esta congelación.
