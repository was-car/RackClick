# Paso 40 · reautenticación de operaciones con MFA

16.11.2026 · F-11.02. **Cerrado técnicamente con revisión independiente favorable.**

Se reutilizan las12entradas existentes de reautenticación y el coordinador aprobado en39. Las comprobaciones de13familias cubren pausa durante MFA, mismo actor, cancelación y otra identidad, sin reenvío automático. Se añadió la entrada local que faltaba en el alta de usuarios: contraseña del operador separada y efímera, relectura del diario/lista y continuación sólo para el actor original. Textos EN/DE/ES y clases RC9 conservados.

Los dos ajustes de revisión del alta —callback fuera de scope y limpieza de contraseña al cambiar de cuenta— tienen negativos previos y pasan corregidos. La regresión final incluye1129pruebas Node sin omitidas. Las pruebas de callbacks extraídos no son montaje React; el ensayo Edge/PG tiene su recibo propio y límites en la evidencia.

[Matriz de las13entradas](../evidence/s1-20261116/f11-02-reauth/MATRIZ-FAMILIAS.md) · [plan](PLAN-F1102-REAUTENTICACION-FAMILIAS.md). D, instalaciones y paquetes20 conservados. Variante frontend privada; sin commits, publicación o despliegue.

F11.03–.05 y los hitos del resultado completo mantienen su evaluación independiente. Siguiente:41/F-11.03, borradores/journal/recarga y segunda sesión.

Edge/PG17.11 nuevo:1Fact/3comprobacionesPASS para alta y preferencias; login común1/6reutilizado con alcance de ejecución parcial declarado. Hashes antes de ejecutar; DI/loopbackHTTP, no ensayo nativo/TLS. [Resultados y límites](../evidence/s1-20261116/f11-02-reauth/RESULTADOS.md).

Acreditado sólo F11.02:30,13→**30,63/100 del cierre restante**, por el1/2existente. No porcentaje global nuevo del producto.
