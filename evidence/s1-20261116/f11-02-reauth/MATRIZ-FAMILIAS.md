# F-11.02 · familias de reautenticación

El requisito se aplica a13entradas:12existentes y el alta añadida. El acceso inicial queda en F11.01. Los métodos ejecutados son los cuerpos reales de las fuentes listadas, con `RackClickApi` real y202→verify→me; setters, alcance, lecturas y diario son seams. **No es montaje React ni PostgreSQL por cada fila.**

Cada fila tiene tres casos: pausa sin autoridad/continuación, finalización con mismo actor, y rechazo de otra identidad o cancelación. Reautenticar no envía la operación pendiente. Las12entradas existentes pasaban antes de cambiar producto; no se presentan como12bypasses corregidos.

| Familia | Fuente/entrada | Continuación permitida después de MFA y mismo actor | Evidencia anterior reutilizada |
|---|---|---|---|
|Nombre/operación base|ServerApp.jsx, NameDialog.reauthenticate|Desbloquear el diálogo; reintento explícito|api.test/pending-journal y F11.01|
|Operación incierta de inventario|OperationDialog.jsx, authenticate|Desbloquear el diálogo original; no execute automático|operation-dialog-context y inventory-operation-status|
|Alta de usuario|AdminUsers.jsx, reauthenticate **nuevo**|Releer diario y lista autorizada, mantener intención sin contraseña; consulta/reintento explícitos|test_admin_user_onboarding y test_admin_group_receipt1449; nuevo Edge|
|Contraseña de usuario|AdminUserPassword.jsx, login|Releer usuarios; no reset automático|admin-user-password, navegador histórico por contraseña|
|Estado de usuario|AdminUserState.jsx, login|Releer usuarios; no cambio automático|admin-user-state, navegador histórico por contraseña|
|Sesiones de usuario|AdminUserSessions.jsx, login|Releer selección; no revocación automática|admin-user-sessions, navegador histórico por contraseña|
|Favoritos|InventoryCatalogFavorites.jsx, authenticate|Releer diario/favoritos del actor y cliente|catalog-favorites, navegador histórico por contraseña|
|Plantillas privadas|InventoryPrivateTemplates.jsx, authenticate|Releer diario/modelos del mismo actor|private-templates/private-template-rename y navegador histórico|
|Configurador privado|InventoryPrivateTemplateEditor.jsx, authenticate|Releer diario/configuración con signal y scope vigentes|private-template-configurations|
|Plantillas compartidas|InventorySharedTemplates.jsx, authenticate|Releer diario/modelos del ámbito original|shared-templates|
|Preferencias|UserPreferences.jsx, authenticate|Releer diario/valores propios; no ajuste automático|user-preferences y nuevo Edge|
|Paleta de puertos|UserPortColors.jsx, authenticate|Releer diario/colores propios|user-port-colors969|
|Paleta de categorías|UserCategoryColors.jsx, authenticate|Releer diario/colores propios|user-category-colors1089|

Los textos «navegador histórico» describen evidencia de reauth por contraseña, no ejecución nueva con MFA. Las pruebas Node pertinentes se repitieron en la regresión final94archivos/1129casos, sin sumarlas a otra regresión superpuesta. F11.01 conserva la cobertura común de enrolamiento/verificación/recuperación, respuesta final y generaciones; no se reimplementa ni se repite cuatro veces por fila.

Dos negativos adicionales sobre el alta nueva prueban que un callback fuera de scope no cierre otra identidad y que el reset de scope limpie la contraseña efímera del operador. Rojo39PASS/2FAIL→verde41/41 tras corregir ambos puntos; no se extiende por analogía a todas las carreras de F11.03.

## Límite con el paso41

Pérdida/reanudación de respuesta, journal completo al recargar, intenciones de otra sesión y ciclos A→B→A de todos los componentes requieren su propia matriz F11.03. El adaptador `userStatus` no comprueba actor después del await; la UI `recover` sí comprueba `current()`. Se conserva como foco para41, sin afirmar un bypass demostrado en esta pantalla.

La preparación Edge detectó además que el nombre puede rellenarse antes de terminar la carga inicial de usuarios y después quedar vacío por el `setUsername` inicial. Se ajustó el arnés para esperar el botón habilitado antes de escribir, como los navegadores anteriores. No se atribuye ese intento al fallo de reauth ni se cierra la cuestión general de edición durante carga; queda registrada para41.
