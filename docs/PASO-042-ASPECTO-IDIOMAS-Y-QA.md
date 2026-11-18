# Paso42 · aspecto RC9, idiomas y guía QA

16.11.2026 · F-11.04. **Cerrado técnicamente con revisión independiente favorable.**

Se conserva el diseño RC9 y se contrastan EN/DE/ES, anchos estrechos y teclado. Dos fallos concretos corregidos en ServerApp: cierre nativo de MFA por Escape repetido que dejaba acceso pendiente invisible, y retorno de foco de NameDialog tras separarse el ref. Sin cambios de CSS, traducciones, backend, SQL o dependencias.

La guía corrige etiquetas de181–183, añade184–186 planned y detalla las13entradas con ubicación y controles. Exportación/importación conserva observaciones en un perfil sintético nuevo; no se accedió a resultados de Wascar.

Regresión1389/1389Node,6PythonQA y1FactEdge/PG17.11 con6bloquesPASS. Proveedor DI/loopbackHTTP; no ensayo de servicio, DPAPI, TLS, VM o instalación. Capturas públicas sintéticas y geometría; no certificación WCAG global ni13navegadores completos.

[Catálogo exacto](QA-F11-REAUTENTICACION-EN-DE-ES.md) · [resultados y límites](../evidence/s1-20261116/f11-04-visual/RESULTADOS.md) · [plan](PLAN-F1104-VISUAL-IDIOMAS-Y-QA.md). D y paquetes20 conservados; frontend privado. Siguiente43/F-11.05, cierre conjunto.

Sólo F11.04 acredita1/2:31,13→**31,63/100 del cierre restante**. No porcentaje global nuevo. [Dictamen](../evidence/s1-20261116/f11-04-visual/review/DICTAMEN.md).
