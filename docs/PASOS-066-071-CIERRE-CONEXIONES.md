# Pasos66–71 · Click-Click, reconexión y cables

Tanda01.12.2026. Cerrada técnicamente tras revisión independiente favorable de los seis checkpoints y del criterio completo. **D y las VM se conservan.** No hay cambios de aplicación, SQL, dependencias, builds o instaladores; tampoco commits, push o despliegue.

## Qué se reutilizó

El criterio congelado I-05 se contrasta con S-15–S-21/S-23 y CRev4C.0. No se implementa de nuevo el producto. Lote57, edición58, reconexión/impacto04, la carrera API de inventario y los focos I03/I04 proporcionan base de reglas, identidades, grupos/caras y mecanismos de transacción/replay. Los recorridos históricos55–59 no eran fuente49: autorDLL54/esquema6, revisor57DLL59/esquema7. Esta tanda repite sólo los focos pertinentes con el candidato actual y conserva aquella evidencia sin atribuirle otra versión.

Se utiliza el worktree existente y la candidata completa49 de77archivos ya cerrada en I03/I04. Servidor SHA25692b5a962fddbf4dcf2c4e146e81d0d7f5dee6adcd76aa0902239160e490e735d; frontend5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e. [Manifiesto](../evidence/s1-20261201/i05-066-071/CANDIDATA-LAB49.json). La copia y el original permanecen exactos; no se recompila. Es candidata técnica de fuentes49, no instalación49 de D.

La investigación previa está en [plan](PLAN-I05-PASOS-066-071.md) y [nota69](../evidence/s1-20261201/i05-066-071/literal69/research.md). Se reutilizan librerías estándar, Edge/CDP, Npgsql, PostgreSQL17.11, Node24.21.0 y SDK10.0.401 fijados. Sin dependencias nuevas ni actualización automática de herramientas.

## Resultado por paso

| Paso | Cobertura y resultado actual |
|---|---|
|66 / I-05.01|PASSGUI: Click-Click local frontal/trasero, cross-rack del mismo cliente, rack→Dose y Dose→final de sala. Reserved sin/con confirmación para local, cross-rack, rack-sala y sala-sala; incluye ambos extremos reservados. Un origen seleccionado libre pasa a disabled por otro actor: la revisión obsoleta se rechaza, conserva la intención, y tras actualizar se bloquea por su estado real. Negativo409/port_blocked a revisión actual y filas públicas exactas. No se afirma reserved→disabled como variante separada.|
|67 / I-05.02|PASSGUI: cancelar el modo de reconexión; ocupado, disabled y faulty; reservado cancelado/confirmado; extremo conservado reservado exige también confirmación. UUID, createdAt, nota, color, patch y propiedades del cable se conservan; vecino intacto. Positivo sustituye sólo el otro extremo y mantiene el elegido para conservar. El puerto ajeno no está en la GUI y se rechaza por API404/not_found; disabled/faulty por API409/port_blocked, con inventario/cliente/operaciones/auditoría idénticos.|
|68 / I-05.03|PASS: dos técnicos distintos con sólo inventory.read/edit del mismo cliente preparan sus formulariosGUI sobre la misma revisión y el mismo destino. Uno guarda, el otro recibe conflicto explicado, mantiene origen/destino y Guardar bloqueado hasta Cargar datos actuales. Revalidar rechaza el destino ya ocupado; elegir explícitamente otro destino guarda una vez, sin reemplazar al ganador. Es orden de guardado controlado, no simultaneidad del kernel. La carrera API concurrente existente se ejecutó además en49:1/1PASS, respuestas200/412, un cable/revisión+1.|
|69 / I-05.04|PASS en un foco integrado: cinco commitsGUI (dos labels, nota/color/patch de cable, creación automática y manual). Puerto explícito > cable > paleta por tipo; color manual de creación > automático de categoría; cambiar paletas no recolorea cables existentes. Literales HTML/Unicode/fórmula/salto de línea en UI/tooltipsEN/DE/ES, recarga y otra cuenta. Un CSV conexiones y tres HTML cliente EN/DE/ES descargados, bytes y DOM contrastados;422color_invalid deja filas/revisión/operación/auditoría intactas.|
|70 / I-05.05|No se encontró un fallo de producto en estos focos: no se modificó ni recompiló para obtener verde. Se repitieron57 y58 sin cambiar sus arneses: pares atómicos/confirmación reservada/412/200perdida+replay, cinco patch/literalidad/desconexión cancelada y confirmada. Nuevo adaptador49 fija herramientas/candidato/runtime y conserva aserciones. Se documentan los fallos de fixture/observador y la QA visible.|
|71 / I-05.06|Criterio completo revisado favorablemente por otra persona: fuentes, recibos, guiones, límites y propuesta de contabilidad contrastados. Aceptación manual/adopción e integración instalada49 mantienen su propio estado.|

[Seis focos de navegador actuales](../evidence/s1-20261201/i05-066-071/ESCENARIOS.json), todos PASS, cada uno en laboratorio Windows/Edge y PostgreSQL17.11 nuevo, con runtime distinto del propietario sin DDL. Los seis verifican otra cuenta/recarga y persistencia tras reiniciar su propio procesoASP.NET. Los focos66–68 leen las nueve tablas, comparan exactamente las siete no estructuralmente modificadas (incluido el único cambio previsto de estado de puerto) y contrastan conexiones/extremos mediante el proyecto completo por UUID, preservando todos los cables anteriores salvo el extremo explícitamente sustituido. El foco69 deriva además las nueve tablas esperadas completas. Las operaciones/auditoría aumentan exactamente por los commits previstos de66–68; sus negativos API comparan también cliente/operaciones/auditoría completos. No se presume igualdad universal de todas las filas entre focos ni se deduce reinicioWindows, HTTPS o MFA nativos.

[Detalles69](../evidence/s1-20261201/i05-066-071/literal69/RESULTADOS.md): cuatro descargas reales, tres pestañasHTML sin código activo ni solicitudes remotas, dos cuentas tras reinicio y recuperación exacta de los cuatro recibos. El CSV usa columnas técnicas inglesas y protección reversible de fórmulas, no tres formatosCSV traducidos. No se acreditan toda familia de informes×idiomas, PDF, SVG, XLS, impresión física o el catálogo completo por estas pruebas.

## Intentos y observaciones conservados

[Registro de intentos](../evidence/s1-20261201/i05-066-071/INTENTOS.json). El fixture nuevo puso inicialmente0U en Dose/final; SQL exigeNULL y lo rechazó antes del navegador. Se corrigió el fixture. Un observador usó Actualizar de la cabecera del cliente en vez del toolbar de inventario; se corrigió el selector. Una ruta relativa de salida escribió recibos del observador bajo frontend/.local; se trasladaron por directorios exactos a la carpeta privada propia, verificando hashes y conservándolos. Un arranque Edge/CDP en paralelo no estuvo disponible; la cola final fue serial. No son arreglos de producto.

El contador inicial observaba respuestasHTTP; la revisión exigió medir solicitudes salientes para afirmar ausencia dePOST. La versión final observa Network.requestWillBeSent, registrando sólo actor/tipo de comando, nunca cabeceras o credenciales. Se conservan las ejecuciones intermediasPASS sin contarlas como nuevos focos.

69 conservó dos errores de test (DTO omitía createdAt y selector de idioma situado en otra vista), unPASS intermedio y elPASS final con capturas desplazadas a datos literales. No se inventa una fase roja de producto. Las capturas son de viewport parcial; la comprobación completa de literales descansa en DOM/filas/bytes. Posible repetición de aviso de MFA desactivado observada al navegar queda como observación fuera de I05, sin corrección o cierre ficticio; en este laboratorio el proveedor está explícitamente desactivado y esto no describe D.

## Cómo probarlo

La [guía local I05](../GUIA-QA-I05.html) tiene cinco recorridos detallados. Reutiliza **ABRIR-QA-I04.cmd** y su laboratorio persistente49 ya ensayado; no lo reinstala ni regenera datos. Misma candidata77, cuatro cuentas privadas independientes, runtime restringido, entrada start/stop/start acreditada en [I04](../evidence/s1-20261130/i04-064-065/qa-entry/lifecycle.json). No se repitió ese ensayo para sumar resultados. No se inició ni modificó ese laboratorio durante I05.

Para editar usa move-admin o move-second; para informes move-admin dispone de reports.export. move-reader es sólo lectura y move-technician tiene borrado, no edición. Las claves están sólo en el archivo privado que indica la entrada; no se copian al informe. Mantén las sesiones en ventanas independientes. Para detener usa DETENER-QA-I04.cmd: sus datos se conservan.

La guía precisa controles de rack por su nombre, confirmación reservada, formulario de pares, Actualizar del toolbar, Consultar inventario→Conexiones→Generar/DescargarCSV e Informes e impresión→tipo de cliente/idioma→Generar/DescargarHTML. Los QA-191–195 generales quedanplanned; se conserva el estado de todos los casos previos. QA-190 corrige sólo la instrucción anterior «Abrir» por el nombre real de la tarjeta; otros189casos exactos. Guías regeneradas sin escribir resultados personales. No se atribuye unPass a Wascar ni apertura de ventanas nativa nueva.

## Contabilidad y límites

Seis checkpoints de5/12, total5/2, sin cambiar pesos, textos de criterio o baselinev4. Contabilidad aplicada:467/12→497/12, **38,92→41,42/100 del cierre restante**,94checkpointsdone/186pending y16resultados técnicos completos. No es un porcentaje global del producto. No sumar pruebas, intentos, variantes o cuentas como nuevos puntos. Próximo numerado tras este cierre: **72/I-06.01**.

Integración de distribuciónWindows49, aceptación final de Wascar/E07 y otros resultados del plan conservan sus pendientes. Esta tanda no actualiza D, no adopta la candidata y no publicaGitHub.

[Dictamen independiente final](../evidence/s1-20261201/i05-066-071/review/DICTAMEN-FINAL.md). Sólo I-05.01–06 pasan de pending a done; +5/2,497/12,94done/186pending y16resultados técnicos. La aceptación manual y la instalación49 conservan sus estados.
