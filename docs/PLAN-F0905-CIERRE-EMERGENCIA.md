# Paso 33 · cierre técnico de la recuperación local de emergencia

12.11.2026 · F-09.05. Ejecución autorizada por Wascar; base aislada `25c6226e0c82696e496e483e506035cd7cade4fa`. D y las instalaciones existentes se conservan. Sin commits, publicación, instalación ni operaciones sobre VM en esta tanda.

**Objetivo:** contrastar el criterio congelado de F-09: el administrador recupera acceso mediante enrolamiento nuevo tras pérdida total simulada del material de claves; inventario conservado, sesiones antiguas revocadas y ninguna ruta remota permite omitir el segundo factor.

**Contrato:** `PLAN-CIERRE-RACKCLICK.json`, F-09 y F-09.05; decisiones de custodia y gracia45/exención global confirmadas; `D2-CONDICIONES-TECNICAS-F03-02.md`, §2.2/§4. No redefine pesos ni amplía silenciosamente el alcance.

**Método:** reutilizar F-09.01–.04, los resultados378/378 y40/40, y el ensayo nativo de E antes de implementar. Revisar fuentes y evidencias de forma proporcional. Sólo corregir producto si aparece un defecto reproducible; una comprobación de integridad no se presenta como ejecución funcional nueva.

## Investigación y decisión

Se reutilizan los contratos y fuentes oficiales ya registrados en los planes F0901–F0904 y `evidence/s1-20261111/f09-04-ensayo-perdida/INVESTIGACION-NATIVA.md`: autoridad Windows, DPAPI, SCM, mantenimiento exclusivo y transacciones PostgreSQL. No cambia la plataforma, el protocolo, las bibliotecas o sus versiones. No procede otra búsqueda ni incorporar un proveedor externo para cerrar una revisión de implementación existente.

## Tareas

- [x] **1. Fijar alcance e invariancia.** Comparar fuentes/test pertinentes con la copia sellada de F0904, registrar los deltas posteriores de `Program.cs`/autenticación y distinguir el binario nativo histórico del publicado20. Salida: `REUTILIZACION.json`; ningún nuevo hash se atribuye al ensayo antiguo.
- [x] **2. Contrastar evidencia y criterio.** Releer los recibos sanitizados originales, sus hashes, las cinco CLI, fases SCM/HTTPS y cierre del laboratorio. Registrar por separado cualquier resultado padre idéntico, metadatos de contenido, testigo y wrappers. Salidas: `EVIDENCIA-CONTRASTADA.json`, `MATRIZ-CIERRE.md`, `RESULTADOS.md` y `PASO-033-CIERRE-EMERGENCIA-MFA.md`.
- [x] **3. Revisión distinta.** Un revisor ajeno a la conciliación verifica el criterio, la atribución, los límites y cualquier crédito propuesto; sólo lectura de producto y evidencia. Salida: `review/DICTAMEN.md`. No repetir pérdida ni acceder a D/E para obtener otro positivo.
- [x] **4. Conciliar y verificar.** Sólo tras dictamen favorable actualizar F-09.05 con su peso existente de1/2; conciliar explícitamente hitos técnicos y conservar integración/aceptación operativa pendientes. Regenerar registro numerado, progreso y hoja de ruta; comprobar estructura congelada,180casosQA/resultados previos y ausencia de cambios de producto. Actualizar continuidad y CHANGELOG.

## Focos de revisión

- No confundir autoridad del cliente HTTP Administrador con mantenimiento local SYSTEM; el positivo de mantenimiento Administrador sin SYSTEM no está acreditado.
- No presentar hashes de simples `{exitCode:0}` como recibos únicos ni como autenticación de cada fase: el contenido, wrapper y origen aportan el vínculo observado.
- No presentar los378/40casos históricos como ejecuciones sobre la DLL768df… actual; comprobar invariancia del componente y registrar el delta de host.
- Conservar el límite de metadatos fiables: pérdida de todas las claves del anillo ensayado, no desaparición de todo el catálogo o namespace nuevo.
- No transformar una revisión técnica en custodia externa efectiva, Restore48 habilitado, ensayo de segunda pérdida, recuperación de D o adopción productiva.

## Regla de cierre

El resultado puede cerrar el checkpoint técnico de revisión aunque la instalación/entrega operativa y aceptación sigan pendientes, igual que F-08.05. Los hitos se concilian individualmente y no conceden puntos adicionales. Si una prueba necesaria para el criterio no está respaldada, se registra pendiente y se continúa con trabajo útil sin inventar evidencia.
