# F11.03 · matriz de conservación y reutilización

16.11.2026. Los callbacks/seams Node no equivalen a trece recorridos montados en navegador. Se conserva lo ya probado; no se reimplementa MFA ni la GUI RC9.

| Familia / frontera | Evidencia reutilizada | Contraste de esta tanda |
| --- | --- | --- |
| Coordinador HTTP, restauración y logout | api.test, coordinador39 y familias40 | 24 nuevos negativos/controles de transporte: generación, actor y CSRF, fetch/JSON/error tardíos y sesión del mismo actor renovada mediante /me. |
| Systemhaus y nombres de clientes | Diario pending-journal, contratos de recibo y NameDialog | 20 focos de callbacks reales: write durable, notificación, ejecución, remove y cambios A→B→A/objeto/unmount; respuesta de /me ajena y lectura del diario tardía. |
| Operación de inventario | operation-dialog-context, inventory-instant-context, inventory-operation-status | Fuentes de controles de journal/actor se reutilizan; la consulta mantiene uncertain=true cuando la nueva frontera rechaza una respuesta obsoleta. Los nueve negativos existentes pasan sin relajar expectativas. |
| Alta de usuarios | Contratos admin-users y 24 casos previos onboarding/receipt;13familias40 | userStatus comprueba actor después de transporte personalizado; logout no borra una sesión posterior. Edge real detiene carga inicial, contrasta input readiness y conserva borrador nuevo en la vista. Contraseña nunca entra en diario. |
| Contraseña administrativa | Adaptador/journal y recibos existentes | Nuevo scope actor/API, lock propio y guardias tras journal/login/recibo. Parte de65focos comunes; no persistencia de contraseña. |
| Estado administrativo | Adaptador/revisión/último administrador existentes | Mismas barreras, estado sucio reiniciado al sustituir scope. Parte de65focos comunes. |
| Sesiones administrativas | Adaptador/journal y selección existentes | Mismas barreras y consulta de sesiones tardía aislada. Parte de65focos comunes. |
| Favoritos de catálogo | catalog-favorites y contrato compacto existente | Barrera después de journal y antes del POST; finish/conflicto/auth y API sustituta. Parte de124focos de catálogo. |
| Plantillas privadas | private-templates y rename previos | Barreras equivalentes; rename conserva las aserciones y deja de esperar un GET obsoleto impedido por el guard. |
| Configuración privada | private-template-configurations, payload efímero | No se añade blueprint al diario; barrera prePOST existente se conserva. Reauth/API y refresh tardíos contrastados. |
| Plantillas compartidas | shared-templates, corrección histórica de journal | Patrón existente reutilizado; scope incorpora API y reauth no aplica fuera de vista. |
| Preferencias personales | user-preferences y diarios por actor existentes | Sin cambio de producto del hook: Edge/IndexedDB/PG nuevos contrastan pérdida postcommit, recarga, segunda sesión, otro dueño y regreso al dueño; consulta/reintento explícitos, request/body/revisión inmutables. |
| Paleta de puertos | user-port-colors969, diarios compactos y familias40 | Sin modificación: regresión actual y contratos de scope existentes. No se declara navegador nuevo de esta familia. |
| Paleta de categorías | user-category-colors1089 y familias40 | Sin modificación: regresión actual y contratos de scope existentes. No se declara navegador nuevo de esta familia. |

Las trece entradas de reautenticación son las del test reauthentication-families (fundamento e inventario incluidos); la fila de coordinador describe una frontera transversal, no una familia adicional ni puntos nuevos.

## Límites del borrador

La intención ya registrada conserva actor, UUID, revisión y contenido permitido. notRecorded no significa cancelación. Cambiar de vista o recibir una respuesta incierta no autoriza reenviar por otra identidad. Un borrador aún no enviado se mantiene mientras sigue abierta su vista; cerrar/cancelar expresamente puede descartarlo. Recargar restaura el journal compacto, no contraseñas, TOTP, blueprints ni snapshots de inventario. No se añade edición sin conexión.

## Evidencia histórica separada

Los cierres históricos de favoritas, privadas, configuración, preferencias, paletas y controles administrativos que identificó el mapa de lectura F1103 se reutilizan como antecedentes. Las ejecuciones actuales son sólo las registradas en EJECUCIONES/INTENTOS y los resultados de los workers. No se convierten logs de2026-10 en pruebas nuevas.13callbacks no significa13navegadores ni toda aceptación instalada.
