# Revisión de excepción documental I04/I05 · 02.12.2026

El coordinador solicita conservar referencias del ledger sin cambiar sus criterios, pesos o manifiestos para silenciar la validación. Este revisor leyó únicamente los tres archivos propuestos, sin abrir credenciales ni metadatos de una instancia real.

| Archivo leído | SHA256 |
|---|---|
|`docs/QA-I04-LOCAL.json`|`4d2e144e14a630f81a4ed810c4c90ea0cdd15e75cee4611f20cd3ed8908f1fa9`|
|`GUIA-QA-I04.html`|`5a3b516b216c0bb8cba1e9951c9c8eff902efb380aff51c5682d32fc75d5ea8b`|
|`GUIA-QA-I05.html`|`d683cb48256de9884625243b5ae7818e549b045f427ba92f084d598e49543ea4`|

**Dictamen de confidencialidad: no se encontró contenido sensible que obligue a redactar estos tres archivos.** El JSON es un guion estático de ocho casos, con resultados esperados y límites, no resultados personales de Wascar. Incluye nombres sintéticos de roles (`move-*`), una ruta genérica de proyecto y un puerto literal `PUERTO`; no contraseña, token, cadena de conexión, SID ni dirección de una instancia real. El nombre del archivo privado de acceso se menciona como instrucción, sin incluir su contenido.

Ambos HTML son guías estáticas sin script, formularios, estado de navegador o resultados incrustados. Las menciones de credenciales explican que sólo se leen localmente. Los ejemplos de nombres, etiquetas y `<img>` son datos sintéticos de ensayo escapados; no son información de clientes reales.

Es razonable una **excepción explícita limitada a esos tres archivos byte a byte**, identificándolos como catálogo/documentación histórica del laboratorio49 y no como instrucciones de primeros pasos actuales. Sus cabeceras sobre disponibilidad/reapertura corresponden al laboratorio conservado de entonces; no certifican que el clon público incluya ese laboratorio, candidata, cuentas o accesos.

Observación documental: `GUIA-QA-I05.html` enlaza `docs/QA-I05-LOCAL.json`, que el coordinador mantiene fuera de esta excepción. El revisor no abrió ni aprobó ese archivo excluido. Debe registrarse la dependencia no incluida; no afirmar que todos los enlaces históricos se resolvieron ni publicar otros `*-LOCAL.json` por inferencia. Las guías actuales de entrada son PRIMEROS/FIRST/ERSTE para fuentes51.

No se modificaron los archivos leídos, el ledger, resultados de usuario, producto, D o VM. Esta revisión no ejecutó la QA49/I04/I05 ni crea crédito de producto.

## Adenda · dependencia I05 incluida explícitamente

El coordinador amplía después la selección a cuatro archivos para resolver la dependencia del ledger. Se ha leído también `docs/QA-I05-LOCAL.json`, SHA256 `f5d7fc724eb46e0f4af5bf349362d32cab9cb7d462a6dacdcfd2ce8a49569a7e`: catálogo estático de cinco casos, sin resultados personales, secretos ni configuración de una instancia real. Nombra cuentas sintéticas, `ACCESO-PRIVADO.txt` y recorridos del laboratorio49 conservado; no incorpora el contenido del acceso privado.

Se acepta esa cuarta excepción documental byte a byte, con la misma clasificación histórica. Queda superada únicamente la observación anterior de que esa dependencia estaba excluida. No se amplía por inferencia a otros `*-LOCAL.json`, ni se afirma que exista el laboratorio local histórico en un clon nuevo. `PUBLICATION-TRANSFORMS.json` enumera las cuatro excepciones y mantiene excluidos los catálogos privados A02/I06/I07.
