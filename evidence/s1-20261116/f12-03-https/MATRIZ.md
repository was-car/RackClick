# Matriz de cumplimiento · F-12.03

| Criterio | Evidencia nueva | Límites |
|---|---|---|
| Candidata final exacta | DLL768, frontendf46d, SQL48; runtime y navegador verifican los pines del conjunto05. INTEGRIDAD.json contrasta las fuentes y la candidata44. | No se construyó otro instalador ni se trasladó el resultado de otra DLL. |
| Proveedor Windows productivo | Configuración normal activada, diagnóstico de confianza fija, SID real de la cuenta estándar observado en app/runtime y cadenaSCM. Enrolamientos reales usan el almacénDPAPI nuevo. | La observación elevada de rutas complementa los metadatos limitados del usuario estándar. No es una prueba de todos los tokens o de elevación adversarial. |
| HTTPS real y navegador | Cadena con raíz propia, leafSHA/nombrelocalhost, Kestrel, Edge/CDP securityState=secure, protocoloTLS e isSecureContext. | CA pública temporal en MachineRoot de E. Revocación offline; no es validación de una CA pública ni adopción. |
| Secure y autoridad | Desafío Secure/HttpOnly/Strict en /api/v1/auth/mfa, sin sesión/API; sesión Secure/HttpOnly/Strict en / sólo tras factor. | Los55 casos de la matriz de45 (52 con peticionesHTTP y3 auxiliares) se reutilizan por hash; no se ejecutaron de nuevo como pruebasWindows. |
| Regresión afectada tras MFA | 3 recorridos/16 bloques: login y siguienteverify, reautenticación de alta/preferencias, códigos de recuperación y factor nuevo. Los3JSONoriginales PASS se releyeron bajoSTD y sus hashes coinciden. | No son16FactsxUnit ni aceptación manual deWascar. Logout y pausaCDP provocan la pérdida de sesión/respuesta incierta. |
| Retirada y conservación | CA propia ausente en lectura fresca;17 raíces anteriores presentes,0 missing; ambos servicios propios detenidos/manuales,0 tareas propias;4 servicios previos conservan estados/modos. D sin acceso. | Arnés exit1 e hijo statusfailed por snapshots globales distintos.18 raícesMachineRoot después: una adicional con SubjectMicrosoft, causa no medida. También CurrentUserRootsRestoredfalse, causa no inferida. No se borra la raíz ajena ni se fabrica un recibo verde. |

La revisión del criterio técnico es distinta de declarar éxito global del arnés o de restaurar todos los almacenes de Windows. Las observaciones se conservan en RESULTADOS.md y RECONCILIACION-RAICES.json. No se acredita F12.04/.05 ni se habilita QA.
