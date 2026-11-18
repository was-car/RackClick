# I-02.05 · Tanda1 · 18.11.2026

**Tanda1 revisada independientemente; paso56 incompleto.** Paso56 en progreso, crédito0. La dependencia55 sigue incompleta: esta tanda verifica componentes y regresión v1, sin cerrar las inversas v2 ni Rehacer.

## Ejecuciones nuevas

| Ejecución | Resultado | Qué acredita |
|---|---|---|
| Build Release del proyecto de calidad, SDK10.0.401 | 0 errores,0 advertencias | Nueva clase de pruebas compilada, no disponibilidad nueva |
| `CompensationEvidenceConcurrencyTests`, PG17.11 | 4/4 PASS,0 omitidas | Dos ramas commit/abort con bloqueo PG observado; dos claves independientes; rollback externo de auditoría/datos y preservación del control anterior |
| Selección HTTP v1 de `test_group_edit_evidence`, `test_group_growth_compensation`, `test_group_reduction_compensation` | 20/20 PASS,0 omitidas | Filas completas, evidencia corrupta/incompleta, cambios posteriores, UUID de puerto reutilizado, permisos/ámbitos/CSRF/revocación, reservas remotas, replay/reinicio y rollback/concurrencia, exclusivamente en los caminos v1 seleccionados |
| `test_group_compensation_gui.py` y escenario Edge | 1 escenario PASS,4 bloques,0 excepciones JS | Ampliación/reducción puras: alcance exacto, confirmación necesaria, cancelar/reabrir, respuesta200 perdida después de commit, recarga/replay original, segunda sesión y lector |
| Comprobación posterior del harness GUI | PASS | Nueve tablas de inventario exactamente restauradas y proyecto persistente tras reiniciar su propio servidor de laboratorio |

Los tres clusters nuevos (componente, HTTP, GUI) se detuvieron; el harness cerró sus servidores y su navegador aislado. D, VM, QA y cuentas/servicios de instalaciones existentes no se utilizaron. Las lecturas del observador se hicieron sobre el PID real de la segunda conexión, sin una transacción de observación prolongada. El rol de ejecución no es superusuario, propietario ni tiene CREATE en public; en las dos tablas de componente sólo tiene SELECT/INSERT. Los fixtures de datos iniciales usan el mecanismo de laboratorio existente.

El fallo externo de auditoría se fuerza con una colisión de clave23505; el rollback lo ejecuta el llamador y se comparan datos y ausencia de partes/manifiesto. No prueba un handler de inversa v2, todavía inexistente. La reutilización concurrente es de `evidenceId`, no un equipo/puerto del inventario. El caso HTTP v1 de UUID reutilizado se identifica separadamente. El404 del observador durante la producción sólo acredita invisibilidad entre transacciones READ COMMITTED; por sí solo no distingue el orden de publicación de partes y manifiesto dentro de la transacción productora.

## Procedencia y comandos

- Fuentes, fixture y DLL en [FUENTES.json](FUENTES.json); resultados/casos y hashes de logs/binlogs privados en [EJECUCIONES.json](EJECUCIONES.json). Todos los resultados de esta tabla se ejecutaron en esta tanda.
- Copia privada identificada del servidor de desarrollo55 y frontend congelado48,76 archivos, sin reconstruir una distribución ni modificar el paquete congelado. La DLL de desarrollo **346867a0b14e3aec243b3a788e13181e733beba9ebad918a281a9a2799de47f2** difiere de la DLL original de la candidata48. No afirmar identidad entre ambas.
- Build: `dotnet build development/server/tests/RackClick.Quality.Tests/RackClick.Quality.Tests.csproj -c Release --no-restore -bl:<privado>/build-{}.binlog`.
- Componente: cluster/base nuevos mediante `pg_support.Lab`; bootstrap48 y aplicación explícita de `database/components/compensation-evidence-v2.sql`, fuera del migrador. `dotnet test <proyecto> -c Release --no-build --no-restore --filter FullyQualifiedName~CompensationEvidenceConcurrencyTests --logger trx -bl:<privado>/test-{}.binlog`. Conexión de runtime sólo en variable privada del proceso.
- HTTP: `unittest.TestSuite` con la selección exacta de20métodos enumerada en EJECUCIONES, `DEFAULT_DLL` fijada a la copia privada y nuevo `Lab`. GUI: `test_group_compensation_gui.py --dll <copia> --frontend <copia> --output <privado nuevo>` con herramientas del lock. Los artefactos usados se comprobaron antes/después; entradas intactas.
- La preparación del runner privado corrigió un typo de sintaxis antes de ejecutarlo. No hubo un fallo de producto observado ni fase roja de un defecto; las cuatro pruebas nuevas son cobertura adicional de código existente. No se declara una mutación de sensibilidad que no se ejecutó.

## Evidencia anterior reutilizada

Las163pruebas unitarias y9PG del autor, más24controles independientes de55, se conservan y citan como previos: [resultados55](../i02-04-implementacion/RESULTADOS-BASES-01.md) y [dictamen55](../i02-04-implementacion/review/DICTAMEN.md). No se suman como ejecuciones de56. Los errores de preparación históricos siguen distinguidos de los rojos válidos. El dictamen nuevo debe indicar por separado cualquier reproducción del revisor.

## Disponibilidad y límites

[Manual y matriz de cobertura](../../../docs/I02-05-MANUAL-Y-COBERTURA.md) y [COBERTURA.json](COBERTURA.json). La GUI ensayada es española y v1; no acredita EN/DE, GUI v2, nuevo consentimiento ni Rehacer. No se cambia el catálogo QA ni se habilitan recorridos que no existen. Ninguna prueba de rechazo422 de una variante mixta equivale a ejecutarla como inversa.

Para cerrar56 falta completar55 (semántica/raíz12secciones/causalidad/autoridad/consentimiento/inversas33/8/Redo/transporte y migración), ejecutar sus guardas por familia e integrar/probar GUI/manual completo y revisión distinta del recorrido. No se presenta esta tanda como cobertura universal, instalación nativa, persistencia tras reiniciar Windows ni aceptación de Wascar.

Un archivo nuevo de tests; producción, migraciones registradas, dependencias, paquetes y fuentes anteriores intactos. Sin commits/push/publicación. Índice del cierre restante **1447/42=34,45/100**, sin crédito nuevo;55 y56 quedan en progreso.

[Dictamen de la tanda](review/DICTAMEN.md). El punto56 sigue en progreso, sin crédito; la revisión no sustituye la integración de55.
