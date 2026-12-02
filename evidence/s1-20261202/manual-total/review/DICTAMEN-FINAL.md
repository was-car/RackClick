# Dictamen independiente · referencia documental del manual02

02.12.2026 · Revisor `/root/p05_global_review`; autores de fichas/extractores/renderer distintos. Directorio revisado: `C:/RackClick_SVR/.local/github-update-20261202/repository`.

## Resultado y alcance

**Favorable a integrar las correcciones documentales revisadas y completar la entrega del manual02.** Los hallazgos de las primeras rondas quedaron corregidos por sus autores y contrastados por el revisor. La integridad de enlaces/hash se comprobó para todo el universo extraído; la revisión semántica profundizó en permisos, MFA, efectos destructivos, datos por UUID, montajes, importación/exportación, estados inciertos, formularios Windows y variantes críticas de callbacks.

No es una afirmación de100% de funciones ejecutadas, de ausencia universal de defectos o de adopción por Wascar. El gate conserva `independentReviewAccepted=false` y `totalCoverageClaimed=false`; el registro de este dictamen es independiente de esos indicadores y de la QA. Las pruebas finales de navegador/ZIP y el escaneo de publicación corresponden al coordinador antes de publicar, no se dan por ejecutados por este revisor.

## Evidencia propia ejecutada

- `tools/docs/extract_windows_manual.py --check`: PASS,35campos,44acciones,27estados,9CLI,15suboperaciones,31pins y37códigos Online. Recalculo propio31/31 huellas.
- Repetición de los dos negativos propios de Windows: nuevos botón/campo obligatorio ahora rechazados por la causa correcta; originales en disco intactos. `--selftest`: los ocho negativos del autor ejecutados por el revisor pasan, sólo con lectura alterada en memoria.
- Cruce de referencias administrativas, compartidas e inventario con AST: todos los sitios declarados existen, sin inventar campos visibles para proyecciones auxiliares. Los hashes de módulos de los sitios contrastados coinciden.
- Diez focos semánticos propios de inventario pasan sobre la corrección final. El fallo previo de la aserción de negación CSV fue del fixture del revisor y queda explicado en `inventory-r2.md`.
- `C:/Python312/python.exe -X utf8 -B tools/docs/build_total_reference.py --check --require-bound`: exit0, `valid=true`, sin diferencias.87fichas de la aplicación,255campos,406acciones,248estados;1082sitios AST de222fuentes,1059ligados y23clasificados;0sitios/variantes pendientes según los conjuntos explícitos.
- Gate dinámico final:42/42descriptores,54/54instancias,64/64llamadas de fábricas,19/19definiciones de operación. Los seis metadatos/constructores auxiliares conservan su explicación, no son seis campos nuevos.
- Dos negativos propios del builder final, sólo en memoria: ID de clasificación inventado rechazado con `unknown-classification`; exclusión sin explicación rechazada con `classification_reason_missing`. El segundo fue comunicado y corregido por el coordinador antes del check final.

Las sondas propias fueron Python/lecturas de fuente. **No ejecuté build, aplicación, React, servidor, DB, instaladores, servicios, VM ni operaciones de usuarios/seguridad.** No leí credenciales, factores, QR, sobres o cuentas reales. Los resultados Edge/archivoportable comunicados por el coordinador se mantienen como ejecuciones suyas y no se suman como propias.

## Hallazgos resueltos

- Windows: ampliaciones silenciosas del universo; visor privado histórico omitido; contratos de parámetros/CLI incompletos; errores Online sin explicación; New/Restore incorrectamente unidos en disponibilidad. `windows-r2.md` registra su cierre y los límites de Online20/48 frente a fuente51.
- Administración: agrupación local de importación confundida con listas del servidor/seguridad. `admin-r2.md` registra el cierre; el estado posterior `grant-list-rendering` distingue capacidad, alcance, objetivo e ID, sin añadir controles inexistentes o herencia AD.
- Compartidos: idioma de MfaDialog confundido con preferencia persistida; corregido según el callback real. Los feedbacks ahora están ligados con causas/acciones específicas. `shared-r2.md` registra el contraste.
- Inventario: acciones opuestas o de lectura/visibilidad mal clasificadas por palabras de handlers; alcance individual frente a vaciado total; nombres opcionales tratados como obligatorios; condición de reemplazo ajena al CSV. `inventory-r2.md` registra las correcciones y focos.
- HTML: los nuevos errores Windows y las variantes de disponibilidad se habían omitido del renderer; ya se exponen. El enlace de fuentes pasó de `main` mutable al commit de la referencia. Los textos se crean mediante nodos/textContent y el JSON incrustado conserva escape/CSP.

No se eliminó un rechazo de seguridad ni se modificó producto para satisfacer una prueba de documentación. No se infiere que la presencia de código fuente convierta Online20/esquema48 en la instalación actual51. Las interfaces internas de mantenimiento siguen rotuladas y no habilitan custodia/MFA o recetas productivas por aparecer en el manual.

## Huellas contrastadas al check final

| Archivo | SHA256 |
|---|---|
| `docs/manual/reference/index.html` | `9c32e76269e06722a907d0a0e4b29994280a74cf03f73ba33ccde35f97568104` |
| `docs/manual/reference/COVERAGE-TOTAL.json` | `f27fa64e22a0e2bc3955b3fafefa5f3db932c537f962a1c75529a92982dc49c6` |
| `docs/manual/reference/surface.json` | `eef8bdd55317b154e620e643bcaee881cd2ea56d4338cd38cd13530002c0d38a` |
| `docs/manual/reference/admin-contracts.json` | `ac6262ebb99f34e76bee3c1e05a40b7ddfcb9a50e2b93a583bbdc30191ca80c4` |
| `docs/manual/reference/inventory-contracts.json` | `525ece6b456940b4618da2920e4881415f8b6d5f88c43da0866fc667ac028af0` |
| `docs/manual/reference/shared-contracts.json` | `d9837cd432d561136dbf039eac2e906aeeaa806847b0d90fdb3a4c1d15f9cf94` |
| `docs/manual/reference/windows-surface.json` | `68ae1f312ae47d29c9eb37d05805edb06ed8e9242a5aa6063628585c3c0e9893` |
| `tools/docs/extract_windows_manual.py` | `608e6e68147f19ca26830a22476072005edfeef4535976352b622dccc2ebf008` |
| `tools/docs/build_total_reference.py` | `8038d5a744b1cf6c1e623c5fdd7673547705c89313ff382f13c89fdd2f73d395` |
| `tools/docs/total_reference.js` | `8c3170fd22c494a1a6949d7eb83d1264d1b334268d12e9abca3a015df23a0604` |

Las rondas iniciales se conservan; no se reescriben como verdes ni se ocultan sus límites. D, las demás VM, fuentes del producto, datos reales, resultados de Wascar y ledger no cambiaron por esta revisión. No hay commit/push del revisor ni crédito/porcentaje nuevo. Si cambia un archivo fijado, el coordinador debe conciliar la huella y repetir los focos pertinentes antes de sellarlo.
