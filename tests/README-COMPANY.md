# Company BOM mode verification
This is a test-only procedure. On a new writable Windows x64 environment with .NET 10 SDK/runtimes and Python 3 cryptography/openpyxl, place the exact released ZIP contents into Delivery/, run dotnet build CompanyQA/CompanyQA.csproj -c Release, then:
    python tests/company_acceptance.py
Generated test CA and private leaf keys belong only to each temporary ACL-protected lab site; never commit them. The script runs only 127.0.0.1/socket localhost services and bogus identities. It verifies explicit HTTPS/config endpoint overrides, access scoping, revocation, backup restore and two actual WPF editors/read-only account. For quiet screen use PowerShell: $env:BOMDESK_QA_OFFSCREEN='1' before testing. See operator guide for real company UAT requirements.

For capacity add dotnet build CapacityQA/CapacityQA.csproj -c Release and python tests/capacity-benchmark.py --expect10k --quiet; then python tests/capacity-concurrent.py. This uses one synthetic XLSX per 1k/5k/10k workload over a private HTTPS service and tests bounded rejection, exact comparison and concurrent backup restore.
