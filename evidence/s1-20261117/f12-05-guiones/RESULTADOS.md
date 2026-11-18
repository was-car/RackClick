# Paso48 / F-12.05 · guiones y disposición de revisión

17.11.2026. **F-12.05 completado técnicamente con revisión independiente favorable.** Se prepara el cierre del criterio «Actualizar guiones/evidencias de candidata y obtener revisión independiente antes de habilitar MFA en QA».

## Qué cambió

- Nuevo [guion vigente](../../../docs/GUION-QA-MFA-F12-48-01.md): precondiciones reales, abrir navegador/URL, campos y botones, enrolamiento, siguiente login, administración, reautenticación, recuperación, idiomas, parada y registro privado. Conserva las identidades/observaciones personales y separa expectativas de hechos ya ejecutados.
- Nuevo [registro de disposición](../../../docs/F12-DISPOSICION-QA-48-01.json): enlaza el registro congelado de44 con el estado actual de revisión. Suplementa aquel estado histórico sin cambiar un byte del ZIP, la aplicación o las evidencias antiguas.
- [Índice de referencias](REFERENCIAS.json): recibos, dictámenes y sellos con alcance explícito. En44/45 el sello es de la carpeta del revisor; en46/47 es de la carpeta de evidencia completa. No se inventó un manifiesto global para44/45.
- [Contraste fresco](CONTRASTE.json):3.514 comprobaciones de archivos, identidad, sellos, cuentas de resultados y etiquetas del guion pasan. **Son comprobaciones de evidencia/integridad, no3.514 pruebas nuevas del producto ni puntos de progreso.**

Sólo documentos/metadatos de48 y scripts privados de verificación. No hay cambios de aplicación, SQL, dependencias, paquetes, roles, cuentas, claves, servicios, certificados o disponibilidad de QA. No se accedió a ninguna VM ni a D; sin builds, commits, push o publicación.

## Reutilización contrastada

| Paso | Evidencia ya existente y ligada a estos bytes | Qué no se atribuye a48 |
|---|---|---|
|44 / F12.01 | Manifiesto aplicación3ef5e4e9…, servidor768df75e…, frontendf46d3b69…,48SQL,2021payloads/2023entradas ZIP,26operadores y dependencias fijadas. Registro/dictamen conservados. | No hay otra construcción, instalación o Release. |
|45 / F12.02 |55casosPASS,52con solicitudesHTTP y3auxiliares; cuatro negativosHTTP propios del revisor. Qualitya545… separada de774…; misma DLL de producto. | No se reejecuta la suite ni se llama TLS a TestServer. La clase histórica con rol administrador conserva su límite. |
|46 / F12.03 | Tres recorridos Edge/KestrelTLS/proveedor Windows normal y16bloques funcionales; cookiesSecure/HttpOnly/Strict, enrolamiento/verify, reautenticación y recuperación. | **Arnés exit1, hijo failed, ambos flags de restauración global de raícesfalse.** En aquel ensayo la CA propia se retiró y17raíces previas seguían presentes; una adicional de causa no medida se conservó.48 no consulta ni modifica certificados ni afirma su estado actual. |
|47 / F12.04 |26Python,28Quality(10puros+18DataAdmin),64Node, un Edge/dos bloques/tresSVG y11denegaciones42501 con53relaciones. Revisión independiente con29Node y29controles propios. | No auditoría universal. Se conservan297coincidencias clasificadas del escáner, cero secretos confirmados/pendientes, y la dependencia de ubicación privada de los arneses archivados. |

El ZIP sigue siendo **interno y no instalable por la vía del operador**: `CANDIDATE.json` no es `bundle.json`. No copiar DLL/SQL aislados a una instalación ni pasarlo a Online20/OfflineBundle. Los cinco ZIP20 anteriores permanecen intactos; los manuales de C/instalador10 siguen siendo históricos.

## Disposición de QA

La revisión de48 es un requisito previo. **No habilita MFA en QA ni transforma en disponibles los casos QA181–186.** Continúan `planned`; el catálogo y el HTML de la guía personal permanecen byte a byte iguales. No se leen ni rellenan observaciones de Wascar.

Antes de una futura disponibilidad manual se necesitan la cadena Windows integrada y ensayada para esos bytes, una instalación de laboratorio identificada con HTTPS/custodia/cuentas/backups comprobados, conciliación de guiones/casos con esa instalación y la decisión de habilitación/QA correspondiente. No se interpreta el cierre técnico como aceptación de Wascar, despliegue o cumplimiento de otros hitos.

La política vigente sigue siendo45días, con exención sólo para las capacidades globales `systemhaus.manage` y `security.manage`; nuevas cuentas desde creación, existentes desde activación persistida, sin reiniciar plazo al desactivar. No se vuelve a decidir D2 ni se cambia esa política.

## Comandos y entorno de esta tanda

Se ejecutó `C:/Python312/python.exe -X utf8 -B .local/f1205-20261117/collect.py` desde la raíz para contrastar bytes/sellos/resultados y las etiquetas contra los archivos reales. El script es privado, dependiente de la ubicación de la candidata; no se presenta como herramienta soportada desde un clon limpio. No inicia procesos de aplicación, PostgreSQL o navegador. Comandos de generación/cierre y su resultado final constarán en `VERIFICACION-CIERRE.json`.

Primera lectura de sellos: el comprobador buscó un SHA256SUMS global inexistente en44. Se corrigió para usar el sello real de su revisor (y el de45), manteniendo el alcance enREFERENCIAS. El contraste completo posterior pasó. No se fabricó un sello, no se modificó evidencia previa y no se contabiliza aquel error de lectura como defecto del producto o negativo de seguridad.

Las fuentes644raíz/656worktree y98archivos de evidencia previos se contrastaron con las instantáneas anteriores. Se preservan la candidata completa, los48SQL, Quality y los paquetes históricos. No hubo una ejecución nueva de MFA/HTTP/PG/Edge/TLS durante48.

## Cierre acreditado

Con revisión independiente favorable, sólo F12.05 pasa a `done`, peso0: **2699/84 =32,13/100 del cierre restante**, sin incremento ni porcentaje global nuevo. Los cinco checkpoints técnicos F12 quedan completados; sus hitos de integración/aceptación más amplios no se acreditan por ese recuento. Los demás checkpoints, criterios, pesos y resultados QA se conservan. Siguiente paso numerado: **49 / A-01.01**.

[Dictamen independiente](review/DICTAMEN.md). Cierre técnico de F12.05; no habilita QA, no instala y no sustituye la aceptación de Wascar.
