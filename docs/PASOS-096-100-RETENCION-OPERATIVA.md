# Pasos 96–100 · A-04 · retención y correlación operativa

01.12.2026. Se conserva D, las demás VM, las instalaciones, los resultados personales y el paso 90 aplazado por Wascar. Se reutiliza la candidata completa **51-A03-01**: no hay compilación, nueva DLL, SQL, despliegue o instalador en esta tanda.

| Paso | Resultado técnico |
|---|---|
| 96 / A-04.01 | Política por clase de registro: mínimo 30 días, sin purga automática de recibos, fences, auditoría o evidencia. TTL de previews/consentimientos distinto del resultado confirmado. |
| 97 / A-04.02 | Canales de auditoría/logs separados; procedimiento de consulta y exportador local acotado de metadatos de la API existente. Correlación por identificadores observados, sin unión universal request/event/trace. |
| 98 / A-04.03 | Siete focos PG17.11 distintos verificados entre dos ejecuciones atribuidas, nueve pruebas del exportador y exportación real de dos cuerpos de respuesta HTTP. |
| 99 / A-04.04 | Manual de conservación, consulta, exportación, evidencia ausente, logs y límites de recuperación. No comandos de purga ni reconstrucción desde el navegador. |
| 100 / A-04.05 | Revisión independiente del alcance, fuentes y resultados antes de acreditar el cierre. La aceptación operativa final por Wascar permanece separada. |

## Decisión y reutilización

El contrato no ordena borrar al cumplir 30 días. El código ya conserva los resultados y cancelaciones sin filtro temporal. Se concreta esa opción conservadora, compatible con el mínimo acordado, y se prueba; añadir un job de borrado crearía riesgo sin resolver la necesidad. Se mantienen esquema 51, transacciones, autorizaciones, compensación y dependencias existentes. Una futura reducción requiere protocolo antireplay y revisión de conservación.

Se reutilizan A03, los contratos de operaciones/auditoría, ILogger y las evidencias de compensación I-02. El censo de acciones y las pruebas previas mantienen su atribución; no se vuelven a contar como ejecuciones nuevas. El índice MCP dio orientación de mejor esfuerzo; las conclusiones usan lectura directa del worktree aislado, no una afirmación de completitud del mapa.

La herramienta nueva [export_audit_metadata.py](../tools/export_audit_metadata.py) trabaja **offline** con cuerpos ya guardados del GET de auditoría. Valida un contrato cerrado y conserva únicamente evento/fecha UTC/actor UUID/request UUID/recurso UUID. Omite nombre y acción libres, además de cualquier payload o detalle interno. Rechaza destinos existentes y declara explícitamente que no crea backup, input de restauración, snapshot multipágina ni prueba de autenticidad del servidor. No inicia sesión, consulta DB, hace HTTP ni modifica el servidor.

## Pruebas ejecutadas

- **Retención de committed y cancelled:** antes de 30 días, 30 días exactos, después de 30 días y 365 días. Las edades son exactas respecto al ancla UTC de PostgreSQL del fixture; se registra el tiempo posterior hasta HTTP. No se alteró el reloj del sistema. Replay y status conservan sus bytes antes/después de envejecer, con inventario/recibos/auditoría sin nuevas escrituras. El JSON compacto inicial puede diferir en espacios/orden del replay procedente de jsonb; su contenido es igual.
- **Fence antiguo e incertidumbre:** `notRecorded` no confirma éxito; una cancelación durable posterior impide la llegada tardía, también con un año de antigüedad. Misma intención tardía: 409 `operation_cancelled`; otra intención con la clave: 409 `request_id_reused`.
- **Compensación:** undo y redo antiguos usan el flujo nativo de preview/reservas/impacto/ACK/consentimiento. Tras corrupción parcial deliberada de evidencia en el laboratorio, preview y aplicación con consentimiento válido previo responden 409 `compensation_evidence_missing`; el camino sin consentimiento tampoco permite un fallback. Snapshots completos ordenados permanecen idénticos. El recibo confirmado sigue consultable/repetible en ese caso; no se ha borrado su metadata.
- **Auditoría antigua y ámbitos:** tres escrituras HTTP reales envejecidas se leen con paginación, actor, recurso, request y event/operation vinculados. Una segunda identidad no hereda recibos; otro cliente devuelve 404 y la cuenta sin autoridad global recibe 403 en auditoría. Sin escrituras por consultar.
- **Fallo después de INSERT audit:** un testigo no transaccional demuestra que se alcanzó el punto; inventario/revisión/recibo/auditoría se revierten juntos. El 503 contiene un `traceId` que aparece en el log privado de esa solicitud. Canario, contraseña, cookie, CSRF y credenciales SQL sintéticos no aparecen en respuesta/log. Es un foco concreto, no certificación de todos los logs o secretos posibles.
- **Exportador: 9/9**, sin omisiones, más mutación temporal que copiaba texto libre: detectada y archivo restaurado por hash. Durante el desarrollo se reprodujo y corrigió un `AttributeError` propio al consultar un cursor con fila no objeto; cuatro subcasos ahora reciben rechazo saneado. La prueba inicial sin componente no es una reproducción de fallo del producto.
- **Exportación operacional:** el coordinador ejecutó la CLI sobre dos cuerpos GET reales del último laboratorio, con dos eventos; UUID/UTC coinciden exactamente, se omiten los textos y se verifica SHA256. Los cuerpos originales y el archivo de salida quedan privados; se publica sólo el recibo de comprobación.

Contabilidad de pruebas PG honesta: run-01 falló por el tag `SET` anterior al JSON del fixture de reloj. Run-02 ejecutó siete métodos: seis correctos y uno fallido por usar un consentimiento aleatorio que devolvía 404 antes de inspeccionar evidencia. Run-03 repitió sólo ese foco con un consentimiento **real previo** y el de auditoría para guardar páginas: **2/2 correctos**. Son **siete focos distintos verificados**, no otra corrida conjunta 7/7. Los cinco métodos no repetidos y todos los helpers conservan AST idéntico. Intentos anteriores y logs completos se conservan privados.

Entorno: Windows 11, PostgreSQL 17.11 nuevo, runtime restringido sin DDL/propiedad conforme al fixture; Python 3.12.3 para exportación. Aplicación de laboratorio con proveedor MFA explícitamente desactivado; no servicio instalado, TLS/DPAPI, reinicio Windows o GUI manual de Wascar. Todos los procesos propios terminaron. No fue necesaria otra regresión de producto porque sus 79 archivos permanecen idénticos a la candidata reutilizada.

## Límites operativos

Conservar registros no es capacidad de disco ilimitada. Vigilar espacio y backups; no borrar por tabla/fecha para hacer limpieza. No existe aquí purga ni retención nueva de backups/claves. Si se pierden **todos** los testigos o se restaura una historia anterior, no puede garantizarse el antireplay histórico; se detiene el reenvío y se resuelve la pérdida, sin fabricar confirmaciones.

El exportador no aplica ACL al destino, no autentica páginas guardadas ni valida automáticamente que filtros/cursores sean iguales: el operador usa un destino privado y conserva la hoja de selección. Sus límites son 32 páginas, 100 eventos por página y 1 MiB por cuerpo; no descarga datos ni automatiza correlación. `capturedUtc` es la transformación local. Las páginas no son un snapshot global y Systemhaus revision no es una versión global de auditoría.

La candidata y las fuentes contrastadas corresponden a `.local/github-installable-20261112/worktree`. Las diferencias previas con el árbol exterior permanecen; sólo se reflejan los archivos propios nuevos. No se afirma que la raíz exterior completa reconstruya esa candidata. La herramienta queda en fuentes y el caso QA-213 se prepara como planned, sin anunciarla instalada o escribir resultados de Wascar.

[Política y manual completo](POLITICA-A04-RETENCION-Y-CORRELACION.md) · [Plan](PLAN-A04-PASOS-096-100.md) · [Evidencia](../evidence/s1-20261201/a04-096-100/RESULTADOS.md) · [Dictamen independiente](../evidence/s1-20261201/a04-096-100/review/DICTAMEN.md).
