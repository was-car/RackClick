# Paso69 / I-05.04 · evidencia nueva · 01.12.2026

Resultado final: **PASS**, una prueba de integración compuesta, cinco checkpoints de navegador, cinco comandos/commits de inventario por GUI y un negativo HTTP422 `color_invalid`. Se ejecutó sobre Windows11, PostgreSQL17.11, Edge158.0.4370.45, .NET10 y schema49, con runtime distinto del propietario y sin DDL. Candidata completa de77archivos conservada por SHA; DLL `92b5a962…735d`, frontend `5294fd87…4c0e`. El detalle exacto y los77SHA están en `candidate49-manifest.json`.

Los dos archivos de test son nuevos y sus réplicas ROOT/R coinciden byte a byte; `source-hashes.json` fija sus SHA y `new-tests.patch` conserva el diff. Se reutilizó producto existente sin build, cambios de aplicación/SQL/dependencias, instalación, D ni VM. La investigación anterior a implementar está en `research.md`.

Comportamiento comprobado:

- Color explícito de puerto sobre cable, cable sobre paleta personal. Creación automática envía color nulo y materializa la paleta de categorías; creación manual envía `#60a5fa` y gana a esa paleta. Cambiar ambas paletas conserva los tres cables existentes.
- Dos labels y una nota con HTML, Unicode, apóstrofe/fórmula y salto de línea se guardan por GUI. UI y tooltips EN/DE/ES, recarga y una segunda cuenta con paletas propias vacías conservan el texto; no aparecen payloads activos ni se ejecuta el marcador. El snapshot completo y su revisión se comparan después de cada commit.
- Nueve tablas de inventario se comparan como filas exactas, aceptando únicamente los dos labels editados, los atributos declarados de un cable y las dos parejas nuevas. UUID, extremos ordenados, `createdAt` y propiedades de lo existente permanecen.
- Negativo422 por color inválido: inventario, revisión de cliente, operaciones y auditoría quedan idénticos. Después del reinicio del proceso ASP.NET, dos cuentas leen el proyecto exacto y el autor recupera los cuatro recibos de informes exactos. El laboratorio y todos los servidores quedan detenidos.

Informes realmente ejecutados: **un CSV de conexiones** (tres filas, columnas técnicas inglesas) y **tres HTML de cliente EN/DE/ES** (19filas cada uno). Se descargaron por controles GUI y se contrastaron bytes, longitud y SHA en Node y Python. El CSV conserva los datos y la protección reversible con apóstrofe; cada HTML se parseó en una pestaña Edge independiente, con encabezados traducidos, notas/labels/extremos exactos, cero elementos activos y cero peticiones remotas. `downloads/` conserva esos cuatro archivos y `result.json` sus recibos. No se afirma toda familia de informes×idiomas, PDF, SVG, XLS/Excel, calidad de impresión ni QA manual.

Ejecuciones reales, todas en laboratorios nuevos y sin reutilizar credenciales:

| Intento | Resultado | Tiempo | Hecho conservado |
| --- | --- | --- | --- |
| literal69-01 | FAIL del test | 27,078s | Comparación de nueva conexión omitía el campo existente `createdAt`; auto color observado correcto. Fuentes exactas y logs privados conservados. `attempt01.json` explica el límite. |
| literal69-02 | FAIL de navegación del test | 40,031s | Completó cinco commits y precedencia. Buscaba el selector de idioma en rack; el selector existe en inicio/clientes. `attempt02.json` conserva checkpoints y diagnóstico. |
| literal69-03 | PASS | 44,328s | Escenario válido conservado con fuentes exactas privadas; `attempt03.json`. No se cuenta como otra prueba funcional. |
| literal69-04 | **PASS final** | 54,250s | Mismas aserciones; sólo añadió scroll antes de capturas. `result.json` corresponde a las fuentes finales entregadas. |

Los resultados UTC pertenecen a30.11por la hora local de Berlín del01.12. Las salidas privadas están en `R/.local/i05-6671-20261201/literal69-01` hasta `literal69-04`; los logs, ficheros `*.private.*`, claves, contraseñas y valores de encabezados no se exportan aquí. El soporte común crea además perfiles Edge nuevos en `R/.local/browser-test`, sin leer perfiles/credenciales anteriores.

Comando del resultado final, ejecutado con cwd `C:/RackClick_SVR/.local/github-installable-20261112/worktree`:

```powershell
C:/Python312/python.exe -B development/server/tests/test_i05_cable_literal_gui.py --workspace C:/RackClick_SVR --candidate C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i05-6671-20261201/candidate49 --output C:/RackClick_SVR/.local/github-installable-20261112/worktree/.local/i05-6671-20261201/literal69-04
```

Para reproducir se debe elegir otro sufijo de salida nuevo; el arnés rechaza directorios ya existentes. No requiere instalar ni recompilar. No se ejecutó una suite global, ni se afirma revisión independiente o aceptación de Wascar desde este test; la coordinación integra su revisión y regresión pertinente por separado.

Límites adicionales: reinicio de ASP.NET, sin reinicio Windows; fixture genérica sintética, sin certificación física; proveedor MFA explícitamente desactivado sólo en laboratorio. Al inspeccionar capturas se observó el aviso MFA repetido en la candidata congelada: queda fuera del paso69 y no motivó cambios de producto. Las capturas finales se inspeccionaron visualmente y muestran los datos literales; no constituyen aprobación visual final.
