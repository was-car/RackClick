# P05 · Restauración global con inventario existente · 129–131

02.12.2026, Europe/Berlin. Wascar autorizó expresamente incluir el reemplazo global ahora y conservar D. Se mantuvieron el laboratorio manual P01/Demo50, todas las VM y el puerto55018. No hubo instalación, adopción, commits, push ni publicación. La restauración por cliente y los ámbitos normales del técnico se conservan; no se amplían sus permisos.

## Resultado y candidata

Una operación global con plan de impacto, rescate completo previo y confirmación; un solo commit de inventario, auditoría y recibo. Se preservan clientes existentes, seguridad, MFA e historia. Los clientes coincidentes recuperan nombre/inventario; los nuevos se crean sin grants específicos; los ausentes conservan ficha/nombre/accesos e inventario vacío. Revisiones actuales+1, nuevos1, House+1. Los consentimientos/Undo/Redo anteriores no pueden revivir el estado previo.

Candidata completa **51-P05-global-04**,79archivos (61servidor/18frontend), esquema51. Fuente compilada desde snapshot privado del worktree completo existente. SQL001–051, dependencias y CSS no cambian.

|Pieza|SHA256|
|---|---|
|CANDIDATE.json|4685a42cbd0d298d586cb3e50b015fba94cf194c8ef34030306b2e9f3f1afaf3|
|RackClick.Server.dll|8e85c3845d02fd470bf6bd8b711869e1627e69d14b19705f1787ffc78912824d|
|app.js|6222583b24f74d2f1820dff8ed5886688fd6ce11229094e3b5794cf0472095a6|
|app.css|e6a3c8747c5ed9f3928a46cfa36c6c421b6676a8a1f963a4088ab316515bbbd4|
|DLL de pruebas definitiva|067f075307f90979782c98ff685bd0aeaea553e82ceb6a853d7544b4ddcac782|

Build Release con SDK10.0.401 y Node24.21.0: restore locked, frontend build, dotnet publish, sin advertencias/errores. Binlogs privados y hashes en [BUILD.json](BUILD.json), nunca versionados. Las candidatas01–03 se conservan como antecedentes, no se aceptan como la final.

## Ejecuciones reales

- **136/136** pruebas focales:96anteriores P05,20HTTP global,9OpenAPI y11focos independientes de revisión. **177/177** de regresión pertinente P01–P04/datos/compensación. Ambas sobre la misma DLL definitiva de pruebas y servidor, cero omitidas. [Focos](QUALITY-FOCAL.json), [regresión](REGRESION.json).
- **181/181 Node**, incluyendo adaptador nuevo, diario/CAS, límites de revisión, callbacks, herramientas anteriores y administración de datos. [Resultado](NODE.json). El revisor ejecutó además sus tres controles de frontera numérica sobre copia anterior y corregida; no se suman otra vez a las181.
- **GUI05 completa PASS:** Edge158, HTTP real y PostgreSQL17.11 nuevos, no WAF ni instalación Windows. Coincidente/nuevo/ausente, backupv2/esquema51, bandeja/firewall montado, puertos/cable y paso pasivo conservados; bytes del origen inmutables. Descarga real con GUID, longitud y SHA; cierre de plan, preview no enviado y cancelación persistente; commit200 deliberadamente perdido y recarga/GET-only sin otro POST ni rescate automático; otra sesión; EN/DE/ES y nombres literales. [SQL/reinicio](GUI.json), [navegador](GUI-BROWSER.json).
- SQL: usuarios/MFA/grupos/grants exactos; sesión preexistente y ocho operaciones históricas conservadas byte a byte. Se permiten las nuevas sesiones creadas expresamente por los logins de la prueba. Rol de ejecución no propietario/superusuario, sin DDL/TEMP;21tablas de compensación sólo SELECT/INSERT. Técnico limitado edita A y deja B exacto. Persistencia y recibo comprobados tras reiniciar **sólo ASP.NET** del laboratorio, con otra cuenta autorizada.
- Focos de revisión: revocación/caducidad durante espera, rollback de auditoría que conserva el Undo real, éxito que invalida Undo/Redo/consents antiguos, unión501 y colisión con UUID de cliente conservado. El esquema permite una sola House: dos fixtures inicialmente intentaron crear otra y fallaron antes del producto; se corrigieron para contrastar la constraint/FK y la entrada cerrada, sin quitar esos controles.

Las pruebas C# WAF usan fixture runtime sin DDL y DI MFA sintética; no equivalen a cuenta Windows, TLS o custodia nativa. El ensayo GUI endurece DML de compensación y permisos de base, pero tampoco representa un token Windows de servicio. No se repitió instalación/reinicio de Windows: no se modificaron sus piezas.

## Investigación, cambios y defectos corregidos

Investigación proporcional previa, con documentación oficial PG17/Npgsql y FKs/parser/backups locales: [plan](../../../docs/PLAN-P05-RESTAURACION-GLOBAL-129-131.md), [nota previa](INVESTIGACION-Y-PLAN.md). Sin biblioteca, versión, migración ni ORM nuevos. Nuevos módulos backend/frontend y wiring acotado: [fuentes y preservación](FUENTES.json). En ROOT se incorporó el callback previo de refresco y guardia `inventoryData` que faltaban, como requisitos de esta integración; no se sobrescribió el árbol concurrente ni se afirmó compilación completa de ROOT.

1. RED inicial sobre candidata05: nueva ruta ausente (1FAIL), control del restore vacío/por cliente correcto (1PASS). Después,20focos globales PASS.
2. Autor­revisión backend: metadata privada nula y replay histórico después de crecer a más de500clientes corregidos antes de la primera candidata. Tests propios cubren ambos; no se afirma una fase roja ejecutada para ellos.
3. GUI02: seleccionar archivo lo vaciaba antes de leer el FileList. Reproducción y corrección: capturar el File antes de limpiar. GUI final prueba el recorrido real.
4. Revisor: DTOs con revisión de cliente MAX_SAFE_INTEGER legítima se rechazaban. Sus tres focos dieron2FAIL/1PASS antes y3PASS después. Se mantiene la intención/revisión anterior `<MAX`; las respuestas aceptan `<=MAX`.
5. Regresión primera:287/293PASS; seis fallos por el nuevo helper OpenAPI suponiendo una lista `parameters` inexistente en GET. Nueve pruebas nuevas sobre la DLL anterior dan0/9; corregir creación de lista y texto de413. La ejecución definitiva136+177 pasa completa. Un primer build de esas pruebas falló por analizador xUnit2031; se corrigió la aserción, sin desactivar analizadores.
6. Fallos de guiones conservados, sin cambios de producto para satisfacerlos: GUI01 usó el comando singular inexistente; GUI03 abrió/cerró mediante comprobación y clic separados que competían con expansión de recuperación; GUI04 navegador completo PASS pero el oráculo SQL exigía igualdad del conjunto de sesiones después de nuevos logins deliberados. GUI05 corrige esos fixtures y pasa completa con permisos más restringidos.

[Cronología de pruebas](SECUENCIA-PRUEBAS.json), [cronología GUI](SECUENCIA-GUI.json), [dictamen independiente](review/DICTAMEN.md). Logs, TRX, fixtures, credenciales y archivos JSON de inventario permanecen privados; se publican sólo resultados sanitizados y hashes.

## Reproducir sin tocar D

Fuentes de los ensayos: `development/server/tests/RackClick.Quality.Tests/InventoryGlobalRestoreFlowTests.cs`, `GlobalOpenApiTests.cs`, `development/server/tests/test_p05_global_restore_gui.py`, `development/frontend/tests/admin-inventory-global-restore.test.mjs` y `browser-inventory-global-restore-p05.mjs`. El foco independiente C# queda en `review/`, separado del producto. Requieren toolchain fijado y salidas privadas nuevas. El guion GUI comprueba79pines y crea su propio cluster; no recibe conexión a una DB existente. Nunca reutilizar sus fixtures contra una instalación del usuario.

Comandos de esta tanda: `quality.py build quality-final <candidata04>`; `quality.py run quality-final <candidata04> <selector focal o regresión>`; `node --test` sobre los12archivos enumerados en NODE.json; `test_p05_global_restore_gui.py --candidate <candidata04> --output <carpeta nueva bajo .local>`, con herramientas fijadas y WORKSPACE privado del wrapper. Las invocaciones y binlogs están guardados privadamente. No se necesita ni se entrega una credencial por chat.

## Cierre y límites

Wascar eligió implementar el reemplazo global, por lo que130 deja de ser una decisión pendiente. La conciliación técnica129–131 se realiza sólo tras el dictamen independiente y se registra en [CIERRE.json](CIERRE.json): +15/22,2393/44→2423/44≈**55,07/100 del cierre restante**, sin alterar pesos/criterios ni acreditar por cantidad de pruebas. No es un porcentaje global nuevo del producto. El paso90 aplazado y la aceptación final de Wascar permanecen pendientes.

La evidencia anterior E5 queda intacta y sellada; la nueva evidencia la amplía, no reescribe su antigua consulta de alcance. Manual de uso: [restauración global y por cliente](../../../docs/P05-RESTAURACION-GLOBAL-Y-POR-CLIENTE.md). QA231–233 se añaden como **planned**, porque esta candidata no se ha instalado en D ni en la QA del usuario. No se han modificado resultados manuales.
