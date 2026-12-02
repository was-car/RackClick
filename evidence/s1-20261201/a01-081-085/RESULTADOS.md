# A01 · pasos81–85 · resultados del01.12.2026

**Cierre técnico favorable tras revisión independiente.** D, VM y QA instaladas no se han consultado ni modificado. Ningún commit, push, instalación o publicación.

## Resultado medido

| Ejecución nueva | Candidata/DLL | Resultado |
|---|---|---|
|C1 TCP, referencia|51-04 /43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73|15/15,0fallos,0errores,0omitidos|
|Rojo HTTP, desafíos tras desactivar/reactivar|Misma referencia; Quality5bf49cc384438a3fad40b5f2a4e386e673b40e86bc781c835a1d9db8be58dc8e|2/2fallan por401esperado/200real, sin error de fixture|
|C1 TCP, corregida|51-A01-01 /7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80|15/15,0fallos,0errores,0omitidos|
|Regresión MFA primer intento|Misma corregida; Qualityac1a0f6ebdb9eec9665b9f927bbcdf0a9e6fcbd753452e3a30b0d018a8e2cf88|58/59;1expectativa textual del recibo, conservada y corregida sólo en el test|
|Regresión MFA final02|Misma corregida; Quality579b1017fa3d06af8037c823563f44949afd0473e52b9048d3450956ce9e9a94|**59/59**,0fallos,0errores,0omitidos|

Los74casos finales son15TCP+59Quality; los rojos y repeticiones no añaden crédito. Los59incluyen10casos nuevos A01 y49de los focos MFA existentes. No se ejecutó el caso específico de Restore48 contra51 ni una suite Docker que no corresponde a esta atribución.

Entorno real: Windows11, SDK10.0.401 y PostgreSQL17.11 de los locks; bases nuevas con usuarios sintéticos. C1 usa owner/runtime distintos y preparación nativa restringida en15bases. El fixture HTTPMatrix/A01 usa runtime restringido separado; algunas pruebas históricas de almacén conceden DML general y no acreditan el perfil51completo por sí solas. TestServer usa clave sintética por DI; C1 nativo desactiva el proveedor Windows. No es un ensayo de servicioWindows/TLS/DPAPI.

## Hallazgo y corrección

`AdminUserState.cs` borraba las sesiones al desactivar, pero no consumía desafíos MFA pendientes. Sin canjearlos mientras el usuario estaba inactivo, reactivar permitía completar `enroll` y `verify` anteriores. La corrección reutiliza `MfaStore.RevokePendingChallenges` dentro de esa misma transacción; mantiene los bloqueos, protección del último administrador, revisión, auditoría, operation y commit. [Diff exacto](DIFF-AdminUserState.diff): comentario+una llamada,2líneas añadidas,0quitadas.

Las pruebas nuevas verifican consumo inmediato y rechazo posterior, el esquema medido count51/max51, rollback exacto por fallo audit y recibo tardío, retry de la misma intención y replay que conserva una sesión MFA y un desafío posteriores. No se reinician factores, recuperación, la gracia45ni derechos.

## Atribución y evidencias

- [CANDIDATE](CANDIDATE.json) y [BUILD](BUILD.json):79archivos; manifest `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618`. Sólo una fuente de producto modificada. SQL001–051y18frontend exactos a51-04. Cinco binarios recompilados distintos,74archivos invariantes. No se afirma identidad binaria del Domain recompilado.
- [Fuentes](FUENTES.json): relación código actual y referencia antes de editar; DLLQuality compilada sin recompilar producto, cuatro DLLcompartidas y51SQL contrastados con candidata.
- [C1 referencia](C1-REFERENCIA.json), [rojo MFA](MFA-ROJO.json), [C1 final](C1-FINAL.json), [primer intento MFA](MFA-INTENTO-1.json), [MFA final](MFA-FINAL.json): nombres de casos, hashes, resultados, inputs invariantes y clúster propio detenido. TRX/logs/binlogs/credenciales sintéticas quedan privados.
- [Matriz de criterios](../../../docs/PASOS-081-085-C1-ADMINISTRACION.md) está enlazada desde la ficha de cierre; [reproducción](REPRODUCIR.md), [límites](LIMITES.json) y [plan previo](../../../docs/PLAN-A01-PASOS-081-085.md).

## Captura de logs acotada

Tres capturas reales de stdout/stderr ASP.NET cubren login/reset/sesión revocada, fallo de auditoría con rollback y contraseñaDBrechazada. Marcadores sintéticos de contraseñas, conexión, cookies/CSRF y hashes no aparecen; controles de contaminación literal/URL/JSON y UTF8/UTF16LE son detectados.

El foco MFA conserva logging real de la aplicación mediante un proveedor de captura en memoria: texto, estado, scope y excepción. Enrolamiento, fallo de confirmación, generación/canje de recuperación, CSRF rechazado y fallo de auditoría real producen eventos; semillas/URI/OTP/códigos/cookies/CSRF/contraseñas/diagnóstico sintéticos no aparecen en los eventos inspeccionados. Los cuatro controles contaminados se detectan. Estos eventos no se convierten en stdout/stderr nativos MFA ni prueban otros destinos de logging. No se afirma ausencia universal de secretos y no se exporta el sobre portable.

## Incidencias del arnés conservadas

La primera publicación privada carecía de entradas exigidas por las guardias hash del catálogo; la segunda carecía de los generadores pineados. Se copiaron fuentes invariantes, sin desactivar controles. La publicación03pasó. La finalización inicialmente asumía menos diferencias binarias entre rutas de compilación; se midieron las cinco y se verificó el resto exacto, sin recompilar ni sustituir bytes para ocultarlas.

La prueba nueva de replay comparaba texto compacto con `jsonb::text`, que puede reordenar claves y espacios. La prueba histórica compara JSON. Se cambió sólo esa aserción a `JsonNode.DeepEquals` y se mantuvieron campos/tipos/valores y snapshot completo. Primer intento58/59preservado; final02compilado y59/59repetidos sobre hashes definitivos.

## Cierre

Dictamen independiente favorable en [review/DICTAMEN.md](review/DICTAMEN.md). Contabilidad conciliada: sólo81–85pending→done,5×1/4=1,25puntos;87/2→179/4=44,75/100del trabajo restante;108done/172pending/0in_progress,18resultados puntuados. No es porcentaje global nuevo del producto. Alcance,280subpasos,53tareas y pesos100invariantes.

La aceptación visual administrativa corresponde a A-02, desde paso86. QA-206queda **planned**, con205casos previos exactos y sin resultados personales escritos. D no recibe esta candidata automáticamente.
