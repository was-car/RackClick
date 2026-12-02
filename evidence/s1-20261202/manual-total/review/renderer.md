# Referencia HTML · revisión estática independiente

02.12.2026 · `/root/p05_global_review`. Alcance: `build_total_reference.py`, `total_reference.js`, `total_reference.css` y el harness `check_total_reference.mjs`. Sin cambios de autoría ni ejecución de producto.

## Defectos detectados y corrección contrastada

1. La primera lectura de `windowsCards()` sólo incluía fields/actions/states/cliInterfaces/operations/suboperations, por lo que omitía los nuevos once grupos de `windows.errors` de la navegación y búsqueda. Se comunicó antes del cierre. La versión revisada añade `errors` y muestra `resolution` y `safeRetry`.
2. El primer `entry()` reducía disponibilidad a scope/edition/note; ocultaba `availability.variants` de New/Restore. La versión revisada usa el árbol de disponibilidad y conserva esas variantes visibles.

Estas omisiones eran de exposición documental; no se presentaron como fallos operativos de Windows ni como una regresión reproducida de RackClick.

## Gate y seguridad inspeccionados

- El builder contrasta referencias JSX/instancias/descriptores/operaciones/fábricas con conjuntos del AST y comprueba huellas actuales de las222 fuentes. Comprueba que capítulos y traducciones requeridas existan; un ID desconocido no cuenta como vínculo válido. Los dominios dinámicos no enlazados se enumeran, no se borran del denominador.
- `boundNodeCount` cuenta sitios únicos del mapa, no el número de veces que se repiten en fichas. Un campo y una acción pueden compartir sitio sin aumentar ese conteo. Las clases pendientes se separan de sitios ligados.
- `independentReviewAccepted` y `totalCoverageClaimed` se mantienen false; el renderer conserva el aviso de revisión. Cero unbound por sí solo no se transforma en100% de funciones/pruebas/adopción.
- El contenido se crea con `textContent`/nodos DOM, sin insertar nombres de usuarios, mensajes o código técnico mediante `innerHTML`. El JSON incrustado escapa `<`, `>` y `&`, y el documento genera hashes CSP para CSS/JS; `connect-src 'none'` evita que este manual consulte un servidor.
- El mapa se identifica como documentación de fuentes, no captura ni interfaz que ejecuta RackClick. Distingue vocabulario literal no necesariamente expuesto y condiciones de cada pantalla.
- La navegación abre el fragmento y el cambio de idioma preserva filtros; se retiene el estado abierto/cerrado de detalles antes/después de imprimir. Se verifican en el harness IDs únicos, destinos de fragmentos, nombres accesibles de inputs/selects y búsqueda literal. El revisor leyó ese harness; la ejecución real de Edge corresponde al coordinador.

Sugerencia no bloqueante: `sourceLink()` apunta a `blob/main`, que puede cambiar después. Una entrega documental fijada sería más durable si sus enlaces de producto usaran el commit de `productBaseline` además de publicar SHA256. La referencia local RC9 generada ya usa una copia fijada.

## Comando realmente ejecutado

`C:/Python312/python.exe -X utf8 -B tools/docs/build_total_reference.py --check` devolvió exit1 durante edición concurrente: sólo `index.html` difería, con87contratos,1059sitios ligados,0unbound,0pending y `totalCoverageClaimed=false`. Se informó al coordinador; no se interpretó ese resultado como un check final verde ni como fallo de producto. Tras las correcciones/regeneración debe repetirse sobre la entrega congelada.

El coordinador comunica pruebas reales Edge `file://` de la referencia actualizada, incluidas las once fichas de errores y variantes. Esta nota no convierte esos ensayos ajenos en una ejecución propia del revisor.

| Fuente estática corregida | SHA256 |
|---|---|
| `tools/docs/total_reference.js` | `f073085b01691644c65fd8e39e0df79c3b4ec9440debaff570e3b7748d5f8369` |
| `tools/docs/build_total_reference.py` | `1647aefdf36e99a8ed6601546f473b1e478cac8800240bb012066a7de54c190c` |

Sin DB, VM, build, servicio, cuentas, secretos o ejecución de aplicación. Dictamen estático favorable a las correcciones señaladas; el sellado final espera las últimas fichas, check reproducible y evidencia de navegador. Sin puntuación nueva.
