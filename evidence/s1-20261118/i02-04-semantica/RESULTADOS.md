# Paso55 · Tanda2 · 18.11.2026

**Tanda2 revisada independientemente; paso55 incompleto.** I-02.04 continúa en progreso, crédito0. Son componentes aún desconectados; no se anuncian inversas nuevas, Rehacer ni una actualización de D.

## Implementado y ejecutado

- Reconocimiento de una fila de grupos v2 en esquema48: cinco perfiles de columnas y doce secciones; identidad/ámbito/localidad, tipos/NULL, campos derivados pertinentes, placement básico y datos cerrados. No normaliza el JSON, los nombres, colores, alias RJ45/PoE, fechas o decimales. Rechaza columnas desconocidas, duplicados, escapes mal formados y perfil/contexto incorrectos.
- Manifiesto documental: las doce secciones exactas comparten contexto, con ancla local de una fila, orden determinista y copia defensiva de metadatos. Raíz jerárquica con dominio público propio; su verificador comprueba las partes de todas las secciones mediante el transporte existente. **Create sólo valida metadatos**. Ni Create ni Verify interpretan JSON, observan filas, verifican relaciones o autorizan una operación.
- **403/403 unitarias PASS**:240 nuevas (65 de filas y175 del documento) y163 anteriores repetidas. **16/16 PostgreSQL17.11 PASS**:3 nuevas de compatibilidad de columnas/filas/nombres y13 anteriores de almacén/concurrencia repetidas. Cero omitidas o fallidas finales. Cada ejecución PG usa un cluster nuevo, runtime sin superusuario/ownership/CREATE y tablas de componente SELECT/INSERT; ambos clusters quedaron detenidos.
- Las tres pruebas nuevas PG contrastan todas las columnas de las cinco tablas reales, reconocen las doce clases de sección con datos sintéticos y comparan el control del nombre con btrim/char_length de PostgreSQL. Incluyen extremos0/1, alias RJ45/PoE, NULL/0, precisión decimal, timestamp capturado en UTC y límites Unicode. Son lectura/compatibilidad de filas, **no el productor transaccional del producto ni una ejecución de inversas**.
- SDK10.0.401, build final0 errores/avisos. Sin dependencias nuevas. [Fuentes y hashes](FUENTES.json), [ejecuciones](EJECUCIONES.json), [investigación](INVESTIGACION.md) y [plan de esta tanda](../../../docs/PLAN-I0204-SEMANTICA-02.md).

## Rojo y correcciones

Primero233/233 negativos fallaron por métodos NotImplementedException, después de compilar sin errores. Tras implementar, esos233 pasaron. Se añadieron dos negativos de precisión: una conversión decimal redondeaba y aceptaba un número apenas superior a90 y otro no representable exactamente por el perfil forward de .NET. Ambos fallaron con «No exception was thrown» antes de corregir, y pasan después con comparación numérica sin redondeo. El JSON capturado no se sustituye por el decimal convertido. Logs, TRX y binlogs únicos quedan privados; sus hashes están registrados.

La revisión detectó M01: el nombre de dispositivo no comprobaba el CHECK local de la tabla. Se conservó la fuente de referencia, se reprodujeron cuatro negativos (vacío, espacios,101ASCII,101emoji) y se corrigió mediante recuento de Unicode scalars tras btrim de U+0020, sin modificar el nombre. El control100emoji con espacios y la comparación con PostgreSQL pasan. El primer398+15 PASS se conserva como fase anterior al hallazgo, no como resultado final suficiente. [Resolución M01](RESOLUCION-M01.md).

No se conserva una copia binaria completa del build rojo inicial; sí su salida/TRX/binlog y la secuencia de pruebas/stubs observada. No se afirma reproducción binaria bit a bit de esa fase. Los controles de la revisión se registran aparte de los419 casos finales del autor.

## Límites y siguiente integración

El reconocedor recibe **un JsonElement de fila ya materializado**; no es un lector incremental, ni una cuota de memoria del conjunto, ni verifica conteos observados, duplicados entre filas, pertenencias/FK, dos extremos por cable, delta before/after o coherencia entre las doce secciones. El perfil numérico de watts/poe_budget exige representabilidad decimal exacta de los forwards .NET; no se declara compatible con cualquier numeric arbitrario insertado por el owner. Las propiedades/extensiones mantienen su JSON y no convierten sus números a decimal. Placement/perfil/slots existentes deben volver a contrastarse con tablas de servidor bajo locks.

La raíz documental liga las raíces de sección indirectamente; no se ha persistido en una tabla nueva ni está integrada con el almacén. No es MAC contra un owner de DB. Queda pendiente el productor/lector semántico en flujo y la verificación del subgrafo completo, adaptación v1, autoridad/causalidad, consentimiento, inversas33/8, Rehacer, DTO/API y migración. Las casillas principales del plan55 siguen abiertas.

Evidencia anterior reutilizada: bases55 y regresión v1 del paso56, con sus hashes históricos. El HTTP/GUI anterior no se repitió con esta DLL de desarrollo y no se presenta como ejecución nueva. Producción anterior, SQL/migrador48, paquetes, catálogo QA/guías/observaciones y todas las VM se conservan. Sin instalación, servicios/cuentas/certificados, commits o publicación.

Índice del cierre restante **1447/42=34,45/100**, sin crédito nuevo;55 y56 siguen en progreso. No es un porcentaje global nuevo de producto ni aceptación de Wascar.

[Dictamen de la tanda](review/DICTAMEN.md). No cierra el paso55 ni acredita integración del lector/productor o las inversas.
