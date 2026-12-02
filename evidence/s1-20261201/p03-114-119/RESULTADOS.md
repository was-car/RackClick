# P03 · resultados y límites · pasos114–119

01.12.2026. Candidata51-P03-02 completa verificada. Este informe separa pruebas del coordinador, del implementador y del revisor; la [revisión independiente](review/DICTAMEN.md) y su consolidación administrativa se registran aparte. [Manual con recorrido y capturas](../../../docs/P03-EXPORTACION-ACTUAL-Y-ORIGINAL-114-119.md), [plan](../../../docs/PLAN-P03-PASOS-114-119.md) e [investigación previa](INVESTIGACION.md).

## Resultado funcional

Se reutilizan cliente actual, copia global y original persistido P01/P02. Nuevo rack actual desde Snapshot SQL autorizado: componente conectado por cables y montajes, puertos/grupos completos y antecesores de ubicación, UUID estables, extensiones conservadas, ningún cable elegido/descartado arbitrariamente. El archivo declara el alcance y puede abarcar todo el cliente. No se exportan cuentas/MFA ni se reconstruye el original desde datos editados.

Los recibos son históricos, auditados/idempotentes y privados por actor/House/ámbito. GET/replay conservan el archivo confirmado aun si su rack fue borrado. Se revalidan permisos actuales y bytes/perfil; las rutas genéricas no exponen el artefacto. El formato nativo de rack se valida en P01 para clientes nuevos con mapeo explícito, sin fusionar un cliente existente. P04 entero no queda cerrado por esta exportación.

La GUI guarda una referencia opaca antes del POST, recupera por GET tras recarga y permite seleccionar referencias propias de racks borrados. No guarda inventario/bytes/nombres/credenciales/CSRF. Aviso históricoN/M visible junto al botón; ningún POST automático al recargar. Máximo1000 referencias propias por origen/House/actor/cliente; exceso/corrupción se rechazan sin truncar o mostrar referencias ajenas. Es un catálogo de referencias de este navegador, no un catálogo global de servidor.

## Construcción y fuentes

[BUILD.json](BUILD.json), [CANDIDATE.json](CANDIDATE.json):79 archivos,61servidor/18frontend, esquema51. Manifiesto `98622d91deb232255184b4b04c0f6c7561c119446bf283734c553628a08fd880`; DLL `7988dbf5f5761cef3a7050bb17a7d81f79e46e6c6e8c47a6dcc850a1956c0362`; app `a15db10b797f5fd3a00dfe511a3c32c458859431ad3b4cfb9d23162999e0e47a`. SDK10.0.401 y Node24.21.0. SQL001–051, dependencias, CSS y construcciones predeterminadas conservados. Binlogs/raw privados bajo `.local`, sólo huellas en evidencia pública.

[FUENTES.json](FUENTES.json) fija21 archivos propios:16producto y5pruebas/guiones. Nueve fuentes existentes y siete nuevas. Se conserva la diferencia previa de `PostgresStore.cs` entre ROOT/R: enROOT sólo se añade el literal de protección del nuevo artefacto; no se copia todo el archivoR ni se cambia su historia. Los otros20 espejos son exactos. [DiffR](DIFF-EXISTENTES-R.diff) y [delta propioROOT](DIFF-PROPIO-ROOT.diff). La candidata procede del worktree completo y snapshot privado; no se afirma que ROOT entero, que conserva diferencias previas, haya sido compilado como esa candidata.

La01 queda intacta como reproducción de defectos: [BUILD-01.json](BUILD-01.json), [CANDIDATE-01.json](CANDIDATE-01.json). La02 agrupa sus correcciones; no se instala o despliega ninguna en esta tanda.

## Ejecuciones y atribución

| Evidencia | Ejecutor y resultado | Alcance real |
|---|---|---|
| [QUALITY-FOCAL.json](QUALITY-FOCAL.json) | Coordinador:32/32PASS,17puros+15HTTP,0FAIL/SKIP | DLLtest `77a249cff2e1f7d3fd69635d6a80b9563be6b7866e629987a7117f850204a3a0`, producto/manifiesto02. PG17 nuevo; runtime restringido donde el fixture lo declara y DI MFA sintética. No servicio/TLS/MFA nativo ni toda la suiteQuality. |
| [REGRESION.json](REGRESION.json) | Coordinador:97/97PASS,0FAIL/SKIP | Mismos binarios.30P01+38P02+18Datos+11Compensación; pruebas existentes repetidas sobre02, no97 pruebas nuevas. |
| [LEGACY-CLIENTE.json](LEGACY-CLIENTE.json) | Coordinador:PASS, flujo Python/PG17 sobre51 | Snapshot8colecciones/montajes/metadatos, seguridad excluida, replay/concurrencia, autorización/bypass/revocación, rollback de auditoría, tamaño, headers y recibos tras reinicio realASP.NET. No browser en esta ejecución. Wrapper privado sólo adapta la ubicación de herramientas ROOT ya fijadas y Lab propio; script compartido intacto. |
| [NODE-IMPLEMENTADOR.json](NODE-IMPLEMENTADOR.json) | Frontend:54/54PASS, JSX3sinwarnings |24nuevas+6cliente+24P01. IndexedDB doble de protocolo y hooks controlados; no navegador, PG o DOM real. Sus rojos/errores propios permanecen declarados. |
| [NODE.json](NODE.json) | Revisor:54/54PASS ejecutadas personalmente | Mismo alcance y fuentes finales; salida capturada en memoria con SHA,12pines antes/después exactos. No sumar108 pruebas diferentes. |
| [GUI](gui/result.json), [sanitizado](gui/browser-sanitized.json), [resumen](gui/RESULTADOS.md) | AgenteQA distinto del producto:PASS final03 | Windows11/Edge158.0.4370.45/PG17.11, runtime restringido.7GUIDcompleted/6rutas con bytes/SHA/longitud; rack19filas,2racks/3equipos/6puertos/2cables, componente separado excluido. Original exacto, EN/DE/ES, XSS, respuesta perdida/GET-only, históricoN/M, actual cambiado/originaligual, cliente/copia global, rack borrado/histórico, lector403. ReinicioASP.NET con PIDdistinto:4recibos/dosoriginales exactos. |

Cada ejecución final declara clúster/servidores propios detenidos, fuentes/artefactos sin cambios y sin acceso a VM/D. La GUI sí escribe intencionadamente login/preferencias, etapas, importación inicial, recibos/auditorías y mutaciones sintéticas. Seguridad y nombreHouse se conservan. Se conserva aparte el laboratorio manual P01/Demo50 de Wascar.

## Rojo, correcciones y fallos de fixture

[SECUENCIA.json](SECUENCIA.json), [RED puro](RED-PURO.json), [RED HTTP](RED-HTTP.json), [RED wait corregido](RED-WAIT.json), [primera30](PRIMERA-30.json) y [revisión01 de3](REVISION-01-3.json) mantienen los intentos sin convertirlos en resultados finales:

- Backend inicial:14/14fallos esperados contraP02 por método inexistente. Primer buildHTTP no compiló por cinco errores de nullable/nombres de tupla en las pruebas; no fue un rojo de producto.
- HTTP contraP02:14ejecutadas,1PASS/13FAIL. Doce fallos fueron404 de la ruta ausente; uno fue columnaSQL de fixture equivocada. El control de objeto desconocido pasaba ya con404 sin endpoint y no se vende como defecto corregido. Tras corregir el fixture, el foco de espera solo falla contraP02 por esperado403/actual404.
- Primera01:30ejecutadas,26PASS/4FAIL. Dos defectos reales de perfil y dos errores de fixture: `app_session.revoked_at` no existe; el observador del bloqueo no puede filtrar el texto de una consulta de otro rol. Corregidos con eliminación de sesión según protocolo existente y bloqueo medido por PID/`pg_blocking_pids`, sin privilegios o esquema nuevos.
- Revisión01:3ejecutadas,2fixturesPASS y un nuevo negativo real: `inventory:null` producía `NullReferenceException` en vez del rechazo de dominio. El segundo caso `connections:null` del mismo bucle no se alcanzó en rojo al fallar la primera aserción; ambos se ejecutan en el verde final.

| Hallazgo real | Reproducción | Corrección y disposición |
|---|---|---|
| R1: importación nativa del rack admitía un rack desconectado extra pese al perfil de cierre | Negativo puro sobre01 fallaba `Assert.NotEmpty`, bloqueos vacíos | Validación física y comparación exacta del componente reconstruido; PASS02. |
| R2: recibo con campos obligatorios de fila ausentes y hash recalculado se aceptaba; variante de inventario nulo escapaba | Falta de excepción y NRE observados sobre01 | Validación nativa antes de desreferenciar, sin catch globalNRE; generación y recuperación comparten el perfil; PASS02. |
| R3: adaptador frontend aceptaba antecesores desconectados extra | Foco propio del revisor y tres negativos del autor sobre fuente01 congelada | Comprobación exacta de sitios/edificios/salas además de dispositivos/racks; Node finalPASS. |

La recuperación de referencias de un rack borrado y el aviso histórico se completaron dentro de117/118, con negativos de listado/UI/caption antes de sus cambios y verificación real posterior. No se presentan como una fuga de datos.

[GUI-INTENTOS.json](GUI-INTENTOS.json) conserva dos fallos del guion, sin cambios de producto: selección del archivo antes de que el input estuviera habilitado; después, un oráculo suponía que la segunda descarga del mismo nombre crearía otra ruta. Un canario privado con página cargada demostró8GUIDcompleted sobre2rutas bajo CDPallow. Final03 identifica transferencia porGUID y mide bytes de la ruta tras cadacompleted. Los canarios sin página cargada no son mediciones válidas. Las siete transferencias finales no se convierten en siete nombres de fichero distintos.

## Límites y cierre

- Esquema51 sin nuevoDDL/dependencia. Source del rack≤32MiB/100000filas, salida≤4MiB/100000filas, sin truncación. Cliente y copia global conservan sus perfiles y límites distintos. El componente conectado puede incluir todo el cliente; el aviso lo dice.
- No se afirma catálogo global de archivos, retención nueva, paquete integral de servidor, instalación, Windowsreboot, TLS/MFA/DPAPI bajo servicio real, cambio de VM/D o aceptación/adopción de Wascar. P04 completo y paso90 aplazado conservan su estado.
- Nueva acción `inventory.rack.json.export`: metadatos y atomicidad probados aquí; evidencia/censo histórico A03 no se reescriben ni se re-acreditan por este productor.
- QA vio10capturas, coordinador2; sus encuadres limitados y mediciones DOM/archivo se distinguen en el resumenGUI. ObservaciónP3 diferida: barra lateral con literal largo; sin diagnóstico de origen/regresión o mediciones390px/responsive.
- La acreditación sólo corresponde a los seis checkpointsP03 tras revisión distinta. El ledger previo es2243/44=50,98/100 del cierre restante. Si la revisión los acepta, el incremento congelado es15/11, total2303/44=52,34/100; no un porcentaje global nuevo del producto ni puntos por botones/pruebas/capturas.
