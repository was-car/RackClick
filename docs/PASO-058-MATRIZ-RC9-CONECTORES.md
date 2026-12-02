# Paso58 · Matriz de conectores, caras, roles y presets de RC9

19.11.2026. Enumeración I-03.01 de la RC9 adoptada. No modifica D ni implementa reglas nuevas. Estado formal tras dictamen: [evidencia](../evidence/s1-20261119/i03-01-rc9/RESULTADOS.md).

## Base exacta y alcance

La fuente integrada y el HTML distribuido se verificaron contra sus hashes de adopción y producen la misma enumeración al ejecutar sus constantes/funciones puras. Resultado: **10 tipos, 33 presets, 7 categorías, 84 definiciones de grupos y 452 puertos de preset**. No son 33 modelos comerciales nuevos ni 84 grupos UUID persistidos. El índice de definición identifica la posición en la plantilla; `gn` vuelve a 1 en cada definición y no identifica por sí solo un puerto. El servidor conserva su grupo UUID explícito.

[Matriz completa JSON](MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json) · [ejecución y rangos de fuente](../evidence/s1-20261119/i03-01-rc9/EJECUCION-REFERENCIA.json).

## Tipos y estados normalizados

| Tipo RC9 | Rótulo original | Cara | Rol eléctrico en el editor |
|---|---|---|---|
| `rj45` | RJ45 | auto / front / rear | No aplica; unspecified normalizado |
| `rj45_poe` | RJ45 PoE | auto / front / rear | No aplica; unspecified normalizado |
| `sfp` | SFP/SFP+ | auto / front / rear | No aplica; unspecified normalizado |
| `sfp28` | SFP28 | auto / front / rear | No aplica; unspecified normalizado |
| `qsfp` | QSFP+ | auto / front / rear | No aplica; unspecified normalizado |
| `mgmt` | MGMT | auto / front / rear | No aplica; unspecified normalizado |
| `console` | Console | auto / front / rear | No aplica; unspecified normalizado |
| `power` | Power | auto / front / rear | unspecified / inlet / outlet |
| `usb_a` | USB-A | auto / front / rear | No aplica; unspecified normalizado |
| `usb_c` | USB-C | auto / front / rear | No aplica; unspecified normalizado |

Son **36 combinaciones normalizadas**: nueve tipos distintos de `power` × tres caras, más power × tres roles × tres caras. En el JSON original auto/unspecified se representan omitiendo sus propiedades; el servidor tiene sus valores explícitos. `rj45` y `rj45_poe` conservan su distinción de tipo/PoE; no deben usarse para deducir otro UUID o una segunda interfaz. `usb_c` existe en PT aunque ningún preset base lo use.

## Caras y alimentación

La cara explícita front/rear tiene prioridad para cualquier tipo, también power. En automática, power va detrás; para los demás tipos, el patrón `server|srv|nas|storage|san|ups` aplicado al texto de preset determina trasera, y el resto frontal. Es una regla esquemática, no una ficha de fabricante. Cambiar la cara no crea otra boca, terminal, cable ni continuidad interna. Se comprobaron1356 evaluaciones sobre los452 puertos, sin mutar sus valores/identidad sintéticos; no son1356 clics GUI.

`irPowerPorts` asigna trasera a los puertos power existentes y roles: en PDU/UPS, primero inlet y después outlet; en otros presets, inlet. Las sobrescrituras finales dePRESETS fijan PDU en 9 puertos (1 entrada / 8 salidas) y UPS en 5 (1 entrada / 4 salidas). No conservar los valores iniciales 8/4 ni inventar alimentación para los presets que no la declaran.

## Los33 presets, después de todas las modificaciones del catálogo

| Clave | Nombre original | U | Definiciones de puerto | Cara automática / alimentación |
|---|---|---|---|---|
| `pp24` | Patch Panel 24P | 1 | 24×rj45 | front; Sin power declarado |
| `pp48` | Patch Panel 48P | 2 | 48×rj45 | front; Sin power declarado |
| `ppf24` | Fiber Patch 24P | 1 | 24×sfp | front; Sin power declarado |
| `sw24` | Switch 24P | 1 | 24×rj45, 2×sfp, 1×mgmt, 1×console, 1×power | front, rear; 1 inlet |
| `sw24p` | Switch 24P PoE | 1 | 24×rj45_poe, 2×sfp, 1×mgmt, 1×console, 1×power | front, rear; 1 inlet |
| `sw48` | Switch 48P | 1 | 48×rj45, 4×sfp, 1×mgmt, 1×console, 1×power | front, rear; 1 inlet |
| `sw48p` | Switch 48P PoE | 1 | 48×rj45_poe, 4×sfp, 1×mgmt, 1×console, 1×power | front, rear; 1 inlet |
| `swsfp` | Switch SFP+ 24P | 1 | 24×sfp, 2×qsfp, 1×mgmt, 1×power | front, rear; 1 inlet |
| `srv1u` | Server 1U | 1 | 2×rj45, 2×sfp, 1×mgmt, 2×power | rear; 2 inlet |
| `srv2u` | Server 2U | 2 | 4×rj45, 2×sfp, 1×mgmt, 2×power | rear; 2 inlet |
| `srv4u` | Server 4U (GPU) | 4 | 2×rj45, 2×sfp28, 2×qsfp, 1×mgmt, 2×power | rear; 2 inlet |
| `nas2u` | NAS 2U | 2 | 2×rj45, 2×sfp, 1×mgmt, 2×power | rear; 2 inlet |
| `nas4u` | NAS 4U | 4 | 4×rj45, 2×sfp, 1×mgmt, 2×power | rear; 2 inlet |
| `san` | SAN Storage | 2 | 4×sfp, 1×mgmt, 2×power | rear; 2 inlet |
| `rtr` | Router | 1 | 4×rj45, 2×sfp, 1×mgmt, 1×console, 1×power | front, rear; 1 inlet |
| `fw` | Firewall | 1 | 8×rj45, 2×sfp, 1×mgmt, 1×power | front, rear; 1 inlet |
| `pdu` | PDU | 1 | 9×power | rear; 1 inlet, 8 outlet |
| `ups` | UPS 2U | 2 | 5×power, 1×mgmt, 1×usb_a | rear; 1 inlet, 4 outlet |
| `mc` | Media Converter | 1 | 4×rj45, 4×sfp, 1×power | front, rear; 1 inlet |
| `bl1u` | Blank 1U | 1 | Sin puertos | No aplica; Sin power declarado |
| `bl2u` | Blank 2U | 2 | Sin puertos | No aplica; Sin power declarado |
| `sp1u` | Spacer 1U | 1 | Sin puertos | No aplica; Sin power declarado |
| `sp2u` | Spacer 2U | 2 | Sin puertos | No aplica; Sin power declarado |
| `cbl1u` | Cable Mgmt 1U | 1 | Sin puertos | No aplica; Sin power declarado |
| `shelf` | Shelf 1U | 1 | Sin puertos | No aplica; Sin power declarado |
| `sw8` | Switch 8P | 1 | 8×rj45, 2×sfp | front; Sin power declarado |
| `sw16` | Switch 16P | 1 | 16×rj45, 2×sfp | front; Sin power declarado |
| `sw8p` | Switch 8P PoE | 1 | 8×rj45_poe, 2×sfp | front; Sin power declarado |
| `rtr8` | Router 8P | 1 | 8×rj45, 2×sfp, 1×console | front; Sin power declarado |
| `fw4` | Firewall 4P | 1 | 4×rj45, 1×console | front; Sin power declarado |
| `nas1u` | NAS 1U | 1 | 2×rj45, 2×usb_a | rear; Sin power declarado |
| `srv1u4` | Server 1U 4LAN | 1 | 4×rj45, 1×mgmt, 2×usb_a | rear; Sin power declarado |
| `ap` | Access Point (AP) | 1 | 1×rj45 | front; Sin power declarado |

Las plantillas creadas por el usuario no forman una lista deSKU finita: usan los tipos/caras/roles y el layout documentado. La tabla conserva exactamente los 33 predefinidos; no completa sus puertos con inferencias sobre equipos reales ni sustituye el catálogo506.

## Parejas, PoE y límites de lo medido

Los totales 33/84/452 describen la creación normal mediante `irTemplatePorts`. El helper `irPowerDemo` puede añadir alimentación a sus datos sintéticos; esa preparación no cambia las definiciones de PRESETS. Una plantilla guardada con `rackclickPortLayout` conserva los atributos explícitos y recibe IDs nuevos al crear el equipo. No se infieren puertos ausentes para completar la tabla ni se cuenta ese proceso como una prueba de persistencia.

Se enumeraron los 12 estados tipo/rol del predicado `irPowerPairAllowed`:144 parejas dirigidas,88 permitidas y56 rechazadas por ese predicado. Power sólo se empareja conpower; inlet/inlet y outlet/outlet se rechazan, y unspecified no presume dirección. Las 81 parejas entre tipos distintos de power pasan ese predicado sin una matriz física de medios. No significa que USB, consola, RJ45 y SFP sean físicamente intercambiables. Identidad/ocupación/cliente/estado/confirmación de reserved se comprueban además por otras rutas. El paso59 contrastará soporte/rechazo/límites del servidor; aquí no se acredita ese paso.

La enumeración PoE tiene160 filas (10 tipos×4estados×4valorespoe). Sólo RJ45/RJ45PoE pueden ser elegibles. RJ45 requiere true; RJ45PoE conserva ON si no hay false explícito. El estado free/reserved/disabled/faulty no apaga por sí mismo la documentación PoE; power queda fuera. No se confunde cambiar ON/OFF con borrar watts ni se prueba aquí todo el presupuesto numérico: ese cierre corresponde al paso 61.

## Diferencia respecto al servidor actual y continuación

El servidor actual define 23 tipos; sus 13 ampliaciones posteriores se registran aparte en [contexto](../evidence/s1-20261119/i03-01-rc9/CONTEXTO-SERVIDOR.json). No se atribuyen a RC9 ni se eliminan. Tampoco se rebaja la política física del hardware moderno para imitar un predicado legacy. No hay instalación, build, PostgreSQL, HTTP, navegador real o prueba de persistencia nueva en esta tanda. Se conserva la evidencia 54-C/63–68 como prueba histórica acotada, sin declararla universal ni repetida.

Siguiente: **59/I-03.02**, marcar soporte/rechazo/límites sobre esta base;60 conservación/gn/roles,61 presupuesto PoE,62 frontal/trasera integrado y63 cierre I03 permanecen pendientes. [Revisión independiente](../evidence/s1-20261119/i03-01-rc9/review/DICTAMEN.md).

Estado formal: I-03.01 done tras revisión independiente. Sólo58 suma5/12:1517/42=36,12/100 del cierre restante;81/280subpasos acreditados. Sin crédito nuevo para59–63 o para el producto instalado.
