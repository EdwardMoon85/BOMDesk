# Architecture

BOMDesk uses direct local WPF and Windows SQLite by default. A repository interface separates UI and storage. Local and optional HTTPS storage share BOM workspace/import, quantity, evidence, immutable revision and database schema rules. Company mode is explicit, verifies account permissions and the server, and never falls back automatically to local mode.

Transactional revision saves reject stale writes. Data stays in its selected store, with safe path checks, additive migration and independently verified backup/restore-to-new-file. The English-first presentation changes concerned language preferences, author presentation, file-exchange aliases and fictional examples without changing transaction/authorization or TLS rules.

Local drawing links add the `bd_local_drawing_v1` table through the additive local schema initialization. Each record associates one saved part row/version with a link token, local pathname, file kind, SHA-256 digest, size and link timestamp. It stores no drawing bytes and is not part of company HTTPS mode. The initialization path creates a pre-migration backup when the required local schema is incomplete. Before an upgrade, make a separately verified database backup and retain the original drawings; an executable rollback is not a database rollback. This release's tests do not certify a real deployment or a new full backup/restore exercise.

Build from source as described in BUILD.md. Use disposable synthetic data for tests. Compatibility source does not imply access to an old private release, historical QA artifacts, or production service configuration.
