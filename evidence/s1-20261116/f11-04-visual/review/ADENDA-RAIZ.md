# Adenda independiente · delta42 para la raíz

16.11.2026. **Favorable únicamente para el candidato de sincronización acotado de ServerApp.** No certifica la GUI completa de la raíz ni su instalación.

La raíz conserva una composición anterior a Data20. Leí `root-merge.json`, `root-delta.diff` y los snapshots privados separados de raíz/worktree. No apliqué cambios allí. Comprobé por bytes que los cuatro segmentos modificados son exactamente los mismos que los revisados en el worktree, y que invertirlos restaura exactamente la raíz41. No se añade ni se retira la composición Data20 ajena al delta.

- Worktree antes42: `580a8a60b69ab69817329ac5fa1f3bd69079a63e9e95afe3860e61e69a75e55f`; revisado final: `05a1ff7bea7e054badb70abac8464bfe3c2f21feaebe729a1dbd95cbc3befacb`.
- Raíz antes42: `a6c15d20d3d8c00ec520ec9c47a5dea66c143018358d4de92b289c7fe8965136`; candidato limitado: `04d61d3b8b56915cea9222b32d4e5b72a585986785c77ec6bef1bd1ef05b7fb9`.

Ejecuté sobre el candidato raíz los mismos probes privados de callbacks/efecto, con setters/ref/documento simulados: **7/7 PASS**. Incluyen cancelación del desafío propio, cierres tardíos/duplicados, preservación de sesión completada, cierre del elemento de NameDialog capturado y retorno únicamente a abridor conectado. Los recibos `NATIVE-CLOSE-ROOT42.JSON`, `NAME-FOCUS-ROOT42.JSON` y `ROOT-DELTA-CHECK.json` fijan alcance y hashes.

No ejecuté React montado, Edge, backend, PostgreSQL, build, suite, instalación o VM sobre la raíz. El navegador principal y el frontend privado42 corresponden al worktree. Esta adenda es distinta del dictamen39–41 y no cambia sus evidencias, estados, pesos o adopción.
