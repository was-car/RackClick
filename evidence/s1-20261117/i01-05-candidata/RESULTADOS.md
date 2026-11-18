# Paso49 / I-01.05 · candidata coordinada y Deshacer grupos

17.11.2026. **I-01.05 completado técnicamente con revisión independiente favorable.** No se necesitó cambiar producto: la implementación existente pasó al ejecutarla sobre los bytes actuales.

## Resultado nuevo

| Ejecución | Resultado | Entorno |
|---|---|---|
| API |**20/20 PASS**,0fallos/errores/omisiones | DLL768… exacta, Kestrel HTTP Development y PostgreSQL17.11 nuevo, runtime del fixture separado del propietario. Cuatro casos de evidencia, siete de crecimiento y nueve de reducción. |
| GUI |**PASS**, un escenario/cuatro bloques,22,92s;0excepcionesJS | Edge157 real, mismo frontendf46d… y DLL. Crecimiento/reducción, UUID y casilla, cancelación, respuesta comprometida perdida, recarga/replay, segunda sesión y Lector. |
| Node |**54/54 PASS**,0omisiones | Siete módulos existentes del frontend fijado, sin build. |
| Persistencia |**PASS** | Nueve tablas exactamente restauradas, fechas/extremos incluidos; mismo proyecto después de reiniciar el proceso del servidor. No reinicio Windows. |
| Integridad |**PASS** |644fuentes raíz/656worktree,122archivos de evidencia previa, candidata y copias de aplicación,26operadores. Catálogo/guía QA intactos. |

[Matriz de criterio](MATRIZ.md), [identidad de candidata](CANDIDATA.json), [coordinación MFA/runtime/operadores](COORDINACION.json), [fuentes](FUENTES.json). Los resultados sanitizados identifican cada caso y sus hashes; logs, credenciales/fixtures y screenshots completos permanecen privados.

## Congelación y coordinación

Se utiliza el conjunto **F12-48-01** ya congelado y revisado, no la DLL5eb1…/frontend33cf… del ensayo de octubre. Manifiesto de aplicación `3ef5e4e923395fe0533bd0e40430ed78516984e453fdd3905e829988ad4b2e37`, servidor `768df75ea0db5afa349d4d8a4191856cd83b29a19b35ab4d1541b3b5f3f177bf`, frontend `f46d3b692a6c04a73753425ae29bf809090456992792bc39a2f0478d9181dff7`. SQL001–048 y79archivos de aplicación exactos; el conjunto completo tiene2021payloads.

Los26operadores coinciden con fuentes actuales. Se reutilizan los recibos44 del perfil cerrado, verificador/Stage/runtime y46 de cuenta estándar/cadenaSCM, proveedor Windows normal y KestrelTLS. Así se identifica una única selección de aplicación/dependencias/operadores ligada a MFA y al runtime de instalación. **No se afirma una nueva edición instalable o instalación New/Restore**: el conjunto es interno y sus hitos de instalación/aceptación más amplios permanecen separados.

Los nuevos escenarios API/GUI de grupos usan HTTP local y proveedorMFA explícitamente desactivado en ese laboratorio. Las pruebas MFA/HTTPS/Windows se reutilizan por igualdad exacta de aplicación y su configuración/entorno declarados, no se presentan como ejecutadas dentro del escenario de grupos ni se atribuyen a otra DLL por similitud. La revisión distinta debe valorar este alcance frente al criterio de coordinación.

Se conserva la observación de46: tres recorridos/16bloques funcionales PASS con arnés exit1/hijofailed y flags de restauración global de raícesfalse; CA propia retirada/17previas presentes según aquella evidencia y una raíz adicional de causa no medida. No se consulta ni altera su estado actual. El escáner297clasificado de47 no se renombra scanner0; su límite de reproducción privada permanece.

## Protección y alcance

D y todas las VM se conservaron sin acceso. No se tocaron bases/servicios/cuentas/archivos de instalaciones existentes. Los clústeres y procesos propios se detuvieron. Sin compilación, nueva dependencia, cambio de aplicación/SQL/GUI, instalador, commit, push o publicación. El worktree existente sigue enHEAD25c6226e… y respeta los cambios previos; la raíz tiene su propio HEAD7b4f3e8a… y composición que no se sustituye.

QA112–117 siguen `planned`; no se leen ni rellenan observaciones de Wascar. I01.06 aborda los guiones/disponibilidad sobre candidata real, e I01.07 el cierre completo y la aceptación correspondiente. No se acreditan aquí Redo, cambios mixtos u otros resultados del inventario.

## Preparación y reproducción

Comandos realmente usados desde la raíz, con Python3.12 y el toolchain local fijado:

```
C:/Python312/python.exe -X utf8 -B .local/i0105-20261117/run_checks.py api
C:/Python312/python.exe -X utf8 -B .local/i0105-20261117/run_checks.py gui
C:/Python312/python.exe -X utf8 -B .local/i0105-20261117/run_checks.py node
```

El wrapper apunta a una copia de aplicación idéntica dentro de `.local` del worktree: los runners históricos exigen ese ámbito de rutas. No se cambia su guarda ni se reconstruye la aplicación. Reproducir requiere esos artefactos privados identificados y sus herramientas, no un clon limpio sin dependencias. Los modos crean laboratorios nuevos, no operan sobre D.

Incidencias de preparación, conservadas y separadas de pruebas del producto:

- Primer wrapper con un espacio omitido en una comprensión Python:SyntaxError antes de iniciar ningún laboratorio; se conservó la copia y se validó su sintaxis antes de ejecutar. No cuenta como fase roja ni defecto del producto.
- El colector buscaba un nombre supuesto de archivo de grupos. Se ligó por símbolo al archivo real `InventoryImpact.cs` y pasó la colección/integridad. Ninguna modificación de producto.
- El wrapper privado nombró `schema48Observed` a una constante del esquema fijado. El informe público lo corrige a `applicationSchemaPinned=48`: no se inventa una consulta adicional de `schema_migration`. La carga SQL y arranque pertenecen al binario fijado, pero esa etiqueta no era una medición SQL extra.

La referencia errónea del coordinador a49/A01.01 en el cierre anterior queda corregida por esta adenda: el plan numerado vigente y Wascar seleccionan **49/I01.05**. No se reescribe el acta anterior ni se renumeran tareas.

## Contabilidad acreditada

Con el criterio revisado favorablemente, sólo I01.05 añade su peso ya fijado **5/14**: **2699/84 →2729/84 =32,13→32,49/100 del cierre restante**. No es un porcentaje global del producto. I01.06/.07, hitos y aceptación manual no se cierran por estos PASS.

[Revisión independiente](review/DICTAMEN.md). Sólo I01.05; I01.06/.07, QA disponible y aceptación del resultado siguen pendientes.
