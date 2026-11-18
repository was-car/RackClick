# Dictamen independiente · F-12.05 / paso48

17.11.2026. Revisor `/root/f1205_release_review`, perfil release detectado, distinto del autor. **Favorable acotado: el conjunto cumple el criterio literal de F-12.05**, «Actualizar guiones/evidencias de candidata y obtener revisión independiente antes de habilitar MFA en QA». La revisión se limita al guion, conciliación y evidencia de la candidata fijada. No habilita QA, acredita instalación ni sustituye la aceptación de Wascar.

El guion final incorpora precondiciones, ubicación/campos/botones, esperados, parada y registro; distingue acceso, administración, reautenticación, recuperación, recarga/intención y teclado/idiomas. Mantiene gracia45, origen de plazos y exención únicamente con ambas capacidades globales `systemhaus.manage` y `security.manage`, sin reiniciar la gracia al desactivar. Las secciones QA183/184 añadidas describen expectativas futuras, sin atribuirse mediciones nuevas. Las 27 etiquetas contrastadas coinciden con las fuentes. Los casos181–186 siguen `planned` en ambos catálogos y catálogo/HTML coinciden por byte con sus copias anteriores.

## Controles propios realmente ejecutados

Python3.12.3 por stdin, `C:/Python312/python.exe -X utf8 -B -`: **15 grupos readonly PASS, exit0, cero fallos**, registrados en VERIFICACION.json. No son pruebas del producto.

- Cuatro recibos/dictámenes44–47, sus12 digests de referencia y50 miembros sellados verificados. En44/45 los sellos cubren sólo review (6/7); en46/47 la carpeta completa (16/21). No se amplía su alcance.
- Snapshots privados:644 fuentes raíz,656 del worktree y98 evidencias previas sin cambios. Los cuatro archivos catálogo/guía QA también se conservan.
- Descriptor/sumas,2021payloads por tamaño/SHA256, inventario exacto de2023archivos y ZIP2023entradas contrastados. Las76entradas del manifiesto y48SQL coinciden; los SQL también con el worktree. No se descomprimió/recomparó hoy cada miembro ZIP: su identidad se comprobó mediante SHA256/longitud/entradas, además de verificar todo el árbol de candidata.
- Disposición actual, política,7 vínculos de hashes,27 etiquetas y11enlaces locales verificados. Búsqueda acotada de4patrones de secretos sobre8documentos, sin coincidencias; no equivale a Gitleaks, historial o SAST.

Servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, frontend `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`, manifiesto `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`; ZIP `db77c564477b6ea70a5fdc4bac29836d93a4a8088af25a2cc17475749ffdd789`. El descriptor es CANDIDATE.json, sin bundle.json: sigue siendo conjunto interno, no instalador. Dependencias/licencias/versiones se reutilizan por identidad de44; no hay nuevas versiones ni determinación de redistribución externa.

## Archivos y símbolos consultados

Lectura semántica de plan48, guion final, disposición, PASO048, INVESTIGACION-Y-ALCANCE, RESULTADOS, REFERENCIAS y CONTRASTE; recibos/dictámenes/sellos44–47 y candidata original. Lectura dirigida de `mfaWords`, `mfaAccountWords`, `mfaAccountNotice`, `mfaRecoveryWords`; `MfaChallengeForm` (`beginEnrollment/submit/cancel` y render); `MfaAccountPanel` (`choose`/confirmación); `IRClientNavigation`, vista de seguridad y `logout` de ServerApp; selector/targetUserId de AdminUsers y botón de exportación de qa_guide. Se contrastaron además los casos181–186, el guion F11 de13entradas y la decisión de gracia45. VERIFICACION.json fija rutas, hashes, símbolos y profundidad de consulta; los documentos generales de continuidad se leyeron de forma contextual dirigida.

## Hallazgos y límites conservados

Sin hallazgos nuevos bloqueantes/altos/medios/bajos en este alcance. Permanecen las observaciones heredadas:

- **Media, entorno46:** tres recorridos/16bloques funcionales PASS, arnés exit1/hijo failed, flags de restauración global de raíces false. CA propia retirada y17raíces previas presentes según recibos históricos; una raíz adicional no atribuida. No se afirma su estado actual ni rollback global exacto.
- **Baja, reproducción47:** arneses archivados dependientes de su ubicación/toolchain privados originales. Los297hallazgos clasificados del escáner se conservan; no se declara scanner0 ni auditoría universal.
- **Baja, cosmética44:** el dictamen previo conserva secuencias CRCRLF en README, sin alterar los bytes fijados.

Los55casos45 (52HTTP+3auxiliares),3recorridos46 y pruebas47 son evidencia archivada reutilizada por identidad. **No ejecuté MFA/HTTP/PG/Node de producto/Edge, builds, proveedor Windows, TLS, instalación o rollback instalado.** Tampoco accedí a VM/D, servicios, certificados, cuentas, credenciales u observaciones personales. La conservación de ZIP20/Quality se reutiliza de44–47; no se atribuye como nueva prueba propia. Las3514comprobaciones del colector del autor son archivos/sellos/etiquetas/contabilidad, no3514tests; leí el colector, no lo ejecuté.

La futura QA exige cadena Windows integrada/ensayada para estos bytes, instalación identificada con HTTPS/custodia/cuentas/backups y disponibilidad/autorización conciliadas. Este dictamen permite al coordinador cerrar únicamente F12.05; los estados «revisión pendiente» leídos eran anteriores a esta acta. No acredita hitos, pesos, disponibilidad instalada ni adopción.

Sólo se crean DICTAMEN.md, VERIFICACION.json y SHA256SUMS en esta carpeta; producto, ledger y documentos ajenos sin edición por este revisor. HEAD `25c6226e0c82696e496e483e506035cd7cade4fa`, árbol previamente sucio respetado. **Peso0;2699/84=32,13/100 del cierre restante sin incremento**, sin porcentaje global nuevo. El coordinador conserva el cierre de registros y sus sellos.

