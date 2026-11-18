# Conciliación F-10 · política confirmada de45días · v4 aplicada

12.11.2026. Versión explicada requerida antes de acreditar F-10.01. No es una nueva decisión de Wascar ni una nueva regla del producto.

## Antecedente y precedencia

La decisión de Wascar29.10 sustituyó MFA inmediato para todos por45días desde creación/activación y exención propia del administrador global del Systemhaus. La versión v2 del ledger alineó F-07; dejó en F-10 textos de obligatoriedad universal anterior y de excepción QA temporal. La v3 trató el archivo administrativo F01 y conservó esos textos. El plan numerado ya advertía de esta contradicción y ordenaba conciliarla antes de acreditar F-10.

La política implementada y confirmada no se cambia: lector/técnico/administrador de cliente deben usar MFA al vencer el plazo; cuentas existentes cuentan desde activación persistida; desactivar no reinicia los45días. El global exento necesita conjuntamente `systemhaus.manage` y `security.manage` globales y sólo puede usar esa exención para su propio factor. Administrar métodos ajenos exige `security.manage` global y sesión con MFA completado. Ninguna exención elimina un reenrolamiento pendiente.

## Cambio aplicado y límites

Nueva identificación: **RC-CIERRE-20261112-v4**, desde **RC-CIERRE-20261103-v3**. Conservar íntegro el ledger v3 y su hash/fingerprint en `evidence/s1-20261112/f10-01-administracion/baseline-v3/` antes de editarlo.

| Campo congelado de F10 | Alineación con la decisión confirmada |
|---|---|
| Título | Panel y política MFA con gracia45 y exención global, sin anunciar obligatoriedad inmediata universal. |
| Criterio de cierre | Panel/servidor aplican plazo y transición persistidos, exención por ambas capacidades, sesiones/revisión/último administrador protegidos y negativos revisados. |
| F10.03 | Transición de existentes/altas con sus fechas y exención global permanente confirmada; no una excepción temporal D7 que haya que eliminar. |
| F10.04 | Exigir factor a usuarios/técnicos/administradores de cliente al vencer45días, revocar password-only cuando corresponda y rechazar rutas alternativas; conservar la exención global explícita. |

F10.01/.02/.05 conservan sus textos y todos sus controles. Se alinean también los resúmenes mutable/current y la referencia D3/D7 para no repetir la contradicción. No se alteran otros resultados, IDs, pesos, dependencias, criterios de cobertura ni el denominador100. No se concede crédito por rebaselinar.

Tras dictamen favorable y pruebas, sólo F10.01 acredita su1/2existente:2279/84→2321/84,27,13→27,63/100 del cierre restante. F10.02–.05 siguen pendientes; no se acredita implementación/cierre/aceptación del módulo completo. La presencia del código en20 y el uso satisfactorio de MFA por Wascar no sustituyen la matriz restante.

Referencias: [decisión confirmada](DECISION-MFA-GRACIA-45-DIAS-29-10-2026.md), [cambio v2 previo](../evidence/s1-20261029/mfa-dashboard-codex/REBASE.md), [plan de este paso](PLAN-F1001-ADMINISTRACION-MFA.md). Estado: aplicada tras revisión distinta favorable. Se conservan el ledger anterior, su fingerprint y el diff exacto en REBASE.json; el fingerprintv4 es e7a85f3f5f95421bed4b4aecd190a2190910634be52f2208d3d8f59b101ae9ee. Rebase0puntos; crédito exclusivo del checkpoint.
