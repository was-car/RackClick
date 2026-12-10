# Source verification · 11 December 2026

This publication updates the development sources to database schema 52. Windows Online20 continues to install schema 48. The [certificate dashboard note](HTTPS-CERTIFICATES-STATUS.md) describes the separate Windows laboratory. The [numbered roadmap](PLAN-PUBLICO-271.html) records the current scope.

| Check run on Windows | Result |
|---|---|
| Source build and Demo50 | The pinned .NET 10.0.401, Node 24.21.0 and PostgreSQL 17.11 produced 80 files including 52 migrations. The build checked 1,512 inputs. |
| Source demo HTTP and PostgreSQL | An isolated loopback run loaded 50 synthetic customers, 180 racks, 1,563 devices and 2,207 connections. An independent SQL read confirmed 50 customers. The runtime role had the expected data access to the document profile with no CREATE/TEMP or ownership. Both processes stopped. |
| Test suites | All 1,674 frontend tests and 26 launcher tests passed. The frontend build also executed its 37 focused checks. |
| Certificate and network controls | A second reviewer verified the 14 certificate client cases in this checkout, 11 Windows profile controls and the certificate-scope test. |
| Catalog and inventory | The published example and original inventory files retain their previous Git identities. |

The initial frontend test invocation needed the locked npm dependency and extracted RC9 reference. A long Windows PowerShell 5.1 staging path stopped one build. The next build detected a README being edited concurrently. The final run completed with stable inputs and a short local path. These runs cover the source demo with MFA disabled on loopback. Native Windows installer, service and TLS workflows require their own package checks. No new installer, VM data, PFX, private certificate material, credentials or release asset is included in this update.
