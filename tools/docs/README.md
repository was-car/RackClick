# Reproduce the illustrated source-demo51 guide

`capture_quickstart51.mjs` is a documentation harness, not an installer or an application startup command. It uses the repository's existing dependency-free Windows Edge/CDP driver. It does not install packages, create a database, start RackClick, or access an existing VM.

The coordinator must first create a **new disposable source-demo50 laboratory**, schema51, with all50synthetic customers. Native MFA must be disabled in this HTTP loopback demonstration. Supply that laboratory's ephemeral credentials to the child process from its private access file; never commit them or paste them into shell history.

Required child-process environment:

|Variable|Meaning|
|---|---|
|`RACKCLICK_DOCS_APPROVED`|Exactly `1`; explicit documentation-lab invocation.|
|`RACKCLICK_TEST_ORIGIN`|The new HTTP/HTTPS loopback origin. Port55018 is excluded.|
|`RACKCLICK_TEST_USERNAME`, `RACKCLICK_TEST_PASSWORD`|Only the new synthetic account, supplied locally.|
|`RACKCLICK_TEST_OUTPUT`|New or empty absolute directory under `.local/`; retain it privately.|
|`RACKCLICK_DOCS_FIXTURE_PATH`|Private absolute JSON path containing `{"documentationLab":true}`. Alternatively pass the same object through `RACKCLICK_FIXTURE`.|
|`RACKCLICK_EDGE_PATH`|Optional Edge executable; otherwise the existing driver uses its Windows default.|

From the clone, run the pinned Node executable with:

```text
node tools/docs/capture_quickstart51.mjs
```

The script selects an existing synthetic customer/rack with an existing same-face cable. It records six views in each application language (EN/DE/ES): customers, rack, product search, ports, inventory backup and global-restore preview. It creates a private verified inventory backup and a same-dataset restore preview, then closes the plan **without applying it**. It sends no inventory command and no global commit. Those backup/preview operations do create their ordinary audit/history records in the disposable laboratory.

Each image has a raw PNG, an annotated PNG and recorded viewport/target rectangles. The capture camera first returns to document scroll0 and waits two animation frames, then measures and scrolls to the real targets. This avoids mixing fixed sidebar coordinates with stale document scroll retained after React navigation; it adds no application click or state change. The annotations are temporary DOM SVG arrows and numbered circles inside a manual native top-layer popover, with `pointer-events:none`, removed after each capture. This keeps the pointers visible above the application's modal dialog. They do not replace controls, invent values, or alter the application source. Text headings use their rendered text range, cable pointers use actual SVG geometry, and other pointer targets are checked for occlusion. Password fields must be empty; MFA setup/QR screens are rejected. The metadata binds the harness source, both PNG hashes, schema, customer count and actual requests. No credential values are copied to it.

API reference: [MDN `HTMLElement.showPopover()`](https://developer.mozilla.org/en-US/docs/Web/API/HTMLElement/showPopover), consulted02.12.2026. A large CSS `z-index` alone does not put an ordinary body overlay above a native dialog; the harness requires the browser's real top layer.

Retain raw outputs and inventory JSON privately. Visually inspect each annotated image, checking that its three arrows match the guide's numbered explanation, before copying only the approved PNGs and a sanitised manifest to `docs/images/guide51/`. Failed attempts remain private evidence; a successful syntax check or guard rejection is **not** a successful browser capture.

The resulting pictures document the current **source demo51**, not the historical Windows Online20/schema48 installer or native Windows MFA. They do not prove installation, Windows reboot, production adoption or user QA acceptance.
