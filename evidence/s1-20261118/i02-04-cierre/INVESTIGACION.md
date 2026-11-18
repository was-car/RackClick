# Investigación reutilizada y decisiones

Se reutilizan los contratos 52/53/54, Npgsql directo, productores nativos, auditoría/operaciones v1 y documentación primaria ya consultada en las tandas de componentes. No se añade dependencia ni se sustituye PostgreSQL por otra base.

- [PostgreSQL17: transacciones](https://www.postgresql.org/docs/17/tutorial-transactions.html), [locks](https://www.postgresql.org/docs/17/explicit-locking.html), [JSON](https://www.postgresql.org/docs/17/functions-json.html): evidencia y consumo en la misma transacción; valores externos parametrizados y tablas/identificadores desde listas cerradas.
- [pg_dump17](https://www.postgresql.org/docs/17/app-pgdump.html), [pg_restore17](https://www.postgresql.org/docs/17/app-pgrestore.html): excluir sólo TABLE DATA de tres colas, conservar definiciones e historial, preparar permisos y validar después bajo owner separado. No renovar TTL, epoch o xids históricos.
- [Npgsql](https://www.npgsql.org/doc/basic-usage.html): conexión/transacción del llamador, lectores y streams acotados, savepoints y parámetros. NUMERIC grande permanece en PostgreSQL/JSON textual sin conversión decimal de C#.
- [Configuración oficial xUnit/VSTest](https://xunit.net/docs/config-runsettings): colecciones secuenciales para no compartir accidentalmente el fixture; las pruebas de concurrencia conservan sus transacciones simultáneas. No se modifican timeouts/locks del producto para obtener verdes.

Se eligió integrar los componentes revisados, registrar una migración49 aditiva y conservar los paquetes48. El rechazo de un payload o de un conflicto no sustituye el positivo de una inversa prometida.
