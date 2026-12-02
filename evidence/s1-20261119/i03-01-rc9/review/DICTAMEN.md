# Revisión independiente · Paso 58 / I-03.01

19.11.2026. Revisor: `/root/i0301_rc9_network_review_20261119`, perfil de red detectado en `.codex/agents/network.toml`. Encargo independiente del coordinador, limitado a la definición y contraste de la RC9 adoptada. Escritura propia únicamente en este directorio `review/`.

**Dictamen: sí, se puede acreditar únicamente el paso 58.** `checkpointI0301CanClose: true`. La enumeración corresponde a las constantes y funciones de ambas referencias adoptadas, con los límites indicados. No hay hallazgos bloqueantes ni de gravedad alta/media dentro de este encargo. Los pasos 59–63 y la aceptación final permanecen pendientes; este dictamen no cambia sus estados ni pesos.

## Evidencia ejecutada

En PowerShell de Windows se usó el Node existente `C:/RackClick_SVR/.local/node-v24.21.0-win-x64/node.exe`, versión `v24.21.0`, sin instalar dependencias:

```powershell
& 'C:\RackClick_SVR\.local\node-v24.21.0-win-x64\node.exe' 'C:\RackClick_SVR\evidence\s1-20261119\i03-01-rc9\review\review-check.mjs'
& 'C:\RackClick_SVR\evidence\s1-20261119\i03-01-rc9\review\verify-archive.ps1'
```

Resultado final: **26 grupos de control PASS, 0 FAIL**, más **2/2 miembros del ZIP** con hash exacto y entrada coincidente en `SHA256SUMS-PACKAGE.txt`. El archivo ZIP coincide con `2c9fbe0ed44a10381a7c5d05eb0f665660acae0e561730e807b570e8b4893443`. Los miembros HTML y JSX coinciden respectivamente con `63a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96` y `dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad`.

La sonda del coordinador se volvió a ejecutar con las entradas pinadas. Todos sus campos generados coinciden exactamente con la matriz revisada. Sus metadatos adicionales se verifican por separado. Se reprodujeron 10 tipos, 33 presets, 7 categorías, 84 definiciones y 452 puertos; 36 combinaciones normalizadas de tipo/cara/rol, 1356 evaluaciones de cara, 144 parejas dirigidas del predicado, 88 resultados true y 160 filas de elegibilidad PoE. Son evaluaciones de funciones puras, no clics ni conexiones persistidas.

Los controles propios, con extracción independiente tras lectura directa, incluyen nueve grupos por cada JSX/HTML: fixture fijo de las 33 definiciones; tipos/estados; prioridad de cara explícita; cara automática; inicialización de power y ausencia de bocas añadidas; `gn` repetido con IDs distintos; layout guardado; pares de alimentación/cruces de datos; elegibilidad PoE y exclusión de watts AC. Cuatro negativos adicionales rechazan JSX alterado, HTML alterado, miembros intercambiados y ausencia de un miembro. Los hashes de las entradas leídas permanecen iguales al finalizar.

Los dos primeros arranques del auxiliar propio del revisor se detuvieron por supuestos de su implementación: comparación del objeto generado con metadatos extra y espacio supuesto junto a `IR_WORDS`. Se corrigieron sólo en `review-check.mjs`; la ejecución final completa es la registrada. No se atribuyen esos fallos auxiliares al producto.

Archivos reproducibles: [auxiliar propio](review-check.mjs), [verificación final](VERIFICACION-CIERRE.json), [reproducción completa](REPRODUCCION-REFERENCIA.json), [negativos](NEGATIVOS-PIN.json), [control del ZIP](verify-archive.ps1), [resultado de miembros](ZIP-MIEMBROS.json).

## Hallazgos y límites

| Gravedad | Resultado y consecuencia |
|---|---|
| Informativa | PDU/UPS se cuentan después de las sobrescrituras finales: 9 power (1 inlet/8 outlet) y 5 power (1/4). Los ocho presets añadidos después no declaran power. La matriz reproduce la creación normal con `irTemplatePorts`; no completa hardware por intuición. El helper separado `irPowerDemo` sí añade alimentación a datos sintéticos de demostración. |
| Informativa | `irPortFace` da prioridad a front/rear explícitos, también para power. La heurística automática de texto no certifica una cara de fabricante ni crea un segundo extremo o continuidad interna. `irPowerPorts` inicializa power existente en rear; un layout guardado conserva la cara/rol explícitos y genera IDs nuevos. |
| Informativa | `irPowerPairAllowed` permite las 81 parejas entre tipos distintos de power. Ese true sólo describe su predicado: no certifica compatibilidad USB/SFP/RJ45/consola, transceptores, rutas físicas ni circuitos. Inlet/inlet y outlet/outlet se rechazan; unspecified no impone dirección. |
| Informativa | `gn` reinicia por definición. `definitionIndex` identifica una posición de plantilla, no un UUID persistido. El índice, tipo o número impreso no deben sustituir la pertenencia e identidad del extremo. |
| Informativa | Los cuatro estados no apagan por sí solos `irPoeEnabled`; power queda excluido. Este control no resuelve presupuesto numérico, topología PoE/AC ni persistencia. |
| Límite de alcance | Los 23 tipos estáticos actuales del servidor incluyen 13 posteriores a RC9. Se consultaron para comprobar la separación de alcance; no se ejecutaron reglas del servidor ni se acredita el paso 59. Las comprobaciones de pertenencia, cliente, ocupación y estados se localizaron en otras rutas de referencia, sin afirmar aquí su regresión exhaustiva. |

## Archivos y símbolos consultados

- Instrucciones: `C:/RackClick_SVR/AGENTS.md`, `docs/BRIEFING-MAESTRO.md`, `docs/EQUIPO-Y-SKILLS.md`, `.codex/agents/network.toml`; estado Git concurrente de ROOT y R antes de escribir. No se modificó ese trabajo.
- Primaria: `reference/RackClick-v0.9.0-rc9-Adoptada-2026-09-28.zip` y su manifiesto; extraídos privados `C:/RackClick_SVR/.local/i0301-20261119/adopted-source.jsx` y `adopted.html`.
- Símbolos de referencia: `PT`, `PS`, `PRESETS`, `CATS`, `mkP`, `irTemplatePorts`, `irTemplateLayout`, `irPortFace`, `irPowerPorts`, `irPowerPairAllowed`, `irPoeEnabled`, `irPoeStats`, `IRFaceEditor`, `irPowerDemo`, `addP`; lectura acotada de `irAssertTopology`, `rc8Endpoint`, `rc8ReconnectProject` y `allowNewPairs` para distinguir pertenencia/validación de la enumeración.
- Rangos principales JSX: 42–47, 143–162, 325–342, 399–471, 648–654, 2008–2018, 2586–2593, 2735–2751. HTML de funciones/constantes puras: 489–504, 1257–1267, 1301–1307, 2000–2067, 2259–2272. Los rangos exactos de la sonda están en `EJECUCION-REFERENCIA.json`.
- En R (`C:/RackClick_SVR/.local/github-installable-20261112/worktree`): `docs/PASO-058-MATRIZ-RC9-CONECTORES.md`, `docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json`; contexto estático `development/server/src/RackClick.Domain/InventoryRules.cs` (`PortTypes`, `Family`, `Status`, `Face`, `PowerRole`, `RequireConnectorPair`, `RequirePowerPair`).
- Evidencia del coordinador en ROOT: `enumerar-rc9.mjs`, `EJECUCION-REFERENCIA.json`, `CONTEXTO-SERVIDOR.json`, `FUENTES-CONTEXTO.json`, `INVESTIGACION-Y-ALCANCE.md`. La evidencia histórica 54-C/63–68 se consideró sólo según ese contexto: no se reejecutó ni se adoptó como prueba nueva propia.

Matriz funcional revisada: SHA256 `42056bfbf5827469019386b0db126c58bd8377cf43429efac12fc71a12eaf0c6`. Su estado inicial es `reference_enumerated_pending_independent_review`; un cambio posterior de ese metadato y del texto de alcance requiere identificar el pin final en una adenda, sin atribuir cambios funcionales a esa actualización documental.

## No ejecutado y continuación

0 builds, instalaciones, PostgreSQL, HTTP, navegadores, clics GUI, acceso D/VM, commits o push. No se ensayaron autenticación, autorización del servidor, concurrencia, persistencia, presupuesto PoE completo ni instalación/QA manual. No se alteraron fuentes, ledger, documentos del coordinador ni producto.

El coordinador puede conciliar **sólo 58/I-03.01** tras este dictamen. Continúan pendientes 59 (soporte/rechazo/límites del servidor), 60 (conservación/gn/roles), 61 (presupuesto PoE), 62 (frontal/trasera integrado) y 63 (cierre I03). Esta revisión no calcula porcentaje global ni aumenta pesos; la contabilidad corresponde al coordinador y la adopción a Wascar.

## Adenda de cierre documental

Se ejecutó `review-close.mjs` después de la conciliación del coordinador, sin repetir funciones de referencia. Resultado: PASS para ROOT y R. Todos los campos funcionales y metadatos originales de la matriz se conservan; únicamente su `status` pasa a `reference_enumerated_independently_reviewed`. Pin final común de matriz: `fb3441fa81ddb1114596f04411c771f52b64e49f93677a5c1ed4e6c0897e8ba2`. El documento final, con aclaración de creación normal/demo/layout y estado formal, tiene SHA256 `79facedc043ba588824b89b43e8f337a834245230e2343495ef3727004a584b3` en ambos árboles. Los insumos de referencia y la sonda conservan sus hashes previos.

Se compararon directamente ambos ledgers con sus snapshots anteriores: sólo cambia el estado del checkpoint I-03.01 de pending a done; se añaden sus evidencias y una entrada de auditoría. Se conservan criterios, pesos y todos los hitos de resultado. Los otros checkpoints I03 siguen pending. Las notas de contexto I03 cambian para explicar el alcance. Estado final: 81 done / 199 pending; el crédito fijo es 5/12. La contabilidad del coordinador queda en 1517/42 = 36,12/100 de cierre del trabajo restante, sin porcentaje global nuevo ni cierre del resultado I03.

La comprobación inicial de este auxiliar de metadatos no contemplaba la nueva entrada de `checkpoint_updates`; tras leerla se verificó como apéndice único, conservando todas las anteriores. El resultado final y los pins están en [ADENDA-METADATOS.json](ADENDA-METADATOS.json). Se consultó `VERIFICACION-FINAL.json` del coordinador; esta adenda no repite su comprobación de miles de archivos ni los generadores. Se mantiene **checkpointI0301CanClose: true, sólo paso 58**.
