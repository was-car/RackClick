# RackClick

Las fuentes incluyen perfiles documentales por cliente, QR y exportación de racks, preferencias de visualización multilingües y administración de certificados HTTPS para el laboratorio Windows dedicado. [Administración de certificados y disponibilidad](docs/HTTPS-CERTIFICATES-STATUS.md) · [Plan de desarrollo numerado](docs/PLAN-PUBLICO-271.html).

**[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md)**

**Manual detallado HTML por perfiles:** [descargar ZIP](https://github.com/was-car/RackClick/raw/refs/heads/main/docs/manual/RackClick-Manual-EN-DE-ES-03.zip) · [cómo abrirlo](docs/manual/README.md). Incluye instalación, administrador, técnico, usuario de cliente y MFA: 62 capítulos, 215 pasos por idioma e imágenes con indicaciones.

RackClick documenta una red como se encuentra físicamente: **clientes, salas, racks, equipos y sus puertos reales**. Abre un rack, alterna frontal y trasera, y selecciona dos puertos compatibles con **Click–Click** para documentar un cable. Sigue sus extremos por la infraestructura del cliente sin perder el contexto físico.

El servidor guarda el inventario compartido en PostgreSQL y comprueba los permisos y ámbitos de cada usuario. La jerarquía es **Systemhaus → clientes → sitios → edificios → salas → racks → equipos → puertos y conexiones**. También incluye tomas de pared y dispositivos finales de sala.

![Vista de rack de RackClick con controles numerados](docs/images/guide51/02-rack-es.png)

## Comenzar con la demo actual de 50 clientes

Sigue **[Primeros pasos: descargar, iniciar y recorrer](docs/PRIMEROS-PASOS.es.md)**. La guía ilustrada explica cómo abrir PowerShell, preparar requisitos, compilar las fuentes actuales, consultar el acceso generado localmente y realizar las primeras operaciones de rack, equipo y copia de inventario.

Las fuentes actuales usan **esquema 52**. El nuevo lanzador `tools/start_demo50.py` prepara un laboratorio local separado con **50 clientes sintéticos**, 180 racks, 1563 equipos, 20665 puertos y 2207 conexiones. Las empresas ficticias tienen 17 nombres ingleses, 17 alemanes y 16 españoles. No se distribuye una contraseña común ni se importan cuentas de usuarios.

Es una **demo desde fuentes para Windows x64**, no una instalación como servicio Windows. Usa HTTP sólo en loopback, desactiva expresamente MFA, crea una base nueva y credenciales aleatorias por ejecución y detiene únicamente sus propios procesos. La guía explica cómo conservar una exportación antes de terminar. La primera compilación y descarga puede tardar más que el recorrido inicial de la interfaz.

## Qué puedes recorrer

- Frontal y trasera interactivos, bandejas y equipos de sobremesa montados, grupos de conectores, estados de puertos, documentación PoE y cableado físico.
- Catálogo con búsqueda: **884 revisiones de perfiles para 877 modelos comerciales distintos**, incluidos los 506 seleccionados originalmente, routers de proveedores alemanes y repetidores. Una revisión no equivale a otro modelo físico. Los dibujos son representaciones técnicas, no monitorización en vivo.
- Edición por ámbito de cliente, grupos de usuarios y clientes, capacidades, auditoría y guardado confirmado por el servidor.
- Deshacer/Rehacer con revisión, permisos actuales y controles de concurrencia; no sobreescribe el cambio posterior de otro técnico.
- Importación/exportación de inventario, informes JSON/CSV/XLSX/SVG, instantáneas y búsqueda. El reemplazo por cliente y el global tienen vista previa y rescate explícitos; el JSON de inventario no es un backup completo de PostgreSQL o del servidor.
- Interfaz en inglés, alemán y español. Los nombres escritos por el usuario se conservan.

MFA nativo y su administración existen en el despliegue Windows. La política concede **45 días** a usuarios ordinarios, técnicos y administradores de clientes antes de exigir MFA; los administradores globales del Systemhaus están exentos. **La demo de fuentes en loopback no ensaya MFA nativo ni la custodia de sus claves.**

## Instalador Windows Server: otra versión

La **[Release Windows Online20 existente](https://github.com/was-car/RackClick/releases/tag/windows-online20-schema48-admin-data)** es un instalador histórico de pruebas con **esquema 48**. Su [manual de instalación](docs/INSTALACION20-PASO-A-PASO.md) requiere Windows Server 2025 x64 limpio con Escritorio, Internet y administrador de Windows; excluye controladores de dominio.

**Online20 no contiene todas las funciones actuales del esquema 52**, incluido el nuevo reemplazo global de inventario con datos. Actualizar el repositorio no reemplaza ese ZIP, no actualiza servidores instalados ni certifica otro instalador Windows. Para ver la interfaz más reciente sigue la demo de fuentes; si pruebas Online20, conserva sus instrucciones y checksum propios.

## Estado y carpetas · 2 de diciembre de 2026

La candidata de desarrollo actual tiene revisión técnica. La producción, el instalador y la aceptación final del usuario siguen según el **[plan numerado](docs/PLAN-PENDIENTES-NUMERADO.md)** y la [hoja de ruta maestra](docs/HOJA-DE-RUTA-MAESTRA.md). La evidencia distingue lo ensayado; publicar fuentes no significa adopción productiva. El descubrimiento automático SNMP/LLDP y la federación real de identidad pertenecen al alcance posterior.

**Tecnologías:** React/JavaScript, C#/ASP.NET Core/.NET 10, PostgreSQL 17, Npgsql directo y migraciones SQL. Usa las herramientas y locks fijados en el repositorio.

| Carpeta | Contenido |
|---|---|
| `development/frontend/` | Interfaz, perfiles interactivos y pruebas frontend |
| `development/server/` | Servidor, dominio, migraciones SQL y pruebas |
| `development/hardware/` | Catálogo de equipos y referencias de modelos |
| `development/examples/demo50-trilingual03/` | Inventario de 50 clientes y su visor |
| `tools/` | Demo, compilación, validación y operadores Windows |
| `docs/` | Guías ilustradas, contratos, decisiones y planificación |
| `reference/` | Referencia offline adoptada que usa la compilación |

Se excluyen bases privadas, credenciales, certificados, claves MFA y logs de compilación. Se aplican los [avisos de terceros](THIRD-PARTY-NOTICES.md); la visibilidad del repositorio no concede una licencia nueva de RackClick ni de fotografías de fabricantes.
