# Investigación previa y decisión · I-02.03

18.11.2026. Se reutilizan catálogo/contratos/dictámenes52/53 y el resultado49 de la candidata48. Antes de redactar se contrastaron Execute/Revision/LockOperation, RequireCurrentSession/Can, CompensatePorts y las dos inversas puras, editor/ConfirmReserved, filas/SQL y escrituras administrativas.

Fuente primaria consultada: [PostgreSQL17, Explicit Locking](https://www.postgresql.org/docs/17/explicit-locking.html). Los locks de fila protegen objetos existentes; el orden consistente reduce deadlocks y un aborto aún es posible. Se usa para concretar orden, relectura y tratamiento de conflictos, no para afirmar atomicidad de un flujo que aquí no se ha ejecutado.

[PostgreSQL17, Transaction Isolation](https://www.postgresql.org/docs/17/transaction-iso.html): ReadCommitted puede observar cambios entre sentencias y relee una fila actualizada después de esperar. Decisión: lock de cliente para escritores cooperantes, filas/anclas/conjuntos releídos bajo locks y comparación después de espera. Una fila ausente no se convierte en bloqueada; PK/INSERT/FK y transacción resuelven carreras de identidad, sin UPSERT.

Se reutilizan de53 OWASP Transaction Authorization y clock_timestamp, y de52 RFC9110/Microsoft CompensatingTransaction. No se copió código externo ni se instaló dependencia/versión nueva. Licencias y mantenimiento de librerías existentes no cambian.

Alternativas descartadas: igualdad sólo de campos editados, refetch de plantilla latest, UPSERT, borrar ocupante para liberar sitio, snapshots del navegador o helper read+edit aplicado ciegamente a una inversa que borra entidades. Se mantiene Npgsql/SQL y se fija protocolo por efecto.

Hallazgo de composición: InventoryStore.Execute actual toma operación→cliente→identidad y no casa SHARE. AdminGrantWrites/AdminGroupMembers y rutas relacionadas toman casa UPDATE. La nueva vía propuesta debe adquirir casa SHARE antes de cliente para ordenar revocación/autoridad; no se presenta como protección ya instalada. Adaptación y pruebas con rutas de administración/import/mantenimiento quedan para55–56.

No se ejecutó PostgreSQL/HTTP/GUI/VM o código de producto. Los controles de54 son documentales/fuentes e integridad. Los resultados49 y observaciones históricas46/47 conservan su fecha, binario y límites; no se transforman en ejecuciones nuevas.
