# BOMDesk optional server

Ordinary BOMDesk uses direct local SQLite without this server. An explicitly selected company mode supports separately configured HTTPS with individual access keys and family-level authorization. See [company-server guide](../docs/COMPANY-EN.md) for the service site, exact approved host/port, TLS requirements, access provisioning, revocation, backup and restore-to-new-site instructions. The separately started server is not part of normal standalone use.

For synthetic development only, build `Server.csproj` using .NET 10 SDK. Use the supplied isolated test harness and never point environment variables to real company data. Legacy demonstration and linked-review code and its database identifiers remain for compatibility, not as the recommended public workflow. No change to machine TLS trust, firewall or service registration is required by the application. Do not use legacy HTTP mode for a shared workspace.
