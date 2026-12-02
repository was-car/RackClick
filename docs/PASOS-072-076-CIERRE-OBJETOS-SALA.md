# Pasos72–76 · Dosen y dispositivos finales de sala

1 de diciembre de 2026. Cerrados técnicamente los cinco checkpoints tras revisión independiente favorable. **D y todas las VM se conservan.** Se reutilizó la evidencia previa antes de corregir el único defecto reproducido; no se repite I-06.02 para ganar crédito.

## Resultado por paso

| Paso | Cobertura |
|---|---|
|72 / I-06.01|Matriz de alta genérica, BASE AP, plantilla privada/compartida V1 y hardware comercial independiente de sala. Ocho focos API/PG17.11 PASS: ubicación, tipos/puertos exactos, nuevas identidades/reset de plantillas, ocupación y traslados. AP BASE en EN/DE/ES no es un catálogo universal de AP.|
|73 / I-06.03|Edge/PG17.11 PASS: Dose y final movidos por GUI conservan UUID/puertos/cables; consultas actuales, dos CSV y HTML de cliente español contienen rutas actuales. Otra cuenta autorizada y avisos reales por DOM; revocación produce15 rechazos protegidos y14 tablas exactas. Recarga y reinicio propio.|
|74 / I-06.04|Un cable externo por UUID lógico; un puerto ocupado da409/port_occupied y la restricción UNIQUE nativa también lo rechaza. Dos puertos explícitos de Dose pueden tener sendos cables. Cambiar cara conserva ID/ocupación; no crea un paso interno.|
|75 / I-06.05|No se propone aplazamiento del alcance externo contratado. El PLAN histórico contradictorio no es autorización para retirarlo. I-07 conserva cuatro checkpoints pendientes, peso0 y su decisión física propia; no se declara resuelto o excluido de la primera entrega.|
|76 / I-06.06|Guiones, entrada QA nueva, positivos/negativos, persistencia, límites y cinco créditos originales contrastados por revisor distinto. La aceptación de Wascar y la integración instalada mantienen sus estados propios.|

La [matriz de soporte](SOPORTE-OBJETOS-SALA-I06.md) distingue una plantilla lógica de un perfil físico sellado. Las plantillas V1 no clonan el perfil comercial o todos sus metadatos físicos: crean IDs nuevos, reinician campos operativos y no copian cables. Se mantiene L59-02 de dirección power_dc de I-03. No se convierte ese límite previo en un aplazamiento nuevo de I-06.

## Corrección reproducida y candidata final

El Ubiquiti U7 Outdoor, perfil selected-nb-bd9d2291941ee640@selected506l-20261101-v1, se crea como endDevice independiente de sala con un RJ45 real. La interfaz ofrecía Mover y el servidor rechazaba422/hardware_operation_unsupported. El negativo previo se conserva. La primera corrección C# pasó seis de siete focos: el registro SQL049 rechazaba todo movimiento con perfil físico y revirtió la operación con compensation_journal_evidence_invalid. Ningún intento intermedio se presenta como aceptado.

Se añadió una ruta acotada id/roomId: verifica perfil/revisión sellados, kind y ubicación independiente; cambia sólo room_id/sort_order. Rechaza cambios de forma, perfil, padre, slot o ubicación de rack. La migración **050**, aditiva, conserva la función49 y sólo amplía la admisión del efecto original de una fila de ese tipo. SQL001–049 y los componentes históricos siguen exactos; no se desactiva el journal. La validación administrativa exige50 exacto y verifica sus digests antes de dar permisos, sin actualizar una fuente49 silenciosamente.

La rama50 de admisión se evalúa dentro de la transacción original; no es un verificador histórico postcommit. Su ensayo inverso separado pasa2/2: preview/ACK nativos, Undo y Redo conservan nueve tablas, perfil, puerto, cable y rutas, con reinicio propio. Nueve payloads estructurales quedan rechazados atómicamente. No se ejecutó una matriz de journals falsificados por SQL.

Publicación completa nueva de60 archivos de servidor y18 de frontend, sin dependencias nuevas: [manifiesto50](../evidence/s1-20261201/i06-072-076/CANDIDATA-I06-50.json). DLL e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2; manifiesto120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7. Frontend18 exacto respecto a49. El primer publish no coincidió con el inventario por apphost/web.config y se rechazó antes de crear candidata; se repitió usando las propiedades oficiales del SDK. Binlogs y logs de compilación quedan privados. No se mezclaron binarios históricos para completar la publicación.

Ocho pruebas CLR de migración/administración pasan desde una base48 nueva: conservación de048/049, migración49+50, recibos/digests, repetición, rollback, propietario y privilegios restringidos. El foco API comprueba además49→50 sin alterar usuarios/recibos anteriores y el rechazo de preparación49 sin actualización implícita. No es un Restore completo de archivo50.

## Reutilización y comprobación actual

I-06.02 conserva exactamente su acreditación anterior. Se reutilizan sus informes de edición/roles y borrado con impacto, los recorridos I-04/I-05 y las reglas de I-03. Se repitió sólo la regresión afectada de edición en la candidata50:16 commits GUI, todos los campos ofrecidos de Dose/final, dos roles de energía sobre puertos sin cable, siete negativos atómicos y persistencia tras reiniciar el proceso propio. No se recreó el producto ni se afirma todo modelo × operación × idioma.

Rutas73 se ejecutó primero sobre49 y después sobre50 con autoridad de manifiesto externo: las aserciones no se relajaron. La revocación bloquea las solicitudes siguientes de proyecto, consultas, informes/recibos y avisos; tras recarga ya no aparece el cliente. Las tarjetas/cables previamente leídos pueden permanecer en el DOM hasta recarga, y los archivos descargados siguen en el equipo. No se afirma borrado retroactivo de información ya entregada. Los detalles de un aviso son contexto histórico capturado; no sustituyen una consulta de ruta actual.

Las capturas son de viewport parcial. El aviso se comprobó por DOM/recibos; no se cita la imagen que sólo muestra informes como captura visible del aviso. Nombres literales/Unicode se tratan como datos, no como HTML activo. La evidencia actual cubre dos CSV y un HTML español completos, no todos los formatos o idiomas.

## QA visible y límites

[GUIA-QA-I06.html](../GUIA-QA-I06.html) contiene cinco recorridos con controles/campos concretos. **ABRIR-QA-I06.cmd / DETENER-QA-I06.cmd** usan un laboratorio50 nuevo independiente, con cuatro cuentas privadas, runtime sinDDL y datos sintéticos. No se reutiliza el binario49 de la entrada I04 para probar el AP corregido. Las credenciales sólo quedan en el archivo privado indicado por la entrada. Reabrir conserva datos; no se resetea la QA anterior.

Los QA-196–200 generales quedanplanned y los195 casos previos exactos. La guía no escribe resultados de Wascar ni atribuye unPass manual. El resultado del ciclo de vida automatizado de la entrada se registra en qa-entry; abrir ventanas del sistema sólo tiene mocks donde así se declara.

Esta candidata es técnica: HTTP loopback con MFA desactivado sólo para el laboratorio, no HTTPS/MFA instalado, servicioWindows o reinicioWindows. **Los instaladores y lectores de backup todavía fijados a49 no se han propagado a50**; no se recomienda instalar esta candidata por esa vía. Recuperación completa50, empaquetado y aceptación final conservan sus tareas propias. D, las demás VM, cuentas/bases/servicios ajenos, QA previa, RC9 y las candidatas48/49 permanecen sin tocar. No hay commits, push, publicación o despliegue.

## Contabilidad aplicada

Sólo72/73/74/75/76, cinco checkpoints de5/12: delta25/12. Se conserva I-06.02, otras52tareas, pesos, textos y fingerprintv4. Contabilidad aplicada497/12→87/2: **41,42→43,50/100 del cierre restante**,99done/181pending y17resultados técnicos completos. No es un porcentaje global del producto. Dictamen independiente favorable registrado sin hallazgos P0/P1/P2 abiertos. Próximo numerado: **77/I-07.01**, decisión física previa a código.

[Dictamen independiente](../evidence/s1-20261201/i06-072-076/review/DICTAMEN-FINAL.md) · [Aclaraciones de evidencia](../evidence/s1-20261201/i06-072-076/ACLARACIONES.md). Se acreditan sólo72–76; .02 y todas las decisiones de I-07 quedan intactas.
