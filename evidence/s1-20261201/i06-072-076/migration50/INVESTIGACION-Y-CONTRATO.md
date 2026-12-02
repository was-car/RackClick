# I06 · migración aditiva50 · investigación previa

01.12.2026. Encargo del coordinador: corregir el rechazo del journal del traslado de hardware comercial independiente de sala, reproducido por API. Trabajo sólo en R (`C:/RackClick_SVR/.local/github-installable-20261112/worktree`); sin instalación, compilación, laboratorio propio, VM, D, QA, commits ni publicación. Las pruebas PostgreSQL las ejecuta el coordinador.

## Material consultado y decisión

Leídos AGENTS.md, BRIEFING-MAESTRO, CONTINUIDAD-CODEX, S1-FUNDAMENTO, lecturas iniciales y README del servidor; encargo acotado y PLAN-I06-PASOS-072-076. Inspeccionados `SchemaMigrations.Apply`, `InventoryStore.MoveRoomHardware`, `PublishForwardCompensationEvidence`, `CompensationJournalEvidenceRepository.SealPrepared`, `CompensationSchemaAdministration.Schema49`, `FamilyLRules.IsRoom`; SQL017/042/045/049 y components históricos del journal (storage/reducer/rowshape/scope/effect); pruebas nativas existentes de esos componentes y `CompensationMigration49Tests`.

Fuentes oficiales PostgreSQL17 consultadas 01.12.2026: [ALTER FUNCTION](https://www.postgresql.org/docs/17/sql-alterfunction.html) permite renombrar la función existente; [JSON functions/operators](https://www.postgresql.org/docs/17/functions-json.html) documenta la comparación JSONB y la eliminación de un conjunto cerrado de claves. Se reutilizan validadores nativos y el runner de migraciones con SQL incremental/digest. No se incorpora dependencia, extensión, código externo ni cambio de licencia/versiones de herramientas.

049 conserva un rechazo explícito a cualquier `device.move` con hardware_profile_key no NULL. Se decide preservarla por `ALTER FUNCTION ... RENAME TO rc_comp_journal_effect_valid_v49` y crear wrapper con el nombre público anterior. Cualquier TRUE de49 sigue siendo TRUE; la única extensión es el traslado documentado de dispositivo final independiente de sala. 001–049 y todos los components permanecen inmutables.

## Contrato de la extensión

- Dirección original, comando exacto device.move, captura original; almacenamiento/contexto/recibo/auditoría/rowshape válidos mediante el validador histórico.
- Exactamente un evento U de inventory_device, ID/ordinal exactos del recurso y sin eventos adicionales, ni transitorios. En ese caso old_json/new_json son también las imágenes primera/última del reducer.
- Imágenes completas; identidad, ámbito y todos los campos salvo room_id/sort_order exactamente iguales en JSONB, incluidas propiedades, hardware_profile_key y revisión generada/registrada.
- kind endDevice y room_id no NULL en ambas imágenes; rack_id, size_u, mount_parent_id, mount_slot_key NULL. Perfil existente, sellado y mount_kind de FamilyLRules.IsRoom: wall/pole/din/floor/tabletop. No desktop/rack/assembly.
- Salas origen/destino actuales del mismo Systemhaus/cliente. Scope completo del journal válido y postimagen actual exacta mediante el validador de scope/live existente. No cambiar captura, consentimiento ni autorización.
- Función SECURITY INVOKER, search_path pg_catalog,public; ninguna ampliación de permisos ni escritura de inventario por la migración.

## Cruces detectados antes de editar

`SchemaMigrations.cs` es el único registro de aplicación: LatestVersion y lista Files. El csproj ya incluye database/*.sql. Se notificó ownership de esas dos referencias mínimas al coordinador; resto concurrente conservado.

`CompensationSchemaAdministration.Schema49` exige registered==49 y exactamente49 recibos; registrar50 sin adaptar esa guardia bloquearía GrantRuntimeAsync/ValidateRestoreAsync con compensation_schema49_required. Hallazgo comunicado al coordinador antes de editar; la adaptación requiere ownership distinto/asignado, no se amplía silenciosamente el encargo. `CompensationMigration49Tests` también fija LatestVersion49; su arnés requiere tratar explícitamente el nuevo máximo sin alterar SQL histórico.

## Verificación y límites

Hasta esta nota: sólo inspección de fuentes/Git y consulta oficial; ninguna prueba PostgreSQL, build, HTTP, navegador o instalación ejecutada por este agente. Pendientes: aplicación49→50 y recibo/digest/repetición/rollback, delegación49 sin cambios, positivo hardware de sala y negativos de campos/perfil/assembly/scope/IDs/eventos extra, permisos runtime, flujo API original y regresión pertinente. El coordinador conserva la autoridad sobre laboratorio, compilación y evidencias de ejecución.

Progreso: esta corrección no acredita por sí sola puntos ni cambia el índice de cierre; referencia vigente al iniciar I06:41,42/100 del cierre restante. Integración instalada/aceptación de Wascar pendientes.

## Implementación entregada al coordinador

El coordinador amplió expresamente el ownership a `CompensationSchemaAdministration.cs` (guardia estricta50 y diagnóstico) y `CompensationSchemaCommand.cs` (únicamente el diagnóstico50 en su allowlist). Aplicados esos cruces sin tocar Tables, grants ni las reglas de restore. La guardia exige registered==50 y los recibos exactamente1..50 antes de invocar Apply, que sólo puede verificar sus digests. No acepta49, futuras versiones, huecos ni actualización implícita.

Archivos de producto editados: nuevo `050-room-hardware-move-journal.sql`; dos referencias mínimas en `SchemaMigrations.cs`; guardia `Schema50` y sus dos llamadas en `CompensationSchemaAdministration.cs`; una alternativa del filtro de diagnósticos en `CompensationSchemaCommand.cs`. Baselines de los tres C# guardados de forma privada bajo R/.local/i06-migration50-before-20261201. Diff propio contra esos baselines en DIFF-PROPIO.patch; no se atribuyen diffs previos del árbol concurrente.

Verificación efectuada por este agente: siete comprobaciones estáticas PASS (`static-inspection.json`) de registro50 ordenado/completo, existencia de los SQL, diff mínimo del registro/CLI, preservación SHA256 de049 y effect49, y espacios finales; `git diff --check` de los tres C# sin salida y código0. No equivalen a ejecución PostgreSQL. SQL050 SHA256:70d3d4eccb3d45b31c474f85f6863e6c5ee2c7d1a3a910b4b8f2924828a8638c. Build/PG/API/runtime/regresión/revisión independiente quedan a cargo del coordinador y del revisor; no se declaran ejecutados por este agente.

Hallazgos: P1 funcional, bloqueo original de traslado por effect49, mitigación preparada en050 pendiente de ejecución; P1 de integración, bloqueo de grants/restore por guardia49 al registrar50, corregido de forma estricta y pendiente de verificación real. Los asserts LatestVersion49 de CompensationMigration49Tests requieren adaptación explícita por el coordinador, que asumió ese archivo. No se modificaron pruebas históricas ni documentación/ledger/QA globales.

Límite observado en revisión independiente: la rama nueva exige `scope_valid`, que usa `live_valid` y el capture_xid de la transacción actual. Su admisión50 es por tanto de publicación forward dentro de la transacción original; no es un verificador histórico genérico postcommit. La búsqueda de consumidores actuales identifica sólo el guard forward de `InventoryForwardCompensationEvidence`; undo/redo emplean sus validadores de frame/current y necesitan su propia regresión real. La delegación TRUE49 conserva su comportamiento anterior. Se comunicó esta salvedad al coordinador antes de su ejecución; no se ha atribuido una revisión funcional PostgreSQL al revisor por haber leído el SQL.

## Adaptación posterior del arnés de migración (ownership adicional)

El coordinador asignó posteriormente sólo `tests/RackClick.Quality.Tests/CompensationMigration49Tests.cs`, conservando estables los hashes de los cuatro archivos de producto. Copia previa privada en el mismo directorio .local; diff separado DIFF-PRUEBAS.patch. Se conservan ocho Facts, los tres métodos negativos completos de digest48/runtime/identificador de rol, el hash048 y todos los asserts de aislamiento de la fuente48. El helper actual `Apply49And50` exige LatestVersion50; el alias histórico Apply49 se mantiene documentado para ocho llamadas de CompensationBackupRestoreTests sin editar esa otra clase. Nombres de los tests y comentarios ahora explican49+50.

El registro se comprueba por LatestVersion50, existencia050, hash histórico049 fijo y recibo50 igual al digest del archivo050 distribuido. La repetición conserva ambos digests49/50 y exactamente50 recibos; rollback devuelve la fuente48 y comprueba ausencia de ambas funciones del parche. Se añadieron cinco controles estáticos PASS en test-adaptation-static.json: ocho Facts, tres negativos exactos, hash048 conservado, espacios finales y cuatro hashes de producto sin cambios; `git diff --check` correcto. SHA256 del test adaptado:06e3ea93c65d0fa1cfb89cadff7a693b316c77d2c1296904797a5e97d5531f94. Este agente no compiló ni ejecutó los tests; el coordinador hará dotnet test con fuente48 aislada.

Inspección de dependientes sin editarlos: `CompensationBackupRestoreTests` usa el alias ocho veces, no fija el total49 y conserva su rechazo de fuente48. `CompensationSchemaCommandTests` usa Open/Sql y contiene una matriz distinta del lector de backups:45..49 aceptados,50 rechazado. Esa matriz concuerda todavía con el límite explícito49 de `MfaBackupInventoryCommand.ValidateSchemaVersion`; por tanto la publicación50 de esta corrección no habilita por sí misma backup50. Se informó al coordinador; no se relajó ese contrato ni se tocó producto para ampliar alcance.
