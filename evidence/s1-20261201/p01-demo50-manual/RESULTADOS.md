# Última candidata levantada con Demo50 para Wascar

01.12.2026. Usuario pide levantar ahora la última versión con todos los datos sintéticos. Se reutilizan candidata51-P01-02 y sus79miembros congelados, API nativa de Demo50, MatrixLab y supervisor persistenteQa-Local. No hubo build, instalación, descarga, cambio de producto/SQL/dependencias o acceso a D/VM. Investigación proporcional de operación: inspección de Qa-A02/Qa-I07/Qa-Local, pg_support, MatrixLab y endpoints de inventario existentes; no hay una biblioteca nueva que adoptar.

**PASS operativo local.** Base/owner/runtime/admin/contraseña nuevos, sólo loopback; SQL001–051, runtime preparado porCLI de esquema. Carga Demo50 una sola vez víaAPI sobre inventario vacío, con recibo privado, sin retry. Datos50clientes/66sitios/88edificios/226salas/180racks/1563equipos-objetos/2869grupos/20665puertos/2207conexiones. EmpresasEN/DE/ES incluidas; no copia de D.

Coordinador ejecutó `Qa-P01.py start`, humo antes de reapertura, `stop`, `start` y humo después. Los dos JSON públicos son exactamente iguales: nueve conteos, mismos UUID de tres jerarquíasEN/DE/ES leídas por API, nuevo endpoint de importación200notRecorded y SHA del app.js exacto de la candidata. Cada humo usa login propio y autoridad; no modifica inventario. GET ready y propiedad del listener ligados al proceso propio por el motor existente. No prueba a aceptar manualmente ni matriz de cargas nuevas.

Se ejecutó `Qa-P01.py open`, salida0, para lanzar Edge con perfil propio y abrir el archivo local privado de acceso. El navegador integrado no pudo abrirse: el primer intento fue descartado por kernel reiniciado y el segundo devolvió `The browser access host is unavailable`. No se atribuye una comprobación visual nueva del navegador ni un loginGUI deWascar. Se ofrece URL directa, cuenta nueva y contraseña en archivo privado ya abierto; ningún secreto se publica.

El proveedorMFA nativo se mantiene explícitamente desactivado sólo en este laboratorio HTTP. El accesoHTTPS/DPAPI de la instalación es otro entorno y no se modifica. Cerrar pestaña no para el servicio propio; los CMD permiten parar/reabrir sin recargar la demo. Se deja el laboratorio **en ejecución** para el usuario, con datos persistentes. Se conserva todo lo anterior. No se declaran agentes trabajando tras el cierre.

Revisión acotada del auxiliar registrada aparte. Índice de cierre restante49,61/100sin cambio; paso90 y aceptación finalP01 pendientes. Sin commits/push/publicación.

[Instrucciones](../../../LEEME-RACKCLICK-ACTUAL.md) · [Antes](ANTES-REAPERTURA.json) · [Después](DESPUES-REAPERTURA.json) · [Revisión](REVISION-AUXILIAR.md).
