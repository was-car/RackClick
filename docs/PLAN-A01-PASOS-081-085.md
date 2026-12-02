# A-01 · pasos 81–85 · conciliación C1 en candidata vigente

Fecha: 01.12.2026. Ejecución autorizada por Wascar; D se conserva. No incluye instalación, VM, publicación ni nueva funcionalidad administrativa.

1. **81/A-01.01**: fijar candidata completa51-04, SQL001–051, GUI y fuentes; relacionar S-38..S-42 con la evidencia C1 histórica. Distinguir lo inspeccionado de lo ejecutado hoy.
2. **82/A-01.02**: reutilizar focos de misma sesión, unión de permisos, último administrador, contraseña/estado/replay. Completar el recorrido de desafío MFA pendiente al desactivar/reactivar y la regresión MFA afectada. Si aparece un defecto, conservar rojo antes de corrección mínima y repetir sobre candidata nueva identificada.
3. **83/A-01.03**: comprobar commit, revisión, operation y auditoría con fallos forzados. Capturar stdout/stderr reales del servidor y logging del host de pruebas con marcadores sintéticos de factor/recuperación; control contaminado del detector. No afirmar ausencia universal de secretos.
4. **84/A-01.04**: revisión distinta del implementador, matriz criterio→ejecución→build→resultado→límite. Último administrador sólo sobre usuarios sintéticos en bases nuevas.
5. **85/A-01.05**: conciliar los cinco criterios únicamente tras pruebas y revisión; actualizar continuidad, changelog, hoja maestra y plan numerado con contabilidad congelada. La aceptación manual/productiva no se presume.

## Investigación antes de implementar

- Reutilización local: `docs/C1-CONCILIACION-S38-S42.md`, `evidence/s1-20261023/c1-logs-d2/REVISION.md`, `docs/REVISION-M3-CORRECCIONES-CODEX.md`, los tests `test_admin_*`, `test_c1_log_secrets.py`, `MfaHttpMatrixFixture` y las pruebas de administración MFA. Los resultados históricos no son nuevas ejecuciones ni acreditan la DLL51.
- [PostgreSQL17: transacciones](https://www.postgresql.org/docs/17/tutorial-transactions.html), consultado01.12: las mutaciones relacionadas deben confirmarse o deshacerse juntas; se probarán fallos de auditoría y recibo posterior.
- [ASP.NET Core10: pruebas de integración](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), consultado01.12: reutilizar WebApplicationFactory/TestServer ya fijados; el transporte de ese foco es en memoria, distinto del servidor TCP y de HTTPS/Windows.
- La consulta a la antigua URL `npgsql.org/doc/logging.html` devolvió404; no se usa como fundamento. Se conserva el logging actual, sin habilitar parámetros sensibles ni añadir dependencias.
- SDK10.0.401 y PG17.11 de los locks existentes. Npgsql directo y SQL actuales; ninguna biblioteca, instalación o cambio de versión nuevo. El proyecto Quality se compila aparte contra las DLL congeladas; no se atribuye otro binario por similitud de fuentes.

## Límites y salidas

Laboratorio PostgreSQL nuevo, owner/runtime separados, credenciales y salidas crudas sólo en `.local/a01-8185-20261201`. Evidencia sanitizada en `evidence/s1-20261201/a01-081-085`. Se preservan candidatas, resultados anteriores, RC9 y trabajo concurrente. El código de producto sólo cambia si se reproduce un defecto pertinente. La protección del último administrador exige `security.manage` global; no se altera por la exención MFA de dos capacidades.

La referencia inicial es manifiesto `f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97`, DLL `43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73`, 79archivos, esquema51. Si se corrige producto, el cierre tendrá una candidata completa nueva y relacionará ambas.
