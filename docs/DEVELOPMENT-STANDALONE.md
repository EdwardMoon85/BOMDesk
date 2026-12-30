# Architecture

BOMDesk uses direct local WPF and Windows SQLite by default. A repository interface separates UI and storage. Local and optional HTTPS storage share BOM workspace/import, quantity, evidence, immutable revision and database schema rules. Company mode is explicit, verifies account permissions and the server, and never falls back automatically to local mode.

Transactional revision saves reject stale writes. Data stays in its selected store, with safe path checks, additive migration and independently verified backup/restore-to-new-file. The public English-first changes concern language preferences, author presentation, file-exchange aliases and fictional examples. Database structure, transaction/authorization and TLS rules remain unchanged.

Build from source as described in BUILD.md. Use disposable synthetic data for tests. Compatibility source does not imply access to an old private release, historical QA artifacts, or production service configuration.
