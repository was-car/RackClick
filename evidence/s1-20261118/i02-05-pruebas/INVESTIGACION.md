# Investigación previa · I-02.05 · 18.11.2026

Se reutilizan los contratos52–54, el plan55, sus siete componentes/tests/SQL y el dictamen de bases, además de los fixtures HTTP y GUI v1 ya usados en49. El SQL de evidencia sigue fuera del migrador48: se aplica expresamente sólo al laboratorio nuevo. Npgsql directo, PG17.11, SDK10.0.401; ninguna dependencia nueva.

- PostgreSQL17, [comprobaciones de unicidad](https://www.postgresql.org/docs/17/index-unique-checks.html): una inserción que colisiona con una transacción no confirmada espera; el resultado depende de su commit o abort. Decisión: probar ambas ramas y observar un bloqueo real, sin inferirlo de una pausa fija.
- PostgreSQL17, [pg_stat_activity y snapshots](https://www.postgresql.org/docs/17/monitoring-stats.html#MONITORING-PG-STAT-ACTIVITY-VIEW): el observador consulta PID y tipo de espera mediante sentencias independientes, evitando mantener una transacción de observación con un snapshot de estadísticas reutilizado. Plazos acotados para no colgar el laboratorio.
- Pruebas locales previas de transporte/almacén55: se reutilizan sus resultados para corrupción, contexto, savepoint y permisos del componente. No prueban lectura semántica de filas, autorización de inventario, ni las inversas nuevas.

Se adapta la infraestructura de pruebas propia: permite aislamiento y comparación con el recorrido v1 sin introducir otra biblioteca, servicio o licencia. La nueva cobertura observa el componente almacenado; no amplía sus atribuciones a comandos/HTTP. Una identidad de evidencia reutilizada no equivale a una identidad de equipo/puerto reutilizada.
