## Adenda01.12 · ejecución delegada

Wascar delegó el recorrido a Codex.86 queda verificado técnicamente con foco/revisión propios bajo conciliaciónv5;87–89 conservados,90yaceptaciónobjetivo pendientes. No hace falta que Wascar repita ahora esos controles. Índice45,75/100del cierre restante; sin aceptación automática ni cambios en D.

[Conciliaciónv5](CONCILIACION-A02-DELEGACION-V5.md). El informe anterior se conserva a continuación como historia.

# Pasos 86–90 · A-02 · aceptación administrativa preparada

01.12.2026. **Pruebas técnicas terminadas; aceptación visual de Wascar pendiente.** Wascar confirma ratón y teclado como uso habitual y responde que aún no ha realizado el recorrido. Voz no forma parte de este ensayo. D, las VM y la QA instalada no se han usado ni modificado.

## Resultado por paso

| Paso | Resultado actual | Evidencia y límite |
|---|---|---|
| 86 / A-02.01 | En progreso | Relaciones, homónimos, UUID, ambos tipos de grupo, varios padres explícitos y efectivos comprobados por GUI. Preparada guía; falta que **Wascar recorra y acepte**. No se convierte un test en aceptación. |
| 87 / A-02.02 | Comprobación técnica realizada | Misma sesión: quitar edición produce403 y conserva lectura por otro grupo; quitar última lectura produce404 en lectura/escritura, /me sigue200. Recarga retira cliente/rack; restaurados los caminos sintéticos. No promete push universal ni borrar datos ya recibidos. |
| 88 / A-02.03 | Comprobación técnica realizada | Alta real, navegación, estado, contraseña, consulta/revocación de sesiones y auditoría con contexto. Registrados navegador, ubicación, conflictos y adaptación de runners antiguos. Falta la valoración visual de Wascar del conjunto. |
| 89 / A-02.04 | Comprobación técnica realizada | Foco/Enter/Tab, EN/DE/ES y390px; resultados previos conservados y guía independiente con guardado explícito. Corregidos fallos reproducidos sólo de los auxiliares de QA, sin rediseñar RC9. |
| 90 / A-02.05 | Pendiente | Revisión independiente registrada en la evidencia; el cierre exige además la aceptación de Wascar indicada en86 y en el criterio de A-02. |

La atribución y contabilidad finales se registran en `evidence/s1-20261201/a02-086-090/CIERRE.json`, tras dictamen. No se acredita A-02 completo ni una instalación nativa.

## Cómo revisar sin instalar ni tocar D

1. En este equipo abre `C:\RackClick_SVR` y haz doble clic en **ABRIR-QA-A02.cmd**. No necesita elevar PowerShell ni modificar VMware. La entrada inicia/reabre solamente su laboratorio persistente, sin reiniciar sus datos.
2. Se abren Edge con **GUIA-QA-A02.html** y la aplicación local, además de **ACCESO-PRIVADO.txt**. Las cuatro contraseñas sintéticas son distintas; están únicamente en ese archivo privado. No copiarlas al chat, resultados o capturas.
3. La guía debe identificar candidata **51-A01-01**, instancia `manual-qa-a02-23e0a158cf2347b28bdd4703036bb41c` y URL **http://127.0.0.1:51610**. Si no coincide, detener y comunicarlo. No usar la antigua GUIA-QA-WASCAR como prueba de esta candidata.
4. Entrar como **relations-admin**. La guía señala panel, selector, usuario/UUID, botón y resultado de cada caso. Para otra cuenta, usar un perfil/ventana privada independiente, sin compartir cookies. **a02-admin-alt** es el administrador alternativo; **a02-technician** permite contrastar los dos caminos de acceso y **relations-reader** sólo lectura, sin administración.
5. Recorrer86–89 en orden. Los grupos homónimos **Técnicos <img> 東京** y **Clientes homónimos** conservan nombres pero tienen UUID diferentes. El cliente es exactamente **Cliente <b>literal</b>**; las etiquetas se muestran como texto. No existe herencia AD: el segundo grupo de clientes no obtiene concesiones del primero por contener el mismo cliente.
6. Elegir resultado, escribir ubicación/observación y pulsar **Guardar** en cada caso. Cambiar idioma no traduce nombres propios ni borra borradores. Ante un conflicto de revisión, usar **Comprobar resultado → Cancelar intención anterior → Actualizar cuentas → nueva intención**, como explica el guion; no repetir una intención incierta.
7. El caso90 permite aceptar únicamente con los anteriores completos, identificación de Wascar y decisión explícita. Si hay observaciones, conservarlas; no marcar Pass por disponibilidad. Exportar el JSON de resultados y comunicarlo. La importación comprueba candidata/instancia y no pisa resultados existentes.
8. Al terminar, **DETENER-QA-A02.cmd** detiene sólo este laboratorio y conserva sus datos/resultados. Reabrir no reinstala. No hace falta encender ni apagar VM.

El aviso de MFA no disponible es esperado **en este proceso de laboratorio**: proveedor Windows desactivado expresamente, HTTP loopback y cuentas nuevas sintéticas. No cambia MFA de D ni reemplaza pruebas de HTTPS/DPAPI/servicio Windows. La edición y revocación en el laboratorio cambian sólo sus datos de prueba.

## Referencia, verificación y límites

Candidata reutilizada completa: esquema51,79archivos (61servidor/18frontend), sin reconstrucción. Manifiesto `cb7ba29a212a77fed45b4a8c6a74cd07f446e3f5e9ec15bacf30474796c6f618`; DLL `7e5fab714915a74a972dfd94bb938706e8f18e074aea07a6da902abc1a0d1b80`; frontend `edbf01df528315d56f91a9318d90f60c71e46124f6ea58aa81952fa939c3191f`. C1 TCP15/15 y MFA59/59 de A-01 se reutilizan con su atribución original; no se repiten ni suman aquí.

Edge158.0.4370.45 y PostgreSQL17.11 reales sobre laboratorios nuevos con owner/runtime distintos. Cuatro recorridos finales: relaciones, navegación, efectivos y ciclo administrativo. Un foco separado comprueba retirada con sesión abierta.11pruebas propias de guía/entrada pasan en la revisión del coordinador; los60controles pertinentes del trabajador incluyen regresión anterior y no se suman como nuevas funciones. La guía tiene controles Edge adicionales y rojo/verde de los defectos.73tablas públicas exactas tras stop/start del laboratorio persistente; no se infiere un reinicio de Windows.

Runners históricos adaptados en copias privadas: esperar el estado efectivo del fieldset, selector compartido de usuario,14destinos actuales y preferencias personales de idioma (tres escrituras legítimas diferenciadas). No se relajan controles del servidor ni se presenta igualdad de las filas que cambian por esas preferencias. Fallos e intentos intermedios se conservan; los siete runners históricos no se declaran todos verdes.

Auxiliares corregidos: importación diferida que podía pisar un borrador o un resultado ajeno; traducción del aviso sin guardar; despacho `--profile manual open` que podía abrir la guía anterior. Negativos previos y positivos posteriores conservados. No cambian producto, SQL, dependencias, candidata ni entregas. QA207–211planned en el catálogo general y206casos anteriores exactos; la guía propia disponible no escribe resultados de Wascar.

Evidencia: [RESULTADOS](../evidence/s1-20261201/a02-086-090/RESULTADOS.md), [dictamen independiente](../evidence/s1-20261201/a02-086-090/review/DICTAMEN.md). [Plan previo](PLAN-A02-PASOS-086-090.md). Sin commits, push, publicación o despliegue. Fuentes/locks originales y guías previas conservados.

Revisión favorable87–89 técnica;86en progreso y90pendiente. Índice **45,50/100 del cierre restante** (+0,75),111done/168pending/1in_progress. No es un porcentaje global del producto. ObservaciónP3: en capturaEN390 tras scrollIntoView artificial, parte del título queda bajo cabecera fija; contrastar en el recorrido manual. Enter14destinos/Tab no acredita hit-testing o accesibilidad universales.
