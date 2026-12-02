# I-03.03 / paso60 · Preparación y reutilización

Fecha del encargo: 30.11.2026. La hora efectiva de cada ejecución queda en `startedUtcMeasured`/`finishedUtcMeasured`; no se sustituye por la fecha del encargo.

Alcance asignado: «Cubrir grupos gn repetidos, conservación al editar y revalidación de enlaces al cambiar rol». Sólo nuevo runner de pruebas, evidencia de esta carpeta y laboratorio privado propio. Producto, SQL, dependencias, herramientas compartidas, ledger, QA, instaladores, D y VM fuera del encargo. Sin build, instalación, commit ni push. La revisión independiente y el cierre formal pertenecen al coordinador.

## Investigación reutilizada antes de ensayar

Se leyeron las instrucciones actuales de `AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, continuidad, inicioS1, contrato, mapaRC9/R3, aceptación, fundamentoS1, hoja de ruta, progreso y equipo/skills. Se contrastó `docs/PASO-058-MATRIZ-RC9-CONECTORES.md`: `gn` empieza nuevamente en cada grupo; el UUID del grupo y el del puerto identifican los extremos.

La investigación se limita a reutilizar el código y fixtures ya mantenidos: `test_inventory_postgres.py` (`InventoryPostgres`, `same_gn_batches_target_ids_and_explicit_group_type`, `edit_groups_add_two_preserves_ids_attributes_and_connection`, `port_poe_off_preserves_watts_and_face_identity`, `power_roles_revalidate_existing_link_and_do_not_accept_poe`), `test_hardware_fixed_power_role.py`, `pg_support.py` y la receta nativa49 de `tools/verify_inventory_compensation_roundtrip.py` (`prepare`). Estos resultados anteriores se consultan como antecedentes: **no se cuentan como pruebas recién ejecutadas**.

Decisión: una clase/runner focal nueva reutiliza `InventoryPostgres` para HTTP y `pg_support` para el clúster/servidor; no se ejecuta discovery sobre su clase histórica ni se añade ninguna biblioteca. Se adaptan únicamente los nombres nuevos de DB/owner/runtime al sufijo32 requerido por el CLI49. Tras `grant_runtime`, se usa el CLI existente `--compensation-schema` con `operation=prepare-runtime` para corregir los permisos amplios del fixture histórico y exigir `compensation_runtime_prepared`. El runtime de cada caso carece de superusuario, propiedad, CREATE, CREATEDB, CREATEROLE, replicación y BYPASSRLS; se mide SELECT/INSERT sin UPDATE/DELETE en las21tablas de evidencia49 y una conexión real de runtime intenta DDL, que debe ser denegado.

No cambia tecnología, versión, licencia o dependencia. No se necesita un build. Las rutas de SDK/PG se leen del lock de ROOT; nunca se presupone que R tenga herramientas instaladas. MFA se desactiva explícitamente sólo en los procesos nuevos del laboratorio. El transporte es HTTP loopback Development y no certifica HTTPS de producción.

## Casos nuevos

| Caso | Obligación que comprueba |
|---|---|
| `repeated_gn_id_ranges_and_invalid_batches` | Dos grupos del mismo tipoRJ45 con `gn1..4` repetidos; rango2–3 por UUID/grupo explícitos; el otro grupo permanece exacto. Mixto, duplicado, vacío, tipo incorrecto, grupo incorrecto, UUID ausente y rango sólo por `gn` rechazan sin filas parciales. |
| `growth_reorder_preserves_identity_attributes_and_cables` | Crecen ambos grupos y se invierte el orden de grupos/puertos. UUID, `gn`, PoE/watts, cara, etiqueta, color, propiedades y cables conservados; sólo cambia `sortOrder` de retenidos. PoE off mantiene watts/cara/UUID. Reinicio del servidor y lector scoped independiente ven el proyecto exacto. |
| `compatible_roles_persist_and_incompatible_batch_rolls_back` | Roles genéricos inlet/unspecified compatibles persisten; outlet/inlet ya conectados se revalidan. Lote con primer puerto libre y segundo incompatible revierte rol/etiqueta de ambos. Enum inválido y PoE sobre power rechazan. Persistencia exacta tras reinicio. |
| `group_type_edit_revalidates_existing_power_link` | Convertir un grupo power conectado aRJ45 rechaza por enlace incompatible y revierte también metadatos de otro grupo del lote. La misma edición con tipos compatibles se confirma. |
| `fixed_hardware_roles_and_structure_remain_bound` | ArubaJL682A sellado conserva inlet y estructura; el mismo rol permite editar etiqueta. Un power genérico mantiene rol editable, pero debe respetar el inlet del hardware conectado. |
| `customer_scope_and_read_only_capability` | Editor scoped escribe en su cliente; lector con read sin edit recibe403 y cliente oculto devuelve404 en lectura/escritura. UUID ajeno en segundo lugar y retención ajena en edición de grupos rechazan íntegramente. |

Los negativos comparan en memoria el proyecto completo y filas exactas de `customer`, todas las tablas `inventory_*`, `operation` y `audit_event`, incluyendo evidencia49. Los positivos focales comprueban revisión+1, una operación, una auditoría, actor/requestId/operationId y revisiones antes/después exactas. Los fallos sin sanear quedan en privado; la evidencia pública guarda hashes/conteos de las filas y los IDs sintéticos necesarios. No se entrega un dump de esas bases.

## Receta

```powershell
C:/Python312/python.exe -B .local/github-installable-20261112/worktree/development/server/tests/test_i03_group_role_matrix.py --workspace C:/RackClick_SVR --dll C:/RackClick_SVR/.local/github-installable-20261112/worktree/development/server/src/RackClick.Server/bin/Release/net10.0/RackClick.Server.dll --output C:/RackClick_SVR/.local/i03-groups60-20261130/author-01 --report C:/RackClick_SVR/evidence/s1-20261130/i03-03-grupos-roles/author-01.json
```

El runner exige directorio privado y reporte nuevos; rehúsa sobreescribir otra ejecución. El pin esperado de DLL49 es `92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d`. Guarda hashes de fuentes, binarios, configuración y toolchain. Un pin falso se rechazó antes de crear laboratorio o reporte; AST y `--help` se comprobaron antes del ensayo PG.

## Límites

No pruebaGUI, Click-Click visual, HTTPS productivo, instaladorWindows49, MFA, VM, D, redes externas, todos los tipos/fabricantes o aceptación de Wascar. No transforma los ensayos históricos en resultados nuevos. Los casos separados crean DB/cuentas nuevas; la persistencia se verifica reiniciando los servidores de esos laboratorios propios.
