# F-12.01 · candidata completa identificada y proveedor separado

16.11.2026 · **F12.01 completado con revisión independiente favorable.** D/VM/instalaciones/cuentas/servicios sin acceso. Sin commits, push o publicación.

## Resultado

Se fija el conjunto para las pruebasF12: aplicación79archivos, runtime.NET/PG1907, dos licencias adicionales,26operadores, cinco contratos/locks, un contrato de proveedor yREADME.2021payloads y dos metadatos superiores; ZIP2023entradas de101690686bytes. Dos construcciones idénticas y comparación de todos los miembros. [Registro](../../../docs/F12-CANDIDATA-48-01.json), [inventario](CONJUNTO.json), [proveedores](PROVEEDORES.json), [laboratorio](LABORATORIO.json).

Perfil nuevo `schema48-authentication-01`; manifiesto`3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`. Servidor768df75e… y58archivos servidor/SQL exactos de20. Frontendf46d3b69… exacto del paso43,18archivos/17recursos de20. CadenaSQL001…048 idéntica a fuentes y salidaQuality; cuatroDLLcompartidas también idénticas. No build.NET o frontend ni nuevas versiones/dependencias en44.

ZIP interno SHA`db77c564477b6ea70a5fdc4bac29836d93a4a8088af25a2cc17475749ffdd789`; descriptor994c68dc…/sumas67c435dd…, completos en el registro. No hayCRT, testhost enapplication, claves, factores, cuentas, DB/dump o configuración instalada. Los54archivos del host de pruebas se miden aparte; no se convierten en runtime productivo.

## Implementación y pruebas

Cambian sólo el registro de perfil en`tools/build_server_distribution.py` y un par digest/perfil en`tools/windows/Test-ServerDistribution.ps1`; se añaden definición y prueba focal. Reutilización de perfiles/listas/hosting y generador de producción existente; no otra arquitectura/piloto/ORM/GUI o versión. Investigación proporcional: patrón y fuentes oficiales/locks ya contrastados de20 y dictámenes39–43, en lugar de volver a descargar bibliotecas. La composición de proveedor real y las reglasD2/gracia45 no cambian.

- Rojo previo de perfil:1PASS/2FAIL (definición y registro ausentes). Después3/3PASS.
- Rojo nativo del nuevo manifiesto:1FAIL por`manifest_distribution_unsupported`; después se admite únicamente el par exacto nuevo. No permitir que un manifiesto alterado se autorice con su propio digest.
- Regresión pertinente final: **20/20Python+nativoWinPS5.1**,0omitidas. Candidata, pins, perfil cruzado, manifiesto/DLL/frontend alterados,SQL48ausente,apphostextra e histórico20. La segunda ejecución responde al ajuste del fixture para la composición de raíz; no se suman dos baterías20.
- Copias de operadores del conjunto: **artifacts_verified76**, **requirements_present**, **artifacts_staged76**, **staging_verified76**. Sólo versiones/integridad/copia a carpeta nueva; no se arrancaPostgreSQL o la aplicación, ni se crea servicio/cuenta/red.
- Raíz:3tests de perfil y verificador nativo76PASS. Preserva su soporte anterior sin introducirData20. No se afirmaGUIcompleta ni se mezcla con el paquete construido en el árbol aislado.
- ZIP reconstruido idéntico y2023miembros cotejados con el árbol. Componentes/archivos/recibos y logs rojos/verdes están identificados en [EJECUCIONES](EJECUCIONES.json) e [INTEGRIDAD](INTEGRIDAD.json).

## Reutilización sin doble cómputo

Se contrasta invariancia de120archivos de evidencia39–43, locks/versiones/SQL y cincoZIP20. Los **1395Node y cincoFacts/24bloques del cierre43** se reutilizan con el mismo servidor/frontend y fuentes; no son ejecucionesHTTP/HTTPS nuevas de44ni completan la matrizF12.02. El verificador de distribución cambia; los componentes de aplicación y del testhost previamente medidos se conservan. [Reutilización](REUTILIZACION.json).

El laboratorio usaDI sintética exclusivamente en`WebApplicationFactory.ConfigureTestServices`, con`MfaKeyStore__Enabled=false` en ese host. El mismo servidor productivo conserva composiciónWindows explícita y confianza de custodiaD2; el conjunto no lo activa en ninguna instalación. No se pide ni se abre material de servicio/D.

## Límites y siguiente paso

Este ZIP es **un conjunto interno de pruebas, no formatoOfflineBundle ni instaladorWindows**. No se ha regenerado el transportadorOnline ni se han propagado todos sus pins. Compatibilidad de instalación, arranque/reinicio/HTTPSreal/DPAPI/SIDde servicio y aceptación permanecen en sus tareas. No presentar staging, hashes o proveedor sintético como prueba de esos flujos.

La receta de selección es un script privado de coordinación, reutilizando lectores/validación de nombres del empaquetador20; las dos salidas se reconstruyen de los mismos archivos congelados. No se afirma reproducción desde clon limpio sin los artefactos referenciados. Hay un detalle cosmético conservado:READMEtieneCRCRLF por traducción de salto de línea deWindows, sigue legible; no se alteran bytes fijados para corregirlo. Derechos de redistribución no se cierran por conservar avisos.

Se cierra sóloF12.01 tras dictamen distinto favorable. F12es transversal/no ponderado: peso0, **2699/84=32,13/100 del cierre restante sin incremento**; no porcentaje global nuevo. F12.02siguein_progress, .03–.05pending; hitos completosF12/integraciónWindowsF11 y aceptaciones instaladas mantienen evaluación propia. Siguiente45/F12.02.
