# P02 · resultados, atribución y límites · pasos 108–113

01.12.2026. FocoQuality38, regresión59 y GUI final tienen recibosPASS sobre candidata02. **Dictamen independiente favorable al cierre técnico108–113, sin bloqueantes abiertos en el alcance revisado.** El coordinador integra producto y consolida su acreditación; este informe es mantenido por el agente documental `/root/p02_documentation`. [Manual](../../../docs/P02-PREVISUALIZACION-108-113.md) e [investigación y archivos/símbolos consultados](INVESTIGACION.md).

## Resultado funcional comprobado en el alcance de los recibos

El código revisado añade inspección autorizada y de sólo lectura del original por aparición, tres listados paginados (`records`, `connections`, `occupations`), filtros que conservan todos los propietarios/usos de una referencia y visor completo del original por textoUTF-8 o hexadecimal. El presupuesto estructurado100000 y los literales8192 tienen avisos explícitos. La proyección diagnóstica no se pasa al normalizador ni se usa para insertar inventario. Los archivos incompatibles siguen pendientes; la corrección externa crea otra etapa sin borrar la anterior.

El panel retira la confirmación de un plan cuando cambia la revisión del Systemhaus. Actor/House/sesión/capacidades e integridad siguen siendo comprobados por el adaptador y el lector autorizadoP01. El original exacto y el JSON normalizable son conceptos separados: preservar bytes/hash no afirma que pueda confirmarse el inventario.

## Hallazgos y gravedad

| ID | Gravedad y efecto | Disposición contrastada |
|---|---|---|
| H1 | Media. Filasnull de conexiones nativas o equipos/puertosRC9 podían escapar de la inspección anterior al guardado y evitar conservar el original autorizado. | Señalado por el revisor. Corrección focal de validación de dominio. El coordinador ejecutó RED contraP01 y el caso final `NullRowsStillStageOriginalWithBlockedReceipt` pasa en02. |
| H2 | Media. Una cadena con surrogate escapado no emparejado podía compartir identidad diagnóstica con otra cadena válida que contenía su literalJSON; el agrupado de propietarios/usos se volvía ambiguo. | Detectado por el implementadorbackend. RED contra01 conservado; fuente02 separa `rawLiteral`/`decodedString` en la clave diagnóstica. Caso puro finalPASS, sin reescribir el original. |
| H3 | Media. Clientes nativos con el mismoUUID emitían claves de fuente duplicadas y el adaptadorP01 rechazaba el recibo antes de montar el visor, pese al original guardado. | Reproducción del revisor y REDHTTP contra01. Fuente02 proyecta claves distintas para fuentes duplicadas en recibos nuevos e históricos y añade `import_original_id_duplicate`, sin reescribir DB/envelope/original/hash. Ambos casosHTTP finalesPASS; recuperación histórica probada con fixture sintético, no con actualización instalada. |
| H4 | Sin defecto de producto acreditado. Una aserción del fixture esperaba sólo `id` en el listado `ids`, aunque también corresponde incluir `groupId`; otro fixture intentaba insertar un segundoSystemhaus incompatible con el arnés. | Coordinador corrigió sólo las expectativas/preparación del fixture y separó dosHarness; ambos focos pasan contra01. No se cuenta como dos correcciones de producto. |
| H5 | P3visual, diferido. Barra horizontal de página observada a1440px con contenido largo. | Visible en capturas; sin medidasDOM, ensayo390px o contrastebaseline para atribuir origen/regresión. Se conserva para contraste posterior; no se cambiaCSS/GUI aprobada por conjetura. |

La revisión descartó dos hipótesis tras contrastar el adaptador: `RackClickApi.request` ya fija actor/CSRF/generación y rechaza su cambio durante la respuesta; el adaptadorP01 admite metadatos hasta el límite32MiB, no8192. Se registran como hipótesis retiradas, sin cambio exigido ni supuesto fallo nuevo.

## Construcción y secuencia de pruebas

[BUILD-01.json](BUILD-01.json) y [CANDIDATE-01.json](CANDIDATE-01.json) conservan la primera construcción aislada completa para reproducir defectos; no está instalada ni adoptada. [BUILD.json](BUILD.json) y [CANDIDATE.json](CANDIDATE.json) fijan la nueva `candidate51-p02-02`:79archivos,61servidor/18frontend, esquema51, SDK10.0.401/Node24.21.0; SQL001–051 y dependencias sin cambios. Manifiesto `8759547a33a0f60928c2ddc9b02cfccd75c7c7c51a51fe28d865bad78be31a6a`, DLL `f86406945808a5cf82ec38bf4b7e6de85fc2a73af4eb3a6de5795786d74ac664`, frontend `053219318a194307eb061b687b819169a39c9774ccdb2150e5ace96fbaae53b4`. No está instalada y no sustituye el laboratorio manualP01/Demo50.

| Ejecución | Actor y resultado conocido | Atribución/límite |
|---|---|---|
| RED inicial contraP01 | Coordinador:35casos fallan por ruta/método ausente; tres entradasnull terminabanHTTP503 antes de la corrección. | Contraste negativo histórico de este lote; no35pruebasPASS ni una ejecución finalP02. |
| Primer foco contra01 | Coordinador:36casos,33PASS/3FAIL. | Alias de hash real y dos fixtures incorrectos diferenciados. No sustituye el foco final. |
| Foco rojo de correcciones | Coordinador comunica5seleccionados contra01:2fixturescorregidosPASS y3FAILesperados para aliasUnicode y clavesduplicadasnuevas/históricas. | Correcciones agrupadas de producto sujetas a verificación02. |
| Node de revisión independiente | Revisor `/root/p02_gap_map`:54/54PASS,14P02+24P01+16Data, una ejecución. | [Dictamen final](review/DICTAMEN.md) identifica comando y hash de log privado. El documentalista no ejecutó esos tests; históricos repetidos no se cuentan de nuevo como pruebasP02. |
| Quality finalP02 | Coordinador:38/38PASS,22puros+16HTTP; salida0, sin omitidos/fallos. | [QUALITY-FOCAL.json](QUALITY-FOCAL.json), esquema51 y PostgreSQL17.11nuevo; DLL/manifiesto02 exactos. Autoridad/rollback de otros casos históricos se atribuye aparte, no es toda la suiteQuality. |
| GUI final02 | AgenteQA `/root/p02_http_tests`, distinto del implementador:PASS en Windows11/Edge158/PostgreSQL17.11. | [gui/result.json](gui/result.json), [recibo saneado](gui/browser-sanitized.json) e [informe de encuadres](gui/RESULTADOS.md); nueve capturas vistas por el documentalista. Una corrida, sin build/instalación/QA deWascar. |
| Regresión final02 | Coordinador:59/59PASS,0fallos/omitidos. | [REGRESION.json](REGRESION.json):30P01+18Datos+11Compensación. Mismo testDLL `8bcd7e44…`, DLL y manifiesto02; entradas intactas y laboratorio propio detenido. Es regresión de capacidades existentes, sin nuevo crédito por repetición. |

Los rojos, contraP01 y candidata01, y los cambios exclusivos de fixture constan en [SECUENCIA.json](SECUENCIA.json). [NODE.json](NODE.json) fija los54PASS del revisor; frontend/app son los mismos en01 y02. [FUENTES.json](FUENTES.json) identifica14fuentes/pruebas del lote reflejadas entre raíz y worktree con hash idéntico; preserva diferencias previas y no afirma compilación completa de la raíz. [Diff de archivos existentes](DIFF-EXISTENTES.diff). No se suman intentos repetidos ni botones como progreso. La regresión de rollback a mitad, auditoría, locks y revocación reutilizaP01; no se afirma que el agente documental haya repetido esos ensayos.

GUI recorrió35registros/30conexiones/58grupos y todos sus extremos; filtros con2propietarios/3usos sin elegir dueño. Verificó textoUTF-8/BOM mayor8192 y hexadecimal completos por páginas, descarga exacta, EN/DE/ES yXSS. Sus4originales quedaron exactos en el servidor; hubo4stages y1plan,0commits de importación/0auditorías decommit. Demo50 nativa se cargó intencionadamente sólo en esta base nueva: cambió la revisión, retiró la confirmación y produjo412 con revisión vieja o actual frente al plan viejo. La cuenta sin transferencia recibió403. Login/preferencias de idioma sí cambiaron; seguridad y nombreHouse se conservaron. Laboratorio/servidores/Edge propios quedaron detenidos. No es el laboratorio manualP01/Demo50.

Las nueve imágenes son capturas reales sintéticas inspeccionadas con `view_image`. EN/DE/ES muestran rótulos y página25–30/30; propietarios/usos muestran total2/3 y primera ficha; staleES muestra aviso y controles bloqueados. Los PNG de hex/JSONinválido muestran encabezados/intervalos, con contenido bajo el viewport; el llamado `p02-original-text-es.png` sólo encuadra una lista de usos. Los hechos de recorrido completo proceden del ensayoDOM/oracleSQL, no de esos encuadres. El manual conserva pies limitados y no recrea la GUI.

## Cobertura108–113 por contrastar al cierre

| Paso | Resultado responsable | Evidencia y estado |
|---|---|---|
|108 /P-02.01 | Original/hash íntegros aunque JSON no se normalice; límites y null controlados. | Quality38 yGUI PASS ligados a02, con cierre independiente favorable del conjunto. |
|109 /P-02.02 | Todas las apariciones, enlaces, extremos, propietarios/usos y original completo; recortes/presupuesto explícitos. | Casos finales de alias/duplicados/páginasPASS yGUI/capturas con límites declarados. |
|110 /P-02.03 | Incompatible permanece pendiente; preview bloqueado; otra etapa para origen corregido; sin falso commitparcial. | CasoHTTP final de correcciónnueva+commitcompleto/originalanteriorPASS;GUIsincommit con etapa nueva y originales intactos. |
|111 /P-02.04 | Revisión distinta retira confirmación; actor/permiso/sesión se revalidan en lectura y commit. | GuardasP02 yGUI PASS; revalidación/locksP01 conservados en la selección final59PASS. |
|112 /P-02.05 | Negativos simultáneos, determinismo, referencias, grupos y dobleocupación sin perder original; cero restos ante fallo. | Quality38PASS más regresiónP01/Datos/Compensación59PASS, incluida atomicidad/rollback/auditoría pertinentes. |
|113 /P-02.06 | Revisión distinta, manual/QA/continuidad/changelog y evidencia por candidata. | [Dictamen favorable](review/DICTAMEN.md) para108–113; capturas vistas. Consolidación de registros compartidos por el coordinador. |

## Trabajo documental propio y ensayos no ejecutados

Leídos plan/ledger, documentación vigente y nueve fuentes de producto detalladas en `INVESTIGACION.md`. Se contrastaron rótulosEN/DE/ES con los módulos de palabras, camposDTO con backend/OpenAPI/adaptador, protocolo de consulta/filtros y las nueve capturas reales. Las tres únicas escrituras propias son este informe, la investigación y el manual.

Verificación documental propia mediante script de sólo lectura enviado a `C:/Python312/python.exe -B -`: **PASS**,3archivosUTF-8 sinNUL/U+FFFD ni fences desequilibrados,43enlaces locales existentes, seis pasos108–113 presentes,38casosQuality/59regresión únicos yPASS según recibos,54Node y9PNG concordantes, pinesDLL/manifiesto/frontend02 iguales entre los recibos. Las imágenes se inspeccionaron con `view_image`. El primer control documental detectó dos encabezados residuales de estado preliminar, corregidos antes delPASS; no fue un fallo de producto. Este control no ejecuta esos tests ni prueba de nuevo el producto.

No ejecutados por el documentalista: build/publish, Node, Quality, HTTP, PostgreSQL, GUI o instalación. No se declara nueva instalación/actualización/servicio/HTTPS/MFA nativo, backup/restore integral, rebootVM, sesión manual deWascar, aceptación o adopción. No se accede ni se modifica D, VM, laboratorio manualP01/Demo50, cuentas o resultados personales. No se publican credenciales, originalesprivados, logsni binlogs. Las imágenes finales deben ser capturas reales sintéticas inspeccionadas, nunca recreaciones.

## Métrica y siguiente paso

La conciliación del coordinador acredita únicamente los seis checkpointsP02: `2183/44=49,61/100` anterior → `2243/44=50,98/100` del cierre restante, incremento `15/11`,135done/145pending y22resultados puntuados.53tareas/280subpasos/100puntos y sus pesos se conservan; este encargo documental no modifica el ledger ni inventa un porcentaje global del producto. Paso90aplazado, aceptaciónobjetivoP01/P02 y adopción final siguen pendientes deWascar.

Siguiente114/P-03.01. El coordinador consolida ledger/QA/continuidad/changelog, que no pertenecen a este encargo documental. D, VM y laboratorio manualP01/Demo50 permanecen fuera del ensayoP02. Aceptación/adopción deWascar no se sustituyen por estos recibos técnicos. SHA-256 del dictamen final leído: `3d0781e97504f2a0789ec5505ebe54d00fe10ae9e38da44ddee27cc5cb830397`.
