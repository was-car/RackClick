# P03 · exportación actual y original exacto

01.12.2026. **Candidata técnica51-P03-02 comprobada en laboratorio.** Pruebas y recorrido de descargas descritos abajo; [dictamen independiente](../evidence/s1-20261201/p03-114-119/review/DICTAMEN.md) y consolidación del coordinador se registran por separado. No anuncia su instalación en D ni en el laboratorio manual P01/Demo50, ni aceptación de Wascar. [Plan y contrato](PLAN-P03-PASOS-114-119.md).

## Tres archivos de inventario y un original

| Función | Qué contiene | Procedencia y límite |
|---|---|---|
| JSON actual del cliente | Ocho colecciones completas de su inventario vigente, UUID y extensiones | Snapshot SQL autorizado de una revisión del cliente;4MiB/100000 filas |
| JSON actual del rack y sus dependencias | Rack elegido y componente conectado por cables y montajes, con extremos y jerarquía completos | Snapshot SQL autorizado del mismo cliente; salida4MiB/100000 filas; fuente acotada a32MiB/100000 filas |
| Copia global de inventario | Clientes y sus inventarios, con nombres/UUID/revisiones y extensiones | Función administrativa existente;32MiB/500clientes/100000 filas |
| Original exacto de una etapa de importación | Los bytes que se subieron, incluidos BOM, espacios o incompatibilidades | Procedencia persistida P01/P02 y SHA-256 original; hasta32MiB |

Los tres primeros son formatos nativos de inventario versionados. No son un dump PostgreSQL, copia de Windows, respaldo de cuentas/MFA ni el proyecto RC9 reconstruido. El cuarto es el archivo original, no un export de los cambios actuales. Las notas y metadatos de inventario pueden contener información escrita por el operador: revisarlos antes de compartir.

```mermaid
flowchart LR
  F[Archivo subido] --> S[Etapa persistida y SHA original]
  S --> O[Descargar original exacto]
  S --> P[Plan explícito P01]
  P --> C[Commit de inventario]
  C --> E[Ediciones posteriores]
  E --> Q[Snapshot SQL autorizado]
  Q --> X[Exportar cliente o rack actual]
```

Una edición posterior cambia el export actual cuando afecta a su contenido. No cambia los bytes del original ni los archivos de exportación ya confirmados. Consultar un recibo histórico devuelve ese archivo histórico; para obtener otra revisión hay que preparar expresamente una exportación nueva.

## Qué significa «rack y componente conectado»

Se incluyen todos los dispositivos del rack elegido, sus puertos y grupos. Se sigue cada conexión física hacia el otro dispositivo y los montajes padre/hijos hasta cerrar el componente. Se conservan las conexiones con ambos extremos, los racks implicados y la jerarquía mínima de sitios/edificios/salas. Se incluyen objetos de sala conectados; no se presume continuidad física ni se deducen enlaces a partir de nombres o `gn`.

Los dispositivos desconectados de otros racks quedan fuera. Los dispositivos montados de un soporte incluido se conservan para no producir montajes incompletos. El rack vacío conserva su identidad y jerarquía. Como un dispositivo puede enlazar varios segmentos o una PDU puede conectar muchos equipos, el componente puede abarcar todo el cliente. La interfaz avisa del alcance antes de generar y muestra los conteos del archivo confirmado antes de descargarlo. No ofrece una selección que corte cables silenciosamente.

## Identidades y perfiles

La identidad exportable de cada objeto es su UUID de servidor: no se regenera al exportar ni cambia al renombrar. Los ID legacy y las extensiones que ya se almacenan en `properties` se conservan como datos. Se preservan montajes, perfiles/revisiones de hardware, grupos, puertos, caras, roles y ambos extremos de conexiones; los metadatos desconocidos no confieren permisos.

La importación normal P01 puede validar el formato nativo de rack y crear un cliente nuevo con UUID de destino mediante su mapeo explícito persistido. El archivo exportado conserva los UUID de origen; no autoriza sobrescribir entidades existentes por el mismo nombre o ID. Se requiere que el catálogo de destino soporte los perfiles usados. Este ensayo no cierra el merge o todo el round-trip P04.

## Acceso y recorrido

Las acciones de cliente y rack exigen `inventory.read` y `reports.export` vigentes en ese cliente. Un lector sin exportación puede ver el inventario pero no generar o recuperar los archivos. El servidor comprueba la sesión y el ámbito, no sólo la visibilidad de botones.

La copia global exige las capacidades administrativas globales existentes; la descarga del original exige las cinco capacidades globales de transferencia P01 y el mismo actor/House que guardó la etapa. No se asigna un original a un cliente sólo porque sus nombres coincidan.

### Export actual

1. Entrar al cliente y, para el alcance rack, abrir el rack deseado.
2. Desplegar **JSON de inventario** para el cliente, o **JSON del rack · componente conectado** para el rack. Comprobar el alcance mostrado, los avisos y la revisión fuente. No confundirlo con importación o copia global.
3. Marcar **Entiendo el contenido de esta exportación** y pulsar **Preparar JSON actual** una sola vez. La referencia opaca se guarda antes del POST. Si esa escritura local falla, no se envía la generación.
4. Esperar el recibo confirmado. Revisar los conteos visibles y, en **Integridad y datos de origen**, la revisión y SHA-256; después pulsar **Descargar JSON confirmado**. El UUID del cliente/rack, nombre y longitud se comprueban en el archivo/recibo técnico, no se anuncian como campos adicionales visibles de ese panel. El cliente valida los bytes y el servidor revalida el permiso antes de entregar el recibo.
5. Si se pierde la respuesta o se recarga la página, usar **Consultar resultado de esta exportación**. La recarga hace GET, no otro POST. Un resultado `notRecorded` conserva la incertidumbre; no significa cancelación.
6. El recibo confirmado es histórico. Si difiere de la revisión actual se muestra el aviso explícito N/M junto a la descarga. Para preparar otro archivo, pulsar **Cerrar exportación confirmada y preparar otra** y revisar de nuevo el alcance y revisión. Una descarga iniciada no prueba que el operador haya conservado el archivo en disco: comparar su hash si se necesita comprobarlo.

Para un rack que ya no existe, abrir **Referencias guardadas de exportaciones de racks** dentro del cliente. Pulsar **Actualizar referencias guardadas**, elegir UUID del rack/revisión/solicitud y **Consultar exportación guardada seleccionada**. Sólo se consulta el recibo; no se genera otro archivo para el rack ausente. El catálogo es local a este navegador, origen, House, actor y cliente; no lista todo el archivo histórico del servidor. Admite hasta1000 referencias propias: corrupción o exceso se rechazan sin truncar ni mostrar referencias ajenas.

No se deben ejecutar estos pasos en D o en el laboratorio manual existente sólo porque el código de desarrollo esté presente.

| Acción | EN | DE | ES |
|---|---|---|---|
| Rack | Rack JSON · connected component | Rack-JSON · verbundene Komponente | JSON del rack · componente conectado |
| Preparar | Prepare current JSON | Aktuelles JSON vorbereiten | Preparar JSON actual |
| Descargar | Download confirmed JSON | Bestätigtes JSON herunterladen | Descargar JSON confirmado |
| Consultar | Check this export result | Ergebnis dieses Exports prüfen | Consultar resultado de esta exportación |
| Original de importación | Download exact original | Exaktes Original herunterladen | Descargar original exacto |

**EN.** Export the current customer or explicitly connected rack component from the server. Review the scope/counts, confirm, then download the verified artifact. After reload, check the saved result; no automatic POST is sent. A historical receipt keeps revisionN bytes even when inventory is nowM. The exact imported original is a separate stage download. These files contain inventory, not accounts/MFA or a full server backup.

**DE.** Aktuelles Kundeninventar oder die ausdrücklich verbundene Rack-Komponente vom Server exportieren. Umfang/Anzahlen prüfen, bestätigen und die geprüfte Datei herunterladen. Nach dem Neuladen den gespeicherten Beleg prüfen; kein automatischer POST. Ein historischer Beleg behält die Bytes der RevisionN, auch wenn das Inventar inzwischenM ist. Das importierte Original wird getrennt aus seinem gespeicherten Stand heruntergeladen. Die Dateien enthalten Inventar, keine Konten/MFA und kein vollständiges Server-Backup.

### Original exacto

Administración → **Datos y copias de inventario** → **Importar en clientes nuevos**. En una etapa autorizada de P01/P02, usar **Descargar original exacto**. Ese botón recupera los bytes de la etapa, verifica longitud/SHA y descarga un archivo diferente de los exports actuales. No reconstituye el JSON desde registros normalizados ni incorpora modificaciones posteriores.

### Copia global de inventario

Usar el panel administrativo de datos y copias existente. La copia contiene inventario de todos los clientes autorizados por esa función global, no sólo el rack abierto. Se conserva el procedimiento existente de confirmación, consulta de resultado y descarga. Su formato y límites siguen siendo distintos del JSON de un cliente/rack y del backup integral de servidor.

## Seguridad, persistencia y límites

Generar un archivo usa actor, CSRF/Origin, revisión e idempotencia; el snapshot se lee bajo el bloqueo de revisión del cliente. Auditoría y recibo se confirman juntos. La auditoría contiene metadatos, no el inventario o el original completo. La consulta y el replay exigen permisos actuales, incluso para recibos antiguos; no hay una ruta genérica alternativa para eludir exportación.

El diario de GUI guarda únicamente origen/House/actor, cliente/alcance/rack, revisión y UUID de solicitud. No contiene archivos, inventario, nombres, contraseñas, cookies, CSRF o claves. Una respuesta tardía de otro actor/sesión se descarta. El diario no es un backup ni una autoridad para descargar; siempre se consulta el servidor.

Los límites se comprueban antes de devolver un artefacto confirmado; no se recortan filas o bytes para hacer que el archivo parezca completo. Los nombres de descarga son ASCII derivados de UUID/revisión. JSON, HTML y campos del usuario permanecen texto escapado en la interfaz. El código no cambia dependencias, esquema001–051, MFA, instalación, servicios o certificados.

## Evidencia y aceptación

La candidata completa contiene79 archivos (61servidor/18frontend), esquema001–051, sin dependencias o SQL nuevos. [BUILD.json](../evidence/s1-20261201/p03-114-119/BUILD.json) y [CANDIDATE.json](../evidence/s1-20261201/p03-114-119/CANDIDATE.json) fijan sus bytes: manifiesto `98622d91deb232255184b4b04c0f6c7561c119446bf283734c553628a08fd880`, DLL `7988dbf5f5761cef3a7050bb17a7d81f79e46e6c6e8c47a6dcc850a1956c0362`, app `a15db10b797f5fd3a00dfe511a3c32c458859431ad3b4cfb9d23162999e0e47a`. La01 se conserva como referencia de defectos, no para instalar.

Verificación en Windows11/SDK10.0.401/Node24.21.0/PG17.11: [32/32 nuevas](../evidence/s1-20261201/p03-114-119/QUALITY-FOCAL.json) (17puras/15HTTP), [97/97 de regresión pertinente](../evidence/s1-20261201/p03-114-119/REGRESION.json), [54/54Node propios del revisor](../evidence/s1-20261201/p03-114-119/NODE.json) y [ensayo cliente histórico repetido sobre51](../evidence/s1-20261201/p03-114-119/LEGACY-CLIENTE.json), con permisos/hash/rollback/reinicio. Las97 pruebas existentes se repitieron sobre esta candidata, no se cuentan como97 pruebas nuevas; los resultados históricos anteriores permanecen atribuidos a su versión y ejecutor.

El [recorrido GUI real](../evidence/s1-20261201/p03-114-119/gui/result.json), ejecutado por QA distinto del producto, comprobó siete transferencias completed porGUID en seis rutas de archivo, con bytes/longitud/SHA medidos después de cada transferencia. Bajo CDPallow repetir el mismo nombre sobrescribe esa ruta: no se afirma que aparecieran siete nombres nuevos. Un comando HTTP autenticado modificó inventario; exports/descargas/recarga/idiomas fueron acciones GUI. Después se reinició ASP.NET con PID nuevo y se comprobaron cuatro recibos y dos originales exactos. No fue reinicio de Windows ni ensayo de servicio/TLS/MFA nativo. Ver [atribución, fallos y límites](../evidence/s1-20261201/p03-114-119/RESULTADOS.md).

![Aviso de recibo histórico1 frente a inventario2; conteos y botón de descarga](../evidence/s1-20261201/p03-114-119/gui/p03-old-receipt-after-write-es.png)

![Rack eliminado: recuperación de su export histórico2 frente a inventario3](../evidence/s1-20261201/p03-114-119/gui/p03-deleted-rack-historical-es.png)

QA inspeccionó las diez capturas y el coordinador estas dos. El selector histórico está por encima del encuadre de la segunda: su uso se acredita por el guion/DOM, no por esa imagen. LosPNG no prueban por sí solos bytes en disco ni todas las transiciones. Se conserva una observación visual menor ya conocida: desplazamiento horizontal de barra lateral con un literal largo; no se diagnosticó su origen/regresión ni se midió390px/responsive universal.

La nueva acción auditada `inventory.rack.json.export` tiene pruebas propias de metadatos/atomicidad. El censo histórico A03 y sus evidencias se conservan; no se afirma haber repetido o ampliado toda aquella matriz por añadir este productor.

El paso90 aplazado, la aceptación objetivo y la adopción final corresponden a Wascar. Este documento no modifica pesos o métrica por sí solo ni declara P04 terminado.
