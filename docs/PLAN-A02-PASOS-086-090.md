# A-02 · pasos86–90 · recorrido administrativo existente

01.12.2026. Encargo de Wascar: continuar los cinco pasos, preservar D y reutilizar evidencia antes de implementar. Wascar confirma **ratón y teclado** como entrada habitual; voz queda fuera de este ensayo por esa respuesta, sin afirmar compatibilidad universal.

## Alcance y orden

1. **86/A-02.01**: preparar y contrastar usuario→pertenencias→efectivos y grupo→miembros/concesiones, con ambos tipos de grupo, homónimos y varios padres explícitos. El texto exige que **Wascar recorra**: una prueba automatizada no reemplaza su aceptación.
2. **87/A-02.02**: comprobar con la misma sesión abierta la retirada de acceso y la actualización de lectura/escritura, sin prometer borrado remoto de datos ya renderizados. Reutilizar C1 actual y añadir comprobación de GUI.
3. **88/A-02.03**: recorrer reset/estado/sesiones/auditoría/altas/navegación en la candidata actual; registrar ubicaciones, navegador y defectos observados. No forzar último administrador ni tocar usuarios reales.
4. **89/A-02.04**: conservar resultados y versiones anteriores, verificar ratón/teclado en el alcance habitual y corregir únicamente fallos reproducidos; no rediseñar RC9. Guiones/resultados de Wascar permanecen independientes.
5. **90/A-02.05**: revisión distinta y conciliación de criterios/evidencia. El cierre completo queda pendiente si Wascar no ha aceptado el recorrido visual; no convertir «disponible» o «automatizado PASS» en aceptación manual.

## Investigación y decisión previa

Reutilizar `UX-ADMINISTRACION-ARBOL`, `INTEGRACION-ALTA-GRUPOS-WINDOWS-QA-S1`, `GUI-AUDITORIA-CONTEXTO-55`, QA12–28/34/78/85–93 y los runners/browser-admin existentes. Los cierres históricos1150–1509 están en ROOT, no todos en el checkout aislado; no ejecutar sus pins antiguos como si fueran actuales.

C1 acaba de atribuirse a la candidata51-A01-01 con15TCP+59Quality. No se repite por inercia. Los guiones de GUI restaurada disponibles pertenecen a otra candidata: se conservan; no certifican51. Se preparará una entrada independiente, reutilizando la infraestructura de ciclo de vida de QA local y el fixture relacional existente, con SQL/usuario owner y runtime distintos, credenciales nuevas privadas, puertos loopback y candidato fijado por hash.

Se revisan las [Web Interface Guidelines originales](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md), consultadas01.12, para labels, foco visible, teclado, legibilidad y overflow. Se usa el patrón de pruebas Edge/CDP ya presente y Node fijado; no se añade biblioteca ni se cambia versión. El alcance es comprobar producto local, no crear un sitio o maqueta nuevo. Para control nativo puntual se dispone de Computer Use; no se presume una inspección visual por haber leído DOM.

Referencia congelada: esquema51,79archivos; manifiesto `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618`, DLL `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80`, frontend `edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`. El proveedor Windows MFA queda desactivado sólo en el proceso de este laboratorio administrativo; no cambia D ni acredita MFA nativo.

## Registros y preservación

Trabajo privado: `.local/a02-8690-20261201`; evidencia sanitizada: `evidence/s1-20261201/a02-086-090`. Antes de modificar: hashes, HEAD/status y copias de documentos/QA existentes. Sin commits, push, publicación, instalación, VM ni operaciones en D. Logs, claves y binlogs privados. Toda modificación visible exige caso/guía con disponibilidad real; los resultados personales previos no se sobrescriben.

Ruling: los pasos86y90 no se acreditan por una prueba del desarrollador. Preparar la revisión de Wascar es trabajo autorizado; su aceptación se solicitará sobre un recorrido y un entorno concretos ya verificados. Los demás checkpoints sólo reciben crédito si su evidencia y revisión satisfacen su texto, conservando los pesos congelados.
