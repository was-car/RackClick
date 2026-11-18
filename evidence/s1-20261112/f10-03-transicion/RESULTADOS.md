# F-10.03 · transición de cuentas a gracia de 45 días

12.11.2026 · **Cerrado técnicamente con revisión independiente favorable.** Producto, SQL, GUI e instalador20 conservan sus bytes. No se consultó D ni otra VM/instalación.

## Resultado actual

Los **cinco casos nuevos pasan**, incluidos en **31/31 de regresión afectada**, sin omitidos:14administración+2cierre34+7gracia+3HTTP+5nuevos. No sumar ambas ejecuciones como36casos únicos.

1. **Migración auténtica:** base nueva con SQL001–014 y sus digests reales, sin columna `created_at`; el migrador actual aplica15–48. La cuenta antigua conserva fecha desconocida NULL e identidad; el cliente sentinel no cambia. No se crea ninguna política al migrar. Tras activación explícita por el helper, se obtiene gracia45; repetir migración/activación con una nueva fuente runtime no mueve fecha ni límite.
2. **Alta administrativa HTTP real:** una cuenta creada antes de activar la política ya tiene fecha conocida, pero usa activación+45. Otra, creada por el mismo endpoint con rollout de fixture anterior, usa creación+45. El replay de la petición conserva usuario, fecha, deadline, revisión y auditoría. `CreationHost` desactiva el proveedor; la política se activa explícitamente en laboratorio, sin atribuirlo al arranque productivo.
3. **Desactivar sin renovar plazo (dos casos):** cuenta antigua NULL y cuenta nueva con fecha posterior al rollout. Se conserva el deadline al quitar factor, recomponer `PostgresStore`, repetir activación y entrar de nuevo por el login real del almacén durante la gracia.
4. **Exención vigente, distinta de D7:** tras500días desde rollout el global por ambas capacidades puede desactivar su factor propio y entrar durante esa exención. La política sigue activa. Retirar `systemhaus.manage` global por la API del almacén termina la exención: la sesión password-only deja de ser válida y el siguiente login exige enrolamiento. El nombre del grupo no concede un bypass.

## Investigación, ejecución y límites

Se reutilizan SQL015, el migrador48, `CreateUser`, `EnsureMfaGracePolicy` y el contrato público. No se añadió dependencia, biblioteca ni nueva política. [Fuentes oficiales y hashes](FUENTES.json). La conciliaciónv4 ya distinguía la exención confirmada de la antigua excepción temporal; no hay otro rebase ni aprobación pendiente sobre los45días.

El primer intento dio4PASS/1FAIL al recomponer el fixture con `NpgsqlDataSource.ConnectionString`, que omite la contraseña. Se corrigió sólo el fixture para usar su configuración original privada, conservando `PersistSecurityInfo=false`. Se conservan el resultado y el binario de ese intento; no es una fase roja de producto. Las dos compilaciones terminaron sin errores ni advertencias, con binlogs privados. Resultado final y regresión usan el mismo binario definitivo.

La prueba de migración prepara14 con SQL e historial auténticos y usa el migrador real hasta48; no es el instalador Windows ni un Restore. El cliente sentinel no equivale a comparar un inventario completo. La recomposición usa nuevas conexiones/fuente al mismo PG, no un reinicio de Windows o SCM. Los calendarios antiguos se preparan explícitamente en los fixtures; no se espera45días reales. Factores/sesiones verificados del laboratorio son sintéticos. No se simula pérdida de claves, DPAPI ni identidad de servicio. El ensayo Edge34 y la concurrencia35 se reutilizan por fuente invariante, no se atribuyen como ejecución nueva.

La obligatoriedad completa y rutas alternativas del paso37 y el cierre conjunto38 siguen pendientes aunque se repitan pruebas de gracia como regresión. Tampoco se acredita instalación/adopción manual.

## Conciliación final

Tras revisión favorable se acredita únicamente F10.03 pending→done con1/2 existente:2363/84→2405/84, **28,13→28,63/100 del cierre restante**. No es porcentaje global del producto. V4,53resultados/280checkpoints/100puntos y pesos invariables; sin commits/push.

[Plan](../../../docs/PLAN-F1003-TRANSICION-GRACIA.md) · [matriz](MATRIZ-CRITERIO.md) · [pruebas](PRUEBAS.json) · [reutilización](REUTILIZACION.json).
