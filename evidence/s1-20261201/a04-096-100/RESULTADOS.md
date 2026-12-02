# A04 · pasos 96–100 · registro de ejecución

01.12.2026. [Informe](../../../docs/PASOS-096-100-RETENCION-OPERATIVA.md) y [política/manual](../../../docs/POLITICA-A04-RETENCION-Y-CORRELACION.md). Desarrollo y evidencia de laboratorio; no instalación, aceptación manual, commit o publicación.

- `INVESTIGACION-Y-DECISION.json`: fuentes oficiales, reutilización y decisión conservadora; 30d mínimo, no TTL/purga nuevo.
- `POSTGRES-FINAL.json`: siete focos distintos, no una nueva corrida 7/7. `RUN-02.json`: seis PASS/uno FAIL del fixture; `RUN-03.json`: dos PASS tras consentimiento real y guardado de páginas. Cinco métodos y helpers invariantes por AST. Primer intento con tag SET preservado como fallo de harness, no defecto de retención.
- `AST-ATRIBUCION.json`: atribución por foco, hashes y AST de los cinco métodos no repetidos; ejecución fallida preservada y sin agregación como una corrida conjunta.
- `EXPORTADOR.json`: nueve pruebas, mutación detectada y corrección de forma/cursor reproducida. Componente nuevo; ausencia inicial no es regresión de producto.
- `EXPORTACION-HTTP.json`: CLI sobre dos cuerpos de respuesta reales, dos eventos, igualdad de UUID/UTC, hashes y ausencia de texto libre. No publica cuerpos originales o archivo de salida.
- `FUENTES.json`: tres archivos de soporte nuevos, fuentes propias reflejadas entre árboles; producto, SQL y dependencias intactos.
- `review/DICTAMEN.md`: revisión distinta, con lo ejecutado por el revisor separado de lo leído.
- `CIERRE.json`, `GENERADORES.json` y `PRESERVACION.json`: contabilidad, generadores, invariantes y conservación comprobados antes del sellado final.

Candidata reutilizada: 51-A03-01, esquema51, 79 archivos (61 servidor/18 frontend), manifiesto `c878d27c0e5f1814e1ea5c67615b34fa17431c85d1deab86767cc74292c7cf00`. DLL `1b00ac5f887cad91e63a2dbe62e713814d186f6227e819b9178046f696b159f9`; app.js `92c305bed921b749a3183391bd5c8471cb51c9fd0dad02e59e7ca72939a1333a`. No recompilaciones ni ensamblados sueltos publicados.

Retención sin purga no garantiza conservación tras pérdida total de testigos, restauración anterior o falta de espacio. El exportador no acredita autenticidad, snapshot o correlación universal. Sólo se midió el 503 y canarios/secretos sintéticos de ese foco, no toda observabilidad. Las fechas frontera son exactas en el ancla SQL; el HTTP ocurre después con su intervalo medido. No alterar fechas o tablas de producción para repetir el ensayo.

D, VM, instalaciones, QA previa, resultados personales y paso90 aplazado permanecen intactos. Logs, datos y credenciales de laboratorio privados; procesos propios detenidos. El SHA256SUMS final incluye las evidencias saneadas, no transcripciones, dumps o binlogs.
