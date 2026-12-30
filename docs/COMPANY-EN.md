# Optional Windows HTTPS server

Ordinary BOMDesk is local SQLite without login or a service. Use server mode only for authorized shared BOM work. Both client and optional server run on Windows x64; the server uses Windows SQLite and ASP.NET Core 10 Runtime.

After building from source, initialize a NEW dedicated local site under the authorized Windows service identity:

    Server.exe --bom-admin <absolute-new-site> init
    Server.exe --bom-admin <absolute-site> list

Other administrator commands: account <id> create|nocreate; rotate <id>; revoke <id>; grant <id> <existing-family-id> reader|editor|none; creation <id> create|nocreate; backup backup-<name>.sqlite; check-backup backup-<name>.sqlite; restore-new backup-<name>.sqlite <absolute-new-site>. Individual keys are displayed once during creation/rotation; protect them. Only their hashes are stored. Restoring to a new site revokes restored access keys.

Configure the site's service.json, server.crt and server.key through authorized IT. The default bind is loopback; validate explicit host, address, port, certificate and restricted ACL. Do not expose a wildcard listener, copy server private keys to clients or change machine security settings. Start the authorized service:

    Server.exe --bom-service <absolute-site>

Choose Company server in the desktop UI or start the desktop client with --bom-company. Supply the authorized HTTPS URL and individually issued key; it checks Windows trust or an approved exact public leaf pin with hostname, validity and server-auth verification. HTTP fallback is prohibited. Reader/editor rights are per BOM family; creation is separately granted. Stale writes, network loss and confirmed revocation are handled without fallback or automatic DB copying. Local data remains separate.

Historical linked-review tools are separate from normal local use and company HTTPS. If explicitly invoked, they use a fresh generic endpoint settings file; no old private connection is silently copied. The legacy HTTP server requires an explicit CERTDESK_DB path rather than guessing a previous database. Existing private installations and user data are not changed.

No private company configuration, accounts, credentials, actual data, TLS keys, or signed installer are shipped. Actual LAN/IT/account and deployment acceptance are separate.
