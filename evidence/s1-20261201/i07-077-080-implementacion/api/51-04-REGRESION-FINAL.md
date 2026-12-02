# I07 · regresión API final51-04 ·14/14PASS

**14testsPASS,0fallos,0errores**, ejecutados de nuevo sobre la candidata final51-04 en Windows11/PostgreSQL17.11. Inicio medido `2026-12-01T08:31:47.018674+00:00`, duración174.157s. Son14focos distintos, no puntos o aceptación nuevos; las repeticiones históricas se conservan separadas.

Pins externos: manifest `f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97`, DLL `43ab34fdd85af155fe4e3d6304596a87362e7de88bf2471ecd8d38059bdaef73`, frontend `edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`. El conjunto completo de79archivos y sus bytes coinciden antes/después. Fuente del runner exacta, sin cambios desde02: `d221701f4599d1ff172169e3ef1a276bea93b463e9d3b5ceb156e1f5d938a032`.

Comando ejecutado desdeR:

```powershell
C:/Python312/python.exe -B development/server/tests/test_i07_topology_api.py --workspace C:/RackClick_SVR --candidate C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i07-7780-20261201/candidate51-04 --expected-manifest-sha256 f8a21c0c47342543f2f86d3d32ef155ca33f8b771dc6a0799644eb4b37cfad97 --output C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i07-topology-api-green51-04
```

Los14fixtures completan bootstrap y verifican runtime separado delowner, sin superusuario/creación de roles o bases/replicación/bypassRLS/CREATEde esquema ni tablas propias. Inventario, mapa, trazado, copia, operaciones, archivos y compensaciones se ejercitan porHTTP real. Usuarios/permisos/revocaciones son fixturesSQL sintéticos explícitos reutilizados; no son pruebas de una administraciónGUI. Hay15DBnuevas contando el destino vacío del restore y16ASP.NET iniciados contando ese destino y el reinicio propio. Todos esos procesos y el cluster quedan detenidos; datos y raws conservados privados en.local.

Cobertura detallada por foco enMATRIZ-PREPARADA.md y51-04-result.json. Incluye datos2cables/1paso y3cables/2pasos,24pares selladosPanduit, ambos sentidos, cables externos separados de pasos; advertencias reserved/disabled/faulty sin borrar documentación; PDU1:2/3cables y ATS2alternativas dirigidas sin unión de fuentes, servicio/suministro noverificados;18documentos tipados inválidos y10negativosAC; clave reservada/reorder protegido, atomicidad de inventario/diario/operación/audit, permisos/scopes/revocación/revisión/replay; retirada explícita antes de retipar, copia/remapeo deUUID, otra cuenta y reinicioASP.NET; Undo/Redo nativos de mapa genérico, duplicación y adopción de catálogo; formato1sinmapa y2confeature en exportglobal/percliente, rechazo de clave legada, restore aotrohousevacío con8colecciones/UUID/mapas exactos/usuarios propios intactos/audit deformatocorrecto; óptica desconocida, hardwareactivo sin puente y ciclo acotado.

Hallazgos previos conservados: rojo50 por mapa ausente/traza404 y admisión legada;51-01 bloqueada en bootstrap por sintaxisSQL;51-02 fallaba en dos adopcionesfromCatalog. El coordinador corrigió producto y cada defecto alcanzable cuenta con su verde real posterior. Los dos problemas encontrados estáticamente antes de02 (guardreorder/formatoaudit) se verifican corregidos porHTTP; no se atribuye reproducciónHTTP anterior que el bootstrap impedía. **Sin hallazgos funcionales abiertos en estos14focos de04.**

Este agente sólo creó/modificó el runner asignado y esta evidencia. Producto/SQL/otros tests/RC9/VM/D/QAreal intactos por esta QA; sin instalaciones/builds/commits/push. No ejecutar más rondas por inercia después de estePASS.

Límites: no pruebaI07 de concurrencia real, límites exhaustivos256/64/4096, matrizSQLdirecta/pg_dump-restore nativa, GUI/informes/traducciones, HTTPS/MFAinstalado, instalador51 o QAmanual/adopción deWascar. El reinicio es del procesoASP.NET propio, no deWindows oPG. La óptica sin correspondencia sigue desconocida; no se certifica switching/PoE/energización. I07peso0; índice43,50/100 sin incremento ni porcentaje global nuevo.
