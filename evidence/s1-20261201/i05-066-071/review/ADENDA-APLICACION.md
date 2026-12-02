# Adenda independiente · aplicación de I-05

01.12.2026 · revisor `/root/i05_review_20261201`. **PASS: aplicación real conforme al dictamen y a la propuesta revisada.** Esta adenda complementa el dictamen previo sin reescribirlo.

Ejecuté `C:/Python312/python.exe -B evidence/s1-20261201/i05-066-071/review/review_applied_addendum.py`: **28 controles propios PASS**, exit0. Sólo escribí dentro de review/. Sin PostgreSQL, GUI, build, launcher, suites globales, ejecución propia de generadores o cambios de producto.

Los ledgers reales de ROOT y R son iguales a la propuesta cuyo SHA256 quedó vinculado al dictamen. Frente a sus snapshots anteriores, sólo los seis checkpoints I-05.01–06 pasan pending→done con su peso fijo 5/12:  +5/2, 467/12→497/12. Se conservan las 53 identidades de tareas, las otras 52 tareas completas, fingerprint, versión de baseline, criterios, pesos y dependencias. Cuenta independiente sobre 280 checkpoints: **94 done/186 pending y 16 resultados técnicos completos**; 497/12=41,416667 puntos, mostrado como 41,42/100 del cierre restante. No es porcentaje global. Integración instalada49 sigue unknown y aceptación manual pending.

## Conservación de historia documental

Los seis sufijos históricos se verificaron como **bytes**, sin normalizar saltos de línea, directamente contra previousSha256 de `documentation-updates.json`, los hashes de la baseline anterior y `history-ending-recovery.private.json`. El método del revisor buscó el límite entre la entrada nueva y el documento anterior y calculó SHA256 del sufijo completo. Las seis coincidencias son exactas.

| Árbol | Documento | Bytes de entrada nueva antes del histórico | SHA256 histórico original conservado |
|---|---|---:|---|
| ROOT | `docs/CONTINUIDAD-CODEX.md` | 2596 | `9cfedf5956c557e10e8b36c154cbda7fee527bbbe05b215085e29178cdf5dac0` |
| ROOT | `docs/PROGRESO-GLOBAL.md` | 2596 | `cea732ad4770b8b2cf776cf75274983bed178999327a3c65c8cf2a6497d68381` |
| ROOT | `CHANGELOG.md` | 2601 | `32b8561181643ddcac0935a44d9d5859611d7ff69c25797df606caab706292ef` |
| R | `docs/CONTINUIDAD-CODEX.md` | 2596 | `ca818de377f64d39ddfa8a68ef527d8771c8b39fb425e094a6c3153b06e3a4ab` |
| R | `docs/PROGRESO-GLOBAL.md` | 2596 | `cea732ad4770b8b2cf776cf75274983bed178999327a3c65c8cf2a6497d68381` |
| R | `CHANGELOG.md` | 2601 | `9747d8e55d1a0a1693f21dd6d2f5d61f6eb6f842eaa70b57e7f0a2fbf49daf1f` |

El coordinador registró el incidente: la edición de la prosa nueva normalizó accidentalmente saltos de línea del histórico. Restauró los bytes anteriores desde snapshot o reconstrucción de saltos validada por el SHA original, antes de esta comprobación. El revisor no reconstruyó ni corrigió documentos. La coincidencia criptográfica del sufijo con la baseline prueba la conservación final, sin convertir el intento intermedio en conservación continua.

## Recibos y límites

Leí `GENERADORES.json`: diez pares write/check del autor con exit0, fuentes pinadas y diez checks finales tras la edición de prosa, también exit0. Comprobé sus pins y coherencia de contabilidad; no ejecuté esos generadores ni atribuyo sus resultados como míos. Leí el recibo final de preservación PASS de 2936 archivos ROOT/2367 R y contrasté de nuevo las fuentes de producto development de ambos árboles frente a la baseline anterior, sin cambios.

Detalle reproducible, hashes de los ledgers reales, offsets y controles en [ADENDA-APLICACION.json](ADENDA-APLICACION.json). `passed:true` certifica este foco administrativo. No añade crédito adicional, no reabre ni amplía la aceptación técnica revisada, ni acredita instalación49, QA manual/adopción de Wascar, reinicio Windows o HTTPS/MFA nativo. D y VM no se contactaron.
