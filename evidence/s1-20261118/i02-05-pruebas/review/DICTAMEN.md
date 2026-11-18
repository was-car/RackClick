# Dictamen independiente · I-02.05 · tanda1

18.11.2026. **Favorable exclusivamente para esta tanda de cobertura y documentación.** Sin hallazgos bloqueantes. No completa55 ni56, no concede crédito, no habilita inversas nuevas o Rehacer y no acredita instalación ni aceptación de Wascar. Ambos pasos deben permanecer en progreso.

## Ejecución propia

Repetí los **cuatro casos del autor:4/4 PASS,0 fallos,0 omitidas, exit0**. Es una reproducción independiente con infraestructura nueva, no cuatro pruebas adicionales diseñadas por el revisor. Se reutilizó Quality ya compilado, con `dotnet test --no-build --no-restore --filter FullyQualifiedName~CompensationEvidenceConcurrencyTests`, TRX y un binlog único privados. No compilé ni restauré producto o pruebas.

Herramientas de ROOT fijadas por el lock: SDK10.0.401 y PostgreSQL17.11. Creé mi clúster/base con datos sintéticos; bootstrap48 con identidad propietaria separada y SQL de componente aplicado explícitamente. El runtime comprobado por conexión propia carece de superusuario, ownership de base/tablas, CREATE en public, CREATEDB/CREATEROLE, replication y bypassRLS. En ambas tablas de componente tiene SELECT/INSERT y no UPDATE/DELETE/TRUNCATE/REFERENCES/TRIGGER. Aislamiento READ COMMITTED.

Mi clúster quedó detenido: `pg_ctl status` devuelve3 y no existe su postmaster.pid. Los hashes de las fuentes y todos los archivos del directorio bin ensayado coinciden antes/después. La conexión sólo se pasó al proceso hijo; no se modificó el entorno del padre. Los secretos, TRX, logs y binlog permanecen en la ruta privada asignada.

## Hallazgos y límites

1. **Informativo — concurrencia acotada.** Las ramas commit/abort esperan un Lock observado en el PID real de la segunda conexión, verifican ganador, rechazo409 y contexto oculto404; las claves independientes avanzan mientras otra sección sigue produciéndose. La identidad repetida es `evidenceId/section`, no la de equipo/puerto. El404 del observador sólo acredita invisibilidad entre transacciones READ COMMITTED: no distingue el orden interno partes/manifiesto. El coordinador incorporó esa precisión a RESULTADOS antes de sellar esta revisión.
2. **Informativo — rollback del llamador.** El caso fuerza23505 por colisión de auditoría después de almacenar una sección y actualizar customer. El llamador hace rollback explícito; se compara la fila completa, la ausencia de partes/manifiesto nuevos y la evidencia previa de control. No prueba un handler v2 ni el rollback de su journal. La documentación conserva ese límite.
3. **Informativo — dependencia55.** El migrador permanece en48; el SQL de components sigue fuera de su lista y del glob SQL de primer nivel. Las búsquedas src sólo hallan referencias entre las clases de componente. No hay camino v2 integrado. Faltan productores/lectores semánticos, raíz12secciones, causalidad/autoridad, consentimiento, inversas33/8, Rehacer y GUI/manual completo. No se ejecutaron mutaciones de sensibilidad, pérdidas de conexión o pruebas de rendimiento máximo.

No confirmé un falso positivo que invalide los cuatro resultados dentro del alcance declarado. Los permisos efectivos se comprobaron además en la preparación de mi laboratorio; el guard de Open del test no sustituye esa calificación de infraestructura.

## Evidencia del autor revisada

Contrasté los nueve hashes de FUENTES, los siete de base55, la DLL ensayada y los cinco registros de ejecución. Leí el log de build con0 errores/avisos, el TRX4/4, el log HTTP20/20 y los JSON brutos de GUI: PASS, cuatro bloques, nueve tablas exactas, persistencia después de reiniciar su servidor, Edge157.0.4341.60 y0 excepciones JS registradas. Sus hashes coinciden con EJECUCIONES. **No repetí HTTP ni GUI**; sus resultados siguen atribuidos al autor. La revisión no es una aceptación visual general.

El manual limita correctamente el recorrido a ampliación/reducción puras v1 en español. Las163 pruebas unitarias,9PG y24 controles de55 se citan como evidencia anterior y no como ejecuciones nuevas. El crédito continúa0 y el índice del cierre restante permanece1447/42≈34,45/100; no es un porcentaje global de producto.

## Archivos y símbolos consultados

AGENTS/briefing, perfil QA y EQUIPO; planes55/56 y manual; Store (`WriteAsync`, `VerifyAsync`, `ReadParts`, `RequireTransaction`); Transport (validación, streaming, UTF8 y raíz); tablas/FK/CHECK/triggers de componente; `SchemaMigrations.Files/LatestVersion` y csproj; todos los símbolos de la nueva clase de concurrencia; `pg_support.Lab`; harness GUI, `durable`, soporte CDP y selección HTTP. VERIFICACION.json registra archivos, nivel de lectura, símbolos y SHA256 exactos.

Sin accesos a VM/D/QA, instalaciones, cambios de producto/metadata, commits o push por este revisor. Mis únicas escrituras son este directorio review y ROOT/.local/i0205-20261118/review-private. Los hashes documentales fijan la versión revisada; cualquier ajuste posterior de estado/enlace debe quedar en el delta de cierre del coordinador.
