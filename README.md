# RackClick

**[English](README.md) · [Deutsch](README.de.md) · [Español](README.es.md)**

RackClick documents network infrastructure through an interactive view of racks, devices and physical connections. Select two ports with **Click–Click** to document a cable, then follow its endpoints through the customer's infrastructure.

The server brings the established offline interface to shared, permission-controlled data. The hierarchy is **Systemhaus → customers → sites → buildings → rooms → racks → devices → ports and connections**. Room outlets and end devices also belong to the inventory.

## Install on Windows Server

Download the **[Windows Online20 installer](https://github.com/was-car/RackClick/releases/tag/windows-online20-schema48-admin-data)** and its externalSHA256, then follow the **[complete EN/DE/ES guide](docs/INSTALACION20-PASO-A-PASO.md)**. Public download requires noGitHub account. Use a fresh Windows Server2025 x64 with Desktop Experience and Internet, not a domain controller. Dependencies download directly from official providers and are verified; compilation is not required.

Open **Administration → Data and inventory copies** to load50sample customers into empty inventory, download an all-customer inventory copy, or preview/restore thatJSON into another empty installation. Destination accounts, permissions andMFA remain unchanged. These files contain inventory only, excluding authentication, private/shared templates andWindows. CompleteRestore48 and automatic network48 changes remain disabled.

Edition20 adds the new administration panel; its clean native installation trial is pending. The [preserved edition19 trial](docs/PUBLICACION-ONLINE19-12-11-2026.md) verified service,HTTPS,50customers and reboot persistence inB; the early automatic checker failed and the manual verifier passed. That trial is not an edition20 installation claim. Test candidate, no final production acceptance.

## What is included

- Interactive front and rear views, physical mounting and shelves, port states, cabling and power/PoE documentation.
- A searchable hardware catalogue with **884 profile revisions for 877 distinct commercial models**, including the original 506-model selection, German provider routers and repeaters. A revision is not an additional physical model.
- Shared inventory, customer scopes, user and customer groups, capabilities, audit records and confirmed writes.
- Native MFA enrolment/login and user administration. The policy allows **45 days** before MFA becomes mandatory; global Systemhaus administrators are exempt.
- Application languages **English, German and Spanish**. This repository provides its overview and source-demo guide in those three languages; historical technical records retain their original language.

## Try the sources

> Current main sources are schema 49. The older source-demo guide below describes the reviewed48 workflow; its launcher does not yet accept49. For a ready-to-try installation use Online20 above. Developer checks for49 are in the [verification guide](docs/I02-04-VERIFICACION-REPRODUCIBLE.md).

Follow the **[Windows source-demo guide](docs/GETTING-STARTED.en.md)**. It covers prerequisites, cloning, official pinned tools, building, checking, login and stopping the demo.

The example contains **10 synthetic customers, 68 racks, 311 devices, 5,408 ports and 623 connections**. It contains inventory only, without accounts, sessions or MFA factors. Each start creates a separate local PostgreSQL lab and random credentials. The demo uses HTTP on loopback and explicitly disables MFA; it is not the Windows service installer or a network deployment.

The optional **[trilingual Demo50](docs/DEMO50.en.md)** contains **17 English, 17 German and 16 Spanish fictitious company names**, with 180 racks, 1,563 devices, 20,665 ports and 2,207 connections. [Browse its HTML viewer](development/examples/demo50-trilingual03/DATOS-DEMO50/VER-50-CLIENTES.html) from your downloaded clone. Its source inventory remains schema43 and covers 868 historical profile/revision pairs; the current catalogue contains 884 revisions. The reviewed loader targets an empty schema48 server and does not import authentication data. The ten-customer source demo remains separate.

## Development status · 18 November 2026

Development sources now use **schema 49**. The downloadable **Windows Online20 installer remains schema 48**; this source update does not replace its assets or update an installed server.

Step 55 implements the backend for Undo/Redo across the complete **33-command / 8-variant** contract: server-owned evidence, current permissions, preview/acknowledgement/consent, transactional application, replay, cancellation and reload eligibility. PostgreSQL17.11 regression:966/966; a separate source-tree integration check:155/155; large group boundaries:7/7. These suites overlap. Real database backup/restore and independent review are recorded in the [step 55 report](docs/PASO-055-IMPLEMENTACION-REHACER.md).

**GUI/manual integration is step 56 and remains unfinished.** Schema 49 has not been promoted to a new Windows installer or accepted for production. Existing installations and the50-customer inventory examples are preserved. The [numbered plan](docs/PLAN-PENDIENTES-NUMERADO.md) remains authoritative; its remaining-work closure index is34.87/100, not a global product percentage.

The legacy source-demo launchers and standalone Demo50 loader remain pinned to their reviewed schemas, including48. They reject49; do not bypass those guards. Use Online20 for the ready-to-try inventory demo, or follow the [schema 49 verification guide](docs/I02-04-VERIFICACION-REPRODUCIBLE.md) for an isolated developer laboratory.

Offline parity, recovery, performance and final QA continue under the [master roadmap](docs/HOJA-DE-RUTA-MAESTRA.md). SNMP/LLDP discovery and real identity federation remain future scope. This is a development source snapshot, not an accepted production release.

## Technology and repository

**React/JavaScript** frontend; **C# / ASP.NET Core / .NET 10** server; **PostgreSQL 17** through direct Npgsql and SQL migrations.

| Path | Purpose |
|---|---|
| `development/frontend/` | Interface, interactive device profiles and frontend tests |
| `development/server/` | Domain, HTTP server, SQL migrations and server tests |
| `development/hardware/` | Catalogue inputs and model references |
| `development/examples/` | Original ten-customer source-demo inventory |
| `DEMO-50-CLIENTES-01/` | Optional50-customer inventory collection, viewer and coverage matrix |
| `tools/` | Build, validation, demo and Windows operator sources |
| `docs/` | Guides, contracts, decisions and roadmap |
| `reference/` | Adopted offline reference used by the build |

The online release distributes the reviewed application and acquires restricted runtime archives directly from official providers. Private databases, credentials, certificates, MFA keys and build logs are excluded. Repository access does not grant a new open-source licence; [third-party notices](THIRD-PARTY-NOTICES.md) remain applicable. Use the committed locks and documented tools rather than changing versions to match a local SDK.
