# I02 · Catálogo finito y semántica de Rehacer · v1

17.11.2026. **Definición técnica revisada independientemente; Rehacer sigue sin implementar ni estar disponible.** Resultado del paso52/I02.01. Desarrolla el §6 del contrato sin recortar Undo/Redo ni alterar I01, los permisos, el modelo físico o el ledger. Las decisiones de diseño de este documento son del coordinador, no una aceptación inventada de Wascar.

## Base y alternativas

Se conserva ASP.NETCore/.NET10, Npgsql directo, PostgreSQL17 y una transacción por comando. I01 ya cerró técnicamente las inversas puras de grupos; también existe compensación acotada de atributos de puertos. No hay Rehacer general. La evidencia de código y candidata se identifica en el expediente de52; no se equipara con lo instalado en D.

Se contrastaron tres enfoques: copiar una pila/snapshot offline (incompatible con §6 y cambios ajenos); invertir cualquier JSON o compensar recursivamente cualquier recibo (la evidencia/reglas no lo permiten); y **compensación tipada por comando, con recibo causal del servidor**. Se fija el tercero, que amplía la arquitectura existente sin nueva biblioteca o motor. El rechazo de una variante pendiente no la excluye del contrato ni cuenta como Undo cumplido.

## Universo finito y estado observado

[CATALOGO-COMPENSACIONES-I02.json](CATALOGO-COMPENSACIONES-I02.json) enumera exactamente los **33 tipos** de `InventoryStore.Apply` en la fuente fijada de R; no son33funciones nuevas ni puntos. Ocho variantes explicitan atributos/roles de puerto y ediciones de grupos. Una ampliación del despachador exige conciliar este catálogo; no permite una regla implícita «todo comando es invertible».

| Familia | Tipos observados | Undo hoy | Regla de desarrollo pendiente |
|---|---|---|---|
| Jerarquía | site/building/room create/update/delete; rack create/update/assignRoom | No implementado | Restaurar/quitar sólo filas y relaciones demostradas; padres/dependencias/ocupación actuales. No borrar descendientes añadidos por otro usuario. |
| Equipo genérico | device create/update/move/reorder | No implementado | Misma identidad; filas y contexto original de rack/sala/montaje/orden. No reconstruir un orden viejo sobre equipos ajenos. |
| Hardware real | rack.createHardware; device.createHardware | No implementado | Perfil/revisión/UUID y subgrafo exactos; cotas, soporte/slot/U y capacidad actuales. No generar desde la versión más reciente del fabricante. |
| Catálogo/plantillas | device.createFromCatalog/PrivateTemplate/SharedTemplate | No implementado | Subgrafo creado exacto y procedencia/versiones; permisos actuales de la fuente. No recrear con otra definición ni borrar el original de la plantilla. |
| Puertos | ports.update | Parcial | Seis campos status/label/color/face/poe/watts y aliasRJ45 derivado están acotados. powerRole/properties editables siguen pendientes; no se vuelven editables los metadatos físicos protegidos. |
| Grupos | device.editPortGroups | Parcial | Crecimiento/reducción puros cubiertos por I01. Mezclas, renombre/prefijo, orden de grupos/puertos y retype compatibles del editor genérico siguen incluidos como pendientes. |
| Cables | connections create/createBatch/update/disconnect/reconnect | No implementado | Fila, UUID, fechas y ambos endpoints/ordinales exactos; atributos, reservas, ocupación y compatibilidad vigentes. Lote completo o nada. |
| Borrado | rack.delete; device.delete; devices.delete | No implementado | Evidencia completa del subgrafo y enlaces incidentes externos; no UPSERT, recreación parcial o desplazamiento de ocupantes. |
| Duplicación | rack.duplicate | No implementado | Sólo el subgrafo duplicado, con IDs originales del duplicado; nunca tocar el rack fuente. |
| Control inverso | operations.compensate | Despachador acotado | Sólo las variantes actuales. La inversa del recibo de Undo se expresa mediante Rehacer tipado pendiente, no recursión automática. |

**Rehacer: no implementado en ninguna fila.** La tabla distingue inspección estática de ejecución: no se han enviado33peticiones para afirmar todos sus errores HTTP. Un422seguro sólo prueba rechazo cuando se ejecuta su negativo, no cumplimiento de una inversa prometida.

No son mutaciones a deshacer: lecturas, previews, consulta de recibo y cancelación previa al commit. Un no-op de datos no autoriza rebobinar auditoría/revisión. Importaciones, merge/paquetes de campo, cargaJSON/demo, backup/restore y administración/seguridad no pasan por este despachador; mantienen sus obligaciones específicas. Este catálogo no los declara implementados ni acepta excluir alcance futuro. Un backup restaurado nunca se convierte en «Deshacer todo» del cliente.

## Definición de Rehacer

Se nombran **O** (operación original confirmada), **U** (Deshacer confirmado de O) y **R** (Rehacer solicitado). R es un **nuevo comando**, con nuevo requestId/clave idempotente, nueva revisión y auditoría. No es reintentar O, borrar U del historial, restaurar un proyecto completo o reutilizar una contraseña/estado de seguridad anterior.

Nombre de trabajo reservado: `operations.redo`, **no añadido al despachador/OpenAPI** por52. Payload de diseño cerrado: `{ "operationId": "UUID-del-Deshacer-U-confirmado" }`. El servidor resuelve O mediante U y su evidencia propia. El navegador no suministra before/after, cuerpos originales reinterpretados, IDs a restaurar, snapshots o permisos. DTO/resultados/esquema final deberán implementarse y probarse en I02.03–.05, sin anunciar esta propuesta como API disponible.

R reproduce el efecto de O sólo sobre el conjunto probado y autorizado; utiliza after(O) como objetivo y after(U) como precondición, con todas las dependencias vigentes. Mantiene los UUID originales cuando restaura entidades retiradas y su atribución/fechas documentadas; UUID ocupado/reutilizado, padre desaparecido o hueco ocupado son conflicto, no motivo para crear otro ID o desconectar a un tercero. Auditoría/recibos de O/U permanecen inmutables; fechas del nuevo evento y revisión sí son nuevas.

## Precondiciones obligatorias

1. O y U existen, están confirmadas y coherentes, pertenecen al mismo actor/Systemhaus/cliente y a una variante admitida. U demuestra qué invirtió de O. Un administrador no adquiere por serlo la facultad implícita de rehacer operaciones ajenas.
2. Para un nuevo R, revisión esperada exacta = revisión agregada vigente del cliente = revisión after(U). Es la política conservadora actual de §6, incluso si otra escritura afectó otro rack del mismo cliente. No se inventa granularidad por rack en este bloque.
3. Comparar after completo, estado actual, identidades y dependencias bajo locks consistentes. No confiar en etiquetas, números `gn`, timestamps del navegador o coincidencia parcial de atributos. Nada de UPSERT, merge automático o «liberar sitio».
4. Sesión vigente, Origin/CSRF, ámbito y permisos actuales, antes y después de esperas y antes del commit. La capacidad depende del efecto real: eliminar sitios/edificios/salas/racks/equipos exige `inventory.delete`; editarlos/crearlos/conectarlos exige `inventory.edit`, más acceso a fuentes cuando aplique. Reducir grupos por `device.editPortGroups` conserva su regla read+edit, **no** se le impone delete. El helper actual de compensación read+edit no se reutiliza a ciegas para nuevas inversas que borren entidades.
5. Revalidar conectores/caras, PoE/watts, power roles/AC/DC, perfiles y montajes. No normalizar valores históricos fuera de la regla que la evidencia demuestra. NULL,0 y decimal o aliasRJ45 históricos no se homogeneizan.
6. Toda destrucción/restauración con impacto requiere revisión nueva del alcance exacto; los extremos reservados necesitan el consentimiento nuevo definido en I02.02. No reutilizar un token de preview/consentimiento de O o U, quitar reservas o aceptar un «confirmado» genérico. Evidencia o consentimiento incompletos → no aplicar, pendiente contractual.
7. Validar límite/versionado/completitud de evidencia antes de escribir. Si los recibos o la evidencia caducaron/desaparecieron, no reconstruirlos desde el navegador ni prometer30días/30niveles como garantía de Rehacer. Su retención efectiva y diagnóstico se deben probar al implementar.
8. Cambios, relación causal, revisión, auditoría y recibo se confirman en una transacción. Un fallo de validación/auditoría deja cero cambios; sin restauración parcial, éxito falso o «mejor esfuerzo» por elemento.

## Idempotencia, incertidumbre y repetición

| Situación | Semántica fijada |
|---|---|
| R todavía no enviado | Revisión/actor/cliente/consentimiento vigentes; nueva intención sólo tras revisión explícita. |
| U incierto | Consultar/reintentar/cancelar la intención original de U. No generar R hasta conocer su commit. |
| R incierto | Conservar cuerpo, actor, cliente, clave y ETag originales; consultar recibo, reintentar o cancelar esa intención. Nunca enviar O otra vez como sustituto. |
| R ya confirmado, respuesta perdida | Mismo actor/clave/digest devuelve el recibo guardado, con autorización actual. No repite efectos ni exige falsamente que la revisión global siga siendo la de R. El cliente carga después la vista actual si hubo más cambios. |
| Clave reutilizada con otro cuerpo/revisión | Conflicto; no ejecutar una variante distinta bajo la misma identidad. |
| Edición revocada pero lectura conservada | Consulta del resultado original con lectura si sigue autorizado; replay/cancelación con capacidad de escritura requerida se deniegan. Un403no significa cancelación ni borra el journal. |
| Otro commit antes del primer R | Borrador inválido/conflicto; conservar diagnóstico. No renovar automáticamente revisión/cuerpo para forzar R. |
| Otra cuenta/cliente o cambio observado A→B→A | Invalidar candidato/draft; una intención incierta sigue ligada al actor original. No adoptar callbacks/resultados en la nueva vista. |
| Estado ya parece after(O), sin recibo confirmado de R | No inventar éxito/idempotencia por apariencia. Verificar precondiciones y recibos; conflicto o investigación explícita. |

Tras recargar o entrar de nuevo como el mismo actor, la futura disponibilidad de Rehacer debe poder recomponerse desde el último U propio confirmado, su evidencia y revisión vigentes en el servidor; no desde una pila o snapshot del navegador. La consulta de elegibilidad y su DTO se implementarán con I02.03–.05;52no crea una ruta nueva. Sin elegibilidad demostrada se muestra no disponible, conservando cualquier solicitud incierta separadamente. La respuesta de R debe validarse por actor/cliente/solicitud/operación/revisión y variante/IDs antes de mostrar guardado: unHTTP200mal formado sigue siendo incierto, no éxito.

Después de R, el próximo Undo/Redo sólo puede apuntar al nuevo recibo causal admitido, con evidencia tipada y todos los fences otra vez. No se deduce que `compensate(compensate(x))` funcione. Puede haber secuencias confirmadas O→U→R→U2→R2, pero cada flecha exige una operación/consentimiento nuevo; no se implementan esas flechas ni una pila multinivel en52. La relación causal debe ser acíclica y validarse con referencias acotadas del servidor; una cadena corrupta no autoriza recorrer historial indefinido.

No se fija un límite comercial nuevo de30niveles ni se promete Undo ilimitado. Se define una candidata elegible por actor/cliente/revisión a la vez bajo el fence vigente; no una sustitución del historial global ni un recorte del alcance de operaciones pendientes. Un límite funcional adicional o exclusión de operaciones requerirá decisión expresa de Wascar y una conciliación del contrato, nunca una etiqueta «unsupported» usada para darlo por cerrado.

## Evidencia y pruebas que exigir al implementar

Para cada fila/variante prometida: original/Undo/Redo y revisión identificados; igualdad exacta de filas/IDs/atributos/fechas/endpoints; autorizaciones durante esperas y antes del commit; cambios ajenos, UUID reutilizado, evidencia corrupta/caducada, slots y extremos ocupados/reservados, concurrencia, replay y fallo de auditoría. Añadir GUI con confirmación de alcance y disponibilidad por candidata real, recarga/otra sesión y guion manual sin perder resultados. Estas son obligaciones pendientes, no nuevas pruebas ejecutadas en52.

Errores conservarán las categorías existentes (sesión/ámbito/permisos, precondición/revisión, conflicto, evidencia/payload). No se inventan códigos de producto ya disponibles para un comando que aún no existe. Códigos/DTO definitivos y migración de evidencia se fijan con la implementación y sus negativos, manteniendo mensajes sin secretos.

## Continuación y estado

I02.02 define evidencia y consentimiento de variantes mixtas/reordenadas/reservadas; I02.03 cierra comparaciones, capacidades y locks; I02.04 implementa alcance pendiente sin recorte implícito; I02.05 prueba/integración/GUI/manual; I02.06 revisa el resultado completo. Este documento sólo resuelve I02.01 tras revisión independiente.

No cambia D, aplicación, SQL, endpoints, instaladores, dependencias, catálogoQA o resultados de Wascar. Las inversas ya acreditadas se conservan; las pendientes permanecen visibles. La adopción y QA manual final continúan pendientes.

[Revisión independiente](../evidence/s1-20261117/i02-01-catalogo/review/DICTAMEN.md). Sólo definición I02.01; I02.02–.06, implementación y aceptación pendientes.
