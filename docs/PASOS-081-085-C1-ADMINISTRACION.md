# Pasos81–85 · A-01 · atribución C1 de administración

01.12.2026. **Cerrados técnicamente tras pruebas y revisión independiente**. Esta ficha concilia S-38..S-42 con la candidata vigente. No es una nueva administración, una instalación ni aceptación de D.

## Qué se reutilizó y qué se corrigió

La administración de usuarios/grupos, permisos efectivos, último administrador, contraseña/estado/sesiones y sus transacciones ya existían. Se reutilizaron sus pruebas y la investigación C1 histórica; sus resultados de octubre no se contabilizan como ejecuciones nuevas.

Se reprodujo un defecto posterior a MFA: desactivar un usuario eliminaba sus sesiones, pero dejaba pendientes sus desafíos. Al reactivarlo antes de caducar, un desafío anterior podía completar `enroll` o `verify`. Dos pruebas HTTP sobre la DLL51-04 recibieron200 donde se esperaba401. La corrección añade una llamada a `MfaStore.RevokePendingChallenges` dentro de la transacción existente de desactivación, con la misma identidad Systemhaus/usuario, sin alterar factores, recuperación, gracia45 ni permisos. El guard del último administrador, auditoría, recibo y commit conservan su orden. El replay retorna antes de revocar otra vez.

## Candidata y atribución

| Pieza | Referencia51-04 | Corregida51-A01-01 |
|---|---|---|
| Manifiesto SHA256 | `f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97` | `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618` |
| RackClick.Server.dll | `43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73` | `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80` |
| SQL y frontend | SQL001–051,18archivos GUI | Idénticos byte a byte a la referencia |
| Inventario completo |79archivos|79archivos:61servidor+18frontend|

La publicación se realizó desde copia privada de fuentes. Sólo cambió `AdminUserState.cs` en las fuentes de producto. Cinco binarios resultaron distintos al compilar en esa copia: Domain DLL/PDB y Server DLL/EXE/PDB; se identifican todos, sin afirmar identidad binaria del Domain recompilado. Los demás74archivos son exactos. El proyecto Quality se compila aparte contra las DLL congeladas y sus51SQL; no recompila producto. Las fuentes y sus relaciones quedan en [FUENTES.json](../evidence/s1-20261201/a01-081-085/FUENTES.json).

## Matriz de los cinco pasos

| Paso | Criterio y ejecución pertinente | Resultado o límite |
|---|---|---|
|81/A-01.01|Manifiestos79archivos, SQL001–051, GUI18; inventario/hash de fuentes y enlace a C1 histórico; laboratorios nuevos identificados en recibos privados.|No se traslada crédito de octubre a la DLL actual. D/VM/QA instaladas no se inspeccionan.|
|82/A-01.02|S-38 misma sesión/unión/última vía lectura+escritura; S-39 composición de efectivos; S-40 último admin/suplente activo global; S-41 contraseña/estado/replay y desafíos enroll/verify; focos MFA HTTP actuales.|C1 TCP15/15 tanto en referencia como en corregida. Los dos rojos MFA originales se conservan; regresión MFA final59/59,0omitidos.|
|83/A-01.03|S-42 fallos audit y recibo tardío, snapshot íntegro/revisión/operation/sesiones/desafíos, retry/replay. Tres capturas nativas stdout+stderr con marcadores sintéticos y logging de enrolamiento/recuperación con erroresPG reales y controles contaminados.|Pruebas con usuarios sintéticos. No se afirma ausencia universal de secretos ni se incluyen logs crudos en el repositorio.|
|84/A-01.04|Revisión independiente de código, hashes, pruebas, matriz, locks y límites.|Dictamen distinto en la carpeta `review`; la revisión no se sustituye por conteos de tests.|
|85/A-01.05|Conciliar los cinco checkpoints sin cambiar criterios/pesos, revisar salidas y regenerar guías/índices.|Cierre técnico acreditado por el dictamen y los resultados finales. Aceptación visual administrativa sigue A-02, paso86.|

## Cobertura S-38..S-42

- **S-38**: las mismas cookies pierden lectura y escritura tras retirar la última vía; otra concesión conserva acceso. El servidor reevalúa ámbitos. No promete borrar información que el usuario ya hubiese descargado.
- **S-39**: el DTO distingue concesiones declaradas y permisos efectivos y coincide con `/me`. La GUI actual y la evidencia visual previa son referencias; esta tanda no simula una revisión visual nueva.
- **S-40**: se protege al último usuario activo con `security.manage` global; un suplente inactivo o limitado a cliente no sirve. Es distinto de la exención MFA, que exige las dos capacidades globales.
- **S-41**: reset/estado revocan sesiones; desactivación también consume desafíos. Reactivar no resucita credenciales anteriores. Nueva autenticación MFA completa funciona y replay de la desactivación registrada conserva la nueva sesión y el nuevo desafío.
- **S-42**: mutation/revisión/operation/auditoría y revocaciones se confirman juntas o se deshacen; se fuerzan fallos en ambos puntos de escritura. El snapshot se compara sin volcar datos sensibles.

## Logs y límites

La captura nativa recoge stdout y stderr reales del proceso ASP.NET en login/reset, fallo de auditoría y contraseña PostgreSQL rechazada. El foco MFA utiliza el pipeline real de ASP.NET en TestServer con proveedor sintético de clave, rol runtime separado y proveedor ILogger de captura que examina texto, estado estructurado, scopes y excepciones. Los marcadores incluyen contraseñas, semillas, URIotpauth, OTP, cookies, CSRF, códigos de recuperación y un diagnóstico SQL sintético. Se fuerzan errores al confirmar enrolamiento y canjear recuperación, con rollback y reintento.

No se confunden estos canales: el foco MFA no es un listener TCP, HTTPS, navegador ni servicio Windows. Los tests históricos de almacén pueden tener concesiones DML más amplias que el perfil restringido del fixture HTTP; se identifican aparte. No se ensaya aquí el sobre portable DPAPI ni la recuperación entre hosts.

Se conservó una ejecución58/59: una prueba nueva comparaba texto JSON con el recibo jsonb reordenado. Se corrigió sólo esa aserción a igualdad semántica exacta, manteniendo el snapshot completo y la prueba de sesión. También se conservaron los intentos privados de publicación con entradas de hash faltantes; se añadieron esas fuentes a la copia, sin desactivar las guardias del catálogo.

## Repetición y evidencia

Ver [RESULTADOS](../evidence/s1-20261201/a01-081-085/RESULTADOS.md), [plan previo](PLAN-A01-PASOS-081-085.md) y [reproducción](../evidence/s1-20261201/a01-081-085/REPRODUCIR.md). Pruebas nuevas: `development/server/tests/test_a01_c1_attribution.py` y `RackClick.Quality.Tests/A01MfaAttributionTests.cs`. Se usan SDK10.0.401 y PostgreSQL17.11 de los locks. Diagnósticos, credenciales sintéticas, TRX y binlogs quedan en `.local`; se detiene sólo cada clúster creado por la ejecución.

Los casos manuales previos se conservan. Se registra un guion adicional planned para el nuevo rechazo tras desactivación/reactivación; no habilita QA en D ni escribe resultados de Wascar. No hay commits, push, publicación o despliegue.

Índice conciliado: **179/4=44,75/100del trabajo restante** (antes87/2=43,50),108done/172pending/0in_progress,18resultados puntuados. Sólo81–85aportan5×1/4; otras52tareas y fingerprintv4 exactos. No se calcula un porcentaje global nuevo del producto.
