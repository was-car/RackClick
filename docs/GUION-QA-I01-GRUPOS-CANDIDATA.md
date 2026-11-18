# Guiones de Deshacer grupos y recuperación · I-01.06

17.11.2026. Para Wascar y revisión. Se amplían los seis casos existentes QA112–117, sin añadir puntos ni casos nuevos. La guía interactiva sigue siendo [GUIA-QA-WASCAR.html](../GUIA-QA-WASCAR.html); la copia restaurada utiliza [GUIA-QA-RESTAURADO.html](../GUIA-QA-RESTAURADO.html).

## Antes de tocar datos

- Regenera con `C:/Python312/python.exe -B tools/windows/qa_guide.py` para la selección manual; para RC9 añade `--profile rc9`. Los CMD de QA ya regeneran su guía. No instala ni inicia un servidor por sí sola.
- Usa la URL y el entorno de la cabecera. Una VM nativa y el laboratorio local de esta guía no se intercambian. No uses D ni reinstales para obtener un botón.
- QA112–117 sólo dicen **DISPONIBLE EN TU SNAPSHOT** si la selección real tiene el manifiesto revisado y todos sus archivos correctos, además del marcador de cuentas preparadas. Si no, marca **Bloqueado** y para. Las selecciones actuales se conservan y estos seis casos continúan no disponibles en ellas.
- La disponibilidad es una medición al generar la guía. No comprueba servidor vivo, DB migrada o permisos actuales; confirma cuenta, cliente, URL y versión antes de probar. Un cambio posterior exige regenerar. No se cambia ningún resultado a Pass automáticamente.
- Usa Español, datos ficticios y perfiles de navegador separados para usuarios simultáneos. Dos pestañas del mismo perfil comparten cookies; QA115 usa esa propiedad expresamente.

## Recorridos por ubicación, botón y campo

Los pasos completos, con preparación y resultado esperado, están en las tarjetas de la guía. Esta tabla permite encontrarlos sin repetir sus instrucciones.

| Caso | Ubicación / acción | Preparación y resultado que contrastar |
|---|---|---|
| QA112 | Cliente → rack → **Editar grupos de puertos**; **Puertos a añadir** 0→1; **Guardar**; **Revisar Deshacer de grupos de puertos** | Sólo ampliar; anotar UUID. Casilla de revisión obligatoria, **Cancelar**/reabrir con mismos IDs. Confirmar Deshacer, recargar y contrastar desde otra cuenta; Lector sin edición. |
| QA113 | Mismo editor → **Añadir grupo** al final; Click-Click opcional; **Eliminar Grupo de puertos** → **Revisar objetos afectados** → **Confirmar eliminación** | Restaurar grupo/puerto/cable original mediante Deshacer. UUID, atributos y extremos conservados, sin desalojar otro cable. No forzar cortes para probar replay. |
| QA114 | Aviso bajo barra de inventario → **Recuperar operación pendiente** → **Consultar operación pendiente** | Sólo si existe pendiente de prueba. Guardada: recuperar recibo; sin resultado: conservar intención; cancelada: no reintentar. **Cerrar** no cancela. No interpretar error como éxito. |
| QA115 | Cliente original → recuperar/cerrar; cambiar cliente; segunda pestaña del mismo perfil → **Cerrar sesión**/entrar B; primera → **Actualizar** | B no hereda pendiente de A. Al volver a A se conserva la solicitud exacta. No provocar carreras o retirar permisos reales. |
| QA116 | Dos perfiles autorizados; A prepara Deshacer sin enviar; B cambia un dato del rack y guarda | Al observar revisión nueva, A no puede enviar borrador obsoleto. **Cancelar**/**Actualizar** conserva lo guardado por B y el puerto de A. Revocación sólo con fixture preparado. |
| QA117 | Cabecera de equipo → flecha **Bajar** una vez; tras confirmación recarga/segunda cuenta; **Subir** | Guardado real y orden persistente, mismos UUID/puertos/conexiones. Si hay incertidumbre, recuperar la operación original, no pulsar Bajar de nuevo. |

Si falta una operación pendiente o un segundo perfil, elige **Bloqueado** y anota «No ejecutado: falta preparación», no Pass. Las interrupciones y negativas técnicas previas no sustituyen tu observación manual.

## Conservar tus resultados

En cada tarjeta elige **Pass**, **Not Pass** o **Bloqueado** y escribe la observación a la derecha. Pulsa **Guardar copia de mis resultados** en la barra superior. Para recuperar usa **Recuperar copia** con el JSON del mismo entorno y confirma la importación. Se conservan casos retirados y los no incluidos en la copia. Una importación válida sustituye sólo los registros incluidos; conserva otra copia antes si deseas retener dos observaciones del mismo caso.

La clave de almacenamiento y el formato no cambian. Al cambiar el texto del guion o la versión, la guía avisa para volver a probar y mantiene resultado/notas anteriores. Manual y RC9 tienen registros separados. No incluir contraseñas, cookies, OTP ni tokens.

## Identidad y alcance de la selección

Registro en `docs/QA-CASOS-WASCAR.json:inventoryGroupUndoBuilds`: manifiesto `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`, servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, frontend `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`, esquema48 y76 payloads (58servidor/18frontend). No es el hash de un instalador.

El directorio seleccionado debe ser el laboratorio identificado o una versión hija directa de `versions`; se conservan los formatos existentes de selección. Debe llevar `manifest.json` junto a `server/` y `frontend/`. Un hash declarado sin los archivos, un manifiesto diferente, un archivo ausente/extra/alterado o una ruta reparse no habilitan estos guiones. No se crea selección ni se copia automáticamente una candidata.

Se reutiliza la prueba de producto [paso49](PASO-049-CANDIDATA-DESHACER-GRUPOS.md). Este paso prueba la guía, su compuerta y conservación de notas; no ejecuta PostgreSQL, no reensaya Windows/MFA, no toca D ni ofrece un paquete nuevo. I01.07 y aceptación del resultado completo mantienen su alcance.
