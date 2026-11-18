# Candidata interna F12 · esquema48 · autenticación01

16.11.2026. Conjunto fijado para las próximas pruebas de fundamento/MFA. **No es un instalador Windows ni una nueva Release.** No se ejecuta sobreD ni modifica instalaciones.

| Componente | Identidad / alcance |
| --- | --- |
| Aplicación | Perfil cerrado `schema48-authentication-01`, manifiesto `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`.76archivos de carga:58servidor/SQL y18frontend;79con metadatos. |
| Servidor | `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, sin recompilar.58archivos iguales a20, SQL001…048 iguales a fuentes y laboratorio Quality. |
| Frontend | `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`, el cierreF11.05.18archivos exactos; sóloapp.js difiere de20. |
| Dependencias | Runtime.NET10.0.12 y PostgreSQL17.11:1907archivos exactos del bundle20verificado. Se conservan avisos originales.NET/PG y dos licenciasNpgsql/Otp.NET. No paquetes/versiones nuevos. |
| Operadores |26archivos de`tools/windows` del árbol aislado final. El verificador admite sólo el nuevo par digest/perfil, junto a los históricos. Stage/runtime contrastados con esas copias. |
| Laboratorio |Quality77440399… y54archivos de soporte medidos en inventario aparte, cuatroDLLcompartidas/48SQL idénticos a candidata. El testhost usa`ConfigureTestServices` paraDI sintética; no se copia a`application/server`. |
| Producción |Mismo servidor, composición`MfaWindowsHostComposition`, configuración explícita`MfaKeyStore:Enabled/InstancesRoot/InstallationId` y lector del proceso. CustodiaD2 confirmada. No se introduce configuración, clave, factor, cuenta o identidad instalada en el conjunto. |

El [registro completo](F12-CANDIDATA-48-01.json) fija ZIP/descriptor/sumas, versiones y evidencia. El [inventario2021](../evidence/s1-20261116/f12-01-candidata/CONJUNTO.json) contiene ruta/tamaño/SHA256 de cada payload; los dos metadatos superiores dan2023entradas ZIP.

ZIP interno `RackClick-F12-48-01.zip`,101690686bytes, SHA256 **`db77c564477b6ea70a5fdc4bac29836d93a4a8088af25a2cc17475749ffdd789`**. Se conserva bajo`.local/f1201-20261116/`, fuera de Git. La segunda construcción da exactamente el mismo SHA; se coteja cada miembro. El descriptor tiene SHA`994c68dcc1c870e05893b3e5d9d19e8f7275657c9800e360750d6c2a52853d18`; sumas`67c435dda14db753e2b4670c30b10ac8b76d279ba2d5a5af4d3942d31edca228`.

## Uso y límites

Es una selección interna congelada para la matrizF12, con`CANDIDATE.json`, no`bundle.json`. **No pasar este ZIP aInstall-RackClickOfflineBundle, al instalador nativo ni al transportadorOnline20.** No se ha propagado una edición nueva de esa cadena, publicado, instalado o aceptado. Los cincoZIP20 y sus pins se conservan.

No se transporta`vc_redist.x64.exe`; tampoco DB/backup/cuentas/factores/configuración deD u otra instancia. La ausencia del ejecutable no sustituye el requisito operativoCRT para un futuro host limpio. Avisos presentes no declaran cerradas todas las obligaciones de redistribución.

F12.01 fija bytes/procedencia/proveedor. **F12.02** debe contrastar la matrizHTTP; **F12.03**, proveedor real conHTTPS/Secure/navegador; **F12.04**, rutas/autorización/datos hostiles/roles; **F12.05**, revisión y disposiciónQA. Stage y las pruebas sintéticas previas no aceptan esos resultados por similitud. No se reabreD2 ni se cambia gracia45/exención global.

El hito de integración en la cadenaWindowsobjetivo deF11 y las aceptaciones instaladas permanecen pendientes. QA181–186 siguenplanned; no se modifica la guía ni las observaciones deWascar. Raíz conserva su composición previa aData20: sólo recibe el perfil44 y sus cambios propios de generador/verificador, sin incorporar aquella edición ajena.
