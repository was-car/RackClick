> **Historical local-laboratory record, 1 December 2026.** The paths and launchers below refer to the original developer workspace, not a fresh GitHub clone. For the current publicly reproducible schema51 demo and its new credentials use the [illustrated EN/DE/ES guide](docs/FIRST-STEPS.en.md). No existing lab or VM is copied or opened by that guide.

# RackClick actual · laboratorio local con los 50 clientes

01.12.2026. Candidata completa **51-P01-02**, la última revisada de los pasos101–107. Laboratorio nuevo, persistente y separado de D, de las VM y de las otras QA. No es un instalador ni una actualización de sus servicios.

1. Abre `ABRIR-RACKCLICK-ACTUAL.cmd` desde `C:\RackClick_SVR`. Inicia o reabre **los mismos datos** y abre un navegador propio y el archivo privado de acceso.
2. Usa la URL que muestra y la cuenta **wascar-pruebas**. La contraseña está sólo en `ACCESO-PRIVADO.txt`, dentro del directorio privado identificado por el lanzador; no se guarda en este documento ni en el repositorio.
3. En **Infraestructura → Clientes** aparecen los50clientes sintéticos, con empresas en inglés, alemán y español. Abre cliente → sitio → edificio → sala → rack para revisar sus equipos, puertos y conexiones. El catálogo incluido es el de la candidata, sin volver a crear sus modelos.
4. En **Administración → Datos de inventario → Importar en clientes nuevos** está el flujo P01 nuevo. Guarda el original, revisa asignaciones/plan y confirma sólo el destino deseado. La importación crea clientes nuevos; los50existentes no se sobrescriben. Usa un archivo sintético al probar.
5. Para terminar el servidor y PostgreSQL propios, abre `DETENER-RACKCLICK-ACTUAL.cmd`. Cerrar una pestaña no detiene el laboratorio. Reabrirlo no recarga la demo ni descarta tus cambios. No cierres procesos por nombre ni borres su carpeta.

La URL es HTTP de loopback y sólo sirve en este equipo. El proveedor **MFA nativo está desactivado explícitamente en este laboratorio**, igual que en los ensayos de fuentes; su prueba HTTPS/DPAPI corresponde al entorno Windows instalado. Esto no cambia el MFA de D.

## Datos comprobados al preparar

| Colección | Cantidad |
|---|---:|
| Clientes | 50 |
| Sitios | 66 |
| Edificios | 88 |
| Salas | 226 |
| Racks | 180 |
| Equipos y objetos | 1563 |
| Grupos de puertos | 2869 |
| Puertos | 20665 |
| Conexiones | 2207 |

La carga se ejecutó una sola vez mediante la API nativa de Demo50, sobre base vacía, con sesión/CSRF/actor/revisión/UUID propios. No se leyó ni copió la DB de D. Base y roles son nuevos; runtime sin propiedad ni DDL, preparado mediante la CLI existente. Se verificaron acceso, frontend exacto, API P01, tres jerarquías y los nueve recuentos antes/después de una parada/reapertura. Tus cambios posteriores pueden variar esas cifras; no se restablecen automáticamente.

El lanzador comprueba los79archivos de la candidata y sus hashes antes de abrirla. Se reutilizan `Qa-Local.py`, su supervisor/Job Object y `MatrixLab`; no se instala un servicio, se descarga un runtime o se compila producto. Datos/contraseñas/logs se conservan bajo `.local`, con directorios privados. La ruta de acceso vigente, sin contraseña, está en `.local/qa-p01-101107/PUBLIC-INFO.json`.

[Manual de importación P01](docs/P01-IMPORTACION-NORMAL-101-107.md) · [Registro del arranque](evidence/s1-20261201/p01-demo50-manual/RESULTADOS.md).

Es disponibilidad para tus pruebas, **no aceptación automática**. El paso90 sigue aplazado y no se modifica tu historial de QA. El índice de cierre restante se conserva en **49,61/100**, sin puntos nuevos por levantar este laboratorio.
