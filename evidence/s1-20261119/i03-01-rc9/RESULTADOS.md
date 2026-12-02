# I-03.01 · Enumeración de la referencia RC9

19.11.2026. Definición contrastada y paso58 acreditado tras dictamen independiente favorable. D y todas las VM se conservan, sin acceso. No hay cambios de producto, SQL, dependencias o disponibilidad de QA.

## Resultado y procedencia

Se verificaron el ZIP adoptado, el acta, el manifiesto y los dos miembros conocidos: HTML distribuido y JSX integrado. El HTML raíz coincide con el miembro adoptado. Las copias de trabajo se extrajeron a `.local/i0301-20261119/`; el ZIP y HTML adoptados no se modificaron.

Ejecutadas sus constantes y funciones puras con Node24.21.0: las enumeraciones JSX/HTML coinciden exactamente. Se incluyen las modificaciones de PRESETS posteriores a su declaración inicial; no se usan sólo sus valores iniciales.

| Elemento de la referencia | Cantidad |
|---|---:|
| Tipos de puerto definidos | 10 |
| Presets / categorías | 33 / 7 |
| Definiciones de grupos / puertos declarados | 84 / 452 |
| Combinaciones normalizadas tipo-cara-rol | 36 |
| Evaluaciones de cara sobre puertos de preset | 1356 |
| Parejas dirigidas del predicado eléctrico | 144, de ellas88 permitidas |
| Observaciones de elegibilidad PoE | 160 |

Estos números describen dimensiones de la enumeración, no funciones nuevas, clics de navegador, casos PostgreSQL ni puntos adicionales de cierre.

Se conserva la semántica real: cara explícita prioritaria; automática según preset/tipo; roles sólo en power; auto/unspecified serializados por omisión; PDU9/UPS5 después de los overrides; sin añadir power a presets que no lo declaran; `gn` reiniciado por definición y no identidad inequívoca. El predicado permite parejas de datos sin certificar su compatibilidad física; otros controles del producto siguen siendo necesarios.

## Verificación nueva

- Ejecución positiva repetida: JSON normalizado idéntico, sin cambiar la referencia ni los datos de entrada.
- Dos negativos de integridad: JSX alterado y HTML alterado se rechazan por hash antes de enumerar, con salida no cero y stdout vacío. Son negativos del comprobador, no defectos nuevos del producto ni pruebas de conexiones reales.
- Preservación inicial:2716archivos previos ROOT y2147R coinciden, incluidos producto, pruebas anteriores, SQL, herramientas, guías y resultados catalogados de QA; builds y referencias adoptadas iguales. Se trata de metadatos/archivos del desarrollo, sin leer resultados personales del navegador ni acceder a D.
- El índice de código es sólo best-effort; se leyeron los archivos reales cuando faltaba cobertura. No se presupone que el grafo esté completo.

No se compila ni se ejecuta .NET, PostgreSQL, HTTP, Edge o un instalador. No hay escritura en D, otras VM, cuentas, servicios, certificados o bases. La evidencia54-C/63–68 se reutiliza como contexto acotado histórico; no se declara ejecutada otra vez ni equivalente a la futura matriz integrada.

## Archivos y reproducción

- [Informe humano](../../../docs/PASO-058-MATRIZ-RC9-CONECTORES.md).
- [Matriz completa](../../../docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json).
- [Rangos/pins de origen](EJECUCION-REFERENCIA.json), [repetición y negativos](VERIFICACION-REFERENCIA.json), [contexto del servidor](CONTEXTO-SERVIDOR.json), [preservación](CONSERVACION.json).
- [Comprobador de evidencia](enumerar-rc9.mjs): usa sólo módulos incorporados de Node. Obtén los dos miembros originales identificados en una carpeta privada nueva, conserva sus bytes y ejecuta:

```powershell
& 'C:\RackClick_SVR\.local\node-v24.21.0-win-x64\node.exe' `
  'evidence/s1-20261119/i03-01-rc9/enumerar-rc9.mjs' `
  '<copia privada de evidence/integrated-source.jsx>' `
  '<copia privada de RackClick-v0.9.0-rc9-Offline.html>'
```

La salida es la enumeración JSON; cualquier pin distinto detiene el comando. La ejecución no abre la aplicación HTML ni demuestra persistencia. Los logs de preparación/negativos permanecen privados; se entregan sólo hashes y resultados sanitizados.

## Qué se acredita y qué sigue pendiente

Sólo I-03.01 obtiene su peso fijo 5/12 tras revisión independiente. No se modifican los criterios o pesos ni se acredita I03 completo. Los pasos59–63 conservan política de soporte/rechazo/límites, grupos y cambios de rol, presupuesto PoE, GUI/persistencia en candidata y cierre final. Las13ampliaciones del servidor actual no se eliminan ni se atribuyen a RC9; el catálogo comercial506 no se altera.

Contabilidad acreditada:2999/84→1517/42, **35,70→36,12/100 del cierre restante**;81done/199pending/0in_progress. No se calcula un porcentaje global nuevo del producto. Sin commits, push o publicación. Los generadores y la preservación final se verifican por árbol en CONTABILIDAD.json y VERIFICACION-FINAL.json.

[Dictamen independiente](review/DICTAMEN.md).
