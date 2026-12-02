# Pasos 64–65 · variantes de inventario y QA local

Tanda iniciada el 30.11.2026 y cerrada técnicamente el 01.12.2026 tras dictamen independiente favorable para ambos checkpoints. Se conservan D, las VM, la QA anterior, las bases y resultados personales de Wascar. No se recompiló ni modificó código de aplicación, SQL, dependencias o instaladores.

## Alcance y reutilización

El paso **64 / I-04.06** exige repetir sólo los focos afectados en candidata final con segunda cuenta/reinicio, revisión y guiones faltantes. El **65 / I-04.07** contrasta el criterio completo y su revisión independiente, con aceptación manual sólo donde corresponde. Se conservan los cinco checkpoints I04 anteriores y su evidencia original.

El [mapa de cobertura](../evidence/s1-20261130/i04-064-065/COBERTURA.json) conserva las 19 familias y 23 comandos del catálogo C2. Los 23 siguen en el despachador actual de 33 comandos. rack.createHardware y device.createHardware son ampliaciones posteriores del catálogo/montaje, con sus responsables y pruebas; no se convierten en peso nuevo de I04. rack.assignRoom sigue siendo una ruta específica de API; la GUI asigna sala mediante rack.update. No se inventa otro botón.

Se contrastaron 109 archivos históricos C2 y 227 referencias de fuente de la integración49 anterior, todas exactas. La investigación y decisión son reutilizar arneses, Edge/CDP, Npgsql, PostgreSQL17.11, herramientas y candidato existentes. No se introduce una biblioteca, otra arquitectura o un piloto. El nuevo auxiliar de QA adapta Qa-Local.py sin cambiarlo ni sustituir sus controles de identidad, locks, proceso, listener o parada.

## Candidata única

Se reutilizan los 77 archivos completos de I03, copiándolos por hash a un directorio privado nuevo del worktree. El laboratorio manual congela otra copia idéntica para conservarla al reabrir. [Manifiesto](../evidence/s1-20261130/i04-064-065/CANDIDATA-LAB49.json):

- Servidor: 92b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d.
- Frontend: 5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e.
- Manifiesto de la copia: b0135e39cdbbc98d6730f0f1c6e308d49a112fa42915e00df2b0b6d15a875a4e.

Es una candidata técnica completa de fuentes49, no una actualización de D o una nueva distribución Windows. Las credenciales y los logs quedan bajo .local, con acceso privado. Los laboratorios usan propietario y runtime diferentes; el runtime no es propietario, superusuario ni tiene DDL. La CLI49 prepara las tablas de evidencia con permisos restringidos.

## Qué se ejecutó ahora

[Nueve recorridos actuales](../evidence/s1-20261130/i04-064-065/ESCENARIOS.json), todos PASS, sobre Windows/Edge y PostgreSQL17.11:

| Foco | Comprobación actual |
|---|---|
| Jerarquía | Editar sede, reasignar edificio/sala/rack por UUID, texto literal, rechazo de tres ubicaciones ocupadas, atomicidad, otra cuenta y recarga. |
| Rack y equipo | Destinos homónimos con rutas/UUID, reducción hasta ocupación y 409 por debajo, alta GUI real sw8p, edición de nombre/U/presupuesto0/notas, puertos y cables exactos. |
| Duplicado | Sin cables y con reserva interna confirmada por IDs originales, remapeo disjunto, originales/enlaces externos conservados y cancelación sin envío. |
| Orden | Flechas, HTML5/DataTransfer y táctil Edge/CDP; touchcancel no provoca un movimiento posterior, límites y cancelación sin cambios, traslado entre racks con orden documental y cable intacto. |
| Borrado con impacto | Dispositivo final conectado y lote Dose+equipo; cinco conjuntos de impacto, cancelaciones observadas desde SQL, commit único y vecino/cable protegido. |
| Borrado por capacidad | Lectura+borrado sin edición, edición sin borrado, revocación, consulta/recuperación originales y estado restaurado exactamente. |
| Lote y recuperación | EN/DE/ES, selección completa, 412, respuesta confirmada perdida y replay sin segundo commit, permisos/avisos, recarga y otra cuenta. |
| Clientes | Dos clientes realmente homónimos; renombrar uno conserva IDs, racks, datos y cinco tablas de autorización. Cambiar A→B→A limpia selección de equipo y Click-Click sin POST de conexión. Lector403/cliente ajeno404, otra cuenta y recarga. |
| Traslado de sala | Dose y final conservan UUID/atributos/cables; destinos literales por UUID, EN/DE/ES a390px, selección vacía, dos conflictos412 y negativos403/404/422. |

Cada recorrido compara estado y persiste tras reiniciar su propio proceso servidor. La mayoría contrasta las nueve tablas de inventario completas; el foco de clientes añade filas de clientes y cinco tablas de autorización. La igualdad y las excepciones previstas se describen por recibo, no se presume una igualdad universal entre todos los escenarios.

Las semillas SQL son preparación, no altas GUI. Las altas de jerarquía/manuales del foco de permisos son HTTP real; su evidencia GUI anterior se atribuye como reutilizada. Instanciación privada/compartida mantiene evidencia histórica y contraste de integración49, sin presentar otra ejecución GUI de plantillas en esta tanda. La ejecución no es un producto cartesiano de todos los presets o fabricantes.

## Expectativas y guiones corregidos

- El observador C2 de sw8p omitía cuatro columnas hardware añadidas en SQL016/017. Su primera ejecución pasa por el navegador y falla en comparación SQL. Sólo el nuevo adaptador añade los cuatro NULL explícitos que corresponden al equipo genérico; la comparación completa se conserva y el segundo recorrido pasa. No se corrigió el producto para obtener el verde.
- El nuevo foco de clientes usó primero .click() de HTML sobre un grupo SVG. Se corrigió el despacho del evento en el fixture, conservando el fallo. Un import de soporte faltante se corrigió antes de crear su primera base.
- El observador antiguo de traslado invocaba el botón traducido inmediatamente. La copia de escenario nueva abre el bloque de infraestructura y espera un botón visible con el idioma solicitado. Conserva todas las aserciones; el primer intento y su estado quedan retenidos.
- La revisión detectó instrucciones incorrectas: la tarjeta de rack se abre pulsando su nombre; las conexiones del duplicado se eligen en selector Sí/No; el preset se llama Switch 8P PoE; pulsar el nombre del equipo abre su editor. Se corrigió el guion sin cambiar UI.
- Los incidentes del generador de manual y de exportación UTF-8 del auxiliar quedan registrados como preparación/evidencia, sin atribuirlos al producto ni inventar ejecuciones.

## QA realmente reabrible para Wascar

1. En el Explorador abre C:\RackClick_SVR y haz doble clic en [ABRIR-QA-I04.cmd](../ABRIR-QA-I04.cmd).
2. Se reanuda el mismo laboratorio local y se abren la aplicación y la [guía de ocho recorridos](../GUIA-QA-I04.html) en un perfil de Edge independiente.
3. Las cuatro cuentas de prueba y sus claves nuevas están únicamente en el archivo ACCESO-PRIVADO.txt cuya ruta indica la entrada. No hace falta enviar claves por el chat.
4. Para detenerlo usa [DETENER-QA-I04.cmd](../DETENER-QA-I04.cmd). Sus datos se conservan; volver a abrir no reinstala ni regenera la base.

Perfiles preparados: move-admin completo, move-second editor sin borrado, move-reader lector y move-technician con lectura+borrado sin edición. Dos clientes homónimos, jerarquía, racks, equipos, Dose/finales y cables. La [evidencia de entrada](../evidence/s1-20261130/i04-064-065/qa-entry/receipt.txt) documenta start, cuatro logins reales, permisos, marcador GUI confirmado, stop/start y snapshot idéntico de las14 tablas enumeradas en su recibo. No se afirma que las sesiones nuevas de autenticación sean iguales a las anteriores. **Queda detenido al terminar**, con datos persistentes.

La apertura de ventanas mediante open se verificó con mocks; login, navegación, escritura y reanudación se ejercitaron con Edge headless real. No se atribuye una prueba manual a Wascar. El laboratorio usa HTTP de loopback y MFA desactivado sólo en su proceso: no acredita HTTPS instalado, MFA o reinicio de Windows.

Los casos generales QA-118/121/122/123 conservan su estado planned, con rutas actuales y enlace al laboratorio independiente. Se añade QA-190 planned para clientes/selección. Los otros185 casos permanecen idénticos y todos los estados anteriores se conservan. Se regenera la guía general sin escribir resultados personales; la guía local no los sustituye ni marca Pass.

## Cierre

La revisión independiente contrasta el criterio completo, los recibos, guiones, datos de la entrada y límites. No equivale a adopción, a disponibilidad49 en D o a aceptación final de la instalación Windows. La contabilidad sólo puede acreditar64/65 tras ese dictamen, con peso fijo5/14 cada uno; no se suman los nueve tests, ocho guiones o cuatro cuentas como nuevas tareas.

[Dictamen independiente y límites](../evidence/s1-20261130/i04-064-065/review/DICTAMEN-FINAL.md). Contabilidad aplicada: sólo64/65 pending→done, +5/7;3209/84→467/12 =38,20→38,92/100 del cierre restante.88 checkpoints done,192 pending,0 in_progress y15 resultados técnicos completos. No es un porcentaje global del producto. Siguiente paso numerado:66/I-05.01.
