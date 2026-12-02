# I-03.04 · Cobertura de presupuesto PoE

30.11.2026. **Foco del paso61 ejecutado y revisado tras la corrida60:8/8 pruebas existentes y matriz19/368/6 correctas.** Reproducción independiente8/8 y matriz idéntica, con oráculo racional propio; estado formal y contabilidad a cargo del coordinador. [Investigación y límites](../evidence/s1-20261130/i03-04-poe/INVESTIGACION-Y-ALCANCE.md) · [recibo nuevo](../evidence/s1-20261130/i03-04-poe/focus01/RESULTADO.json) · [matriz observada](../evidence/s1-20261130/i03-04-poe/focus01/MATRIZ-CASOS.json) · [dictamen independiente](../evidence/s1-20261130/i03-04-poe/review/DICTAMEN.md).

El foco reutiliza las ocho pruebas de `development/frontend/tests/poe-budget.test.mjs`. No modifica producto ni añade otro archivo de pruebas a frontend. La matriz sintética aislada cubre19 escenarios de presupuesto nulo/0/igualdad/exceso, watts heterogéneos/desconocidos, OFF/AC, legacy y límites numéricos;368 elegibilidades (160 originalesRC9/208 de13tipos añadidos),6 escalares inválidos aplicados a watts/presupuesto y99 filas de catálogo (33presets/452puertos por cada idioma). Todos pasaron en `focus01`; no son casosGUI/PG ni funciones nuevas. La ejecución nueva se registra separada de63–68 y58.

| Criterio | Cobertura reutilizable | Límite |
|---|---|---|
| Presupuesto nulo y cero | Pruebas2–3; resumen `budget === null` | Nulo es no documentado;0 es conocido |
| Igualdad y exceso | Pruebas3,6–8 | Comparación decimal exacta actual; RC9 suma Number binario |
| Watts heterogéneos/desconocidos | Pruebas2–4 |0 conocido; null/ausencia/inválidos desconocidos |
| OFF/AC excluidos | Pruebas1–2,5 | Agregación sin mutar ni borrar watts; persistencia a cargo de62/PG |
| ON disabled/faulty | Prueba2 y160 filas RC9 de58 | Estado de conectividad no acredita apagado |
| Legacy null/ausencia | Prueba1 | RJ45PoE sigue ON salvofalse; RJ45 requieretrue |
| No restricción de suministro nueva | Helper devuelve sólo datos/avisos; componente readonly | No valida capacidad eléctrica ni bloquea comandos |
| Rango de escritura | Lectura `Watts`, `Number`, tests PG existentes | No ejecutado PG/HTTP en61; agregador no sustituye validación |

La diferencia decimal es deliberada y anterior:0.1+0.2 produce0.30000000000000004 en `irPoeStats` RC9; `poeBudget` actual produce0.3 y no avisa exceso ante presupuesto0.3. Un exceso positivo representado sigue siendo exceso; no hay tolerancia arbitraria. Se suma exactamente lo que representa el Number recibido, sin recuperar precisión perdida al parsear JSON, y el total mostrado vuelve a Number. No se cambia RC9 por intuición.

El guion GUI existente ya contempla resumen inicialmente cerrado con avisos visibles, campos decimales cancelados sin escritura, ON por GUI, presupuesto por segunda sesión HTTP, igualdad14.5, actualización/recarga, lector y conservación Click-Click. Para62 se requiere ejecutar esa cobertura sobre la misma pareja de artefactos declarada por el coordinador; esta inspección no es prueba GUI nueva.

Ejecución del autor: Node24.21.0 existente en Windows11build26300. Ocho pruebas,0fallos/omisiones,95.2206ms del runnerNode (0.141s pared); matriz0.094s pared, salida0. Se conservó la advertencia `MODULE_TYPELESS_PACKAGE_JSON`: Node detectaESM en el `.ts`; no se cambió `package.json` para ocultarla. Conservaciónbefore/after exacta de14fuentes enROOT/R,8rutas de contexto por árbol (incluidas ausencias),dos miembrosRC9 ybinarioNode. [Pins iniciales](../evidence/s1-20261130/i03-04-poe/FUENTES-BEFORE.json) · [pins finales](../evidence/s1-20261130/i03-04-poe/FUENTES-AFTER.json).

No se ejecutaron navegador, PostgreSQL, HTTP, .NET/build, instalaciones oQAreal. Los negativos de escritura existentes (`watts90.1/-1`, presupuesto-1/1000000) se leyeron; no se atribuyen a61 como rechazosHTTP observados. El foco sí ejecutó los inválidos de agregación (nulo/ausencia/nofinito/negativo/cadena) y conservó unknown≠0. Los valores positivos fuera del rango fueron pruebas defensivas del agregado, no autorización para persistirlos.

Revisión final distinta:8/8PASS89.5924msNode ymatriz19/368/6/99 idéntica salvo hora;19 casos contrastados además con fracciones racionales propias y38pinsbefore/after exactos. Sin defectoP1/P2. El revisor conservó dos incidentes posprueba de su generador (regexUnicode yconsolaCP1252) y sólo reanalizó sus logs, sin repetirNode ni tocar producto. [Resultados propios](../evidence/s1-20261130/i03-04-poe/review/RESULTADO.json).

Progreso: esta evidencia no cambia por sí sola porcentaje global, puntos, pesos ni estado de61–63. Se conserva el criterio de `PROGRESO-GLOBAL.md`; la cifra de cierre restante será la vigente del coordinador, sin confundirla con porcentaje del producto o aceptación de Wascar. La conciliación formal y revisión global63 corresponden al coordinador; no se modifica ledger/continuidad/changelog.
