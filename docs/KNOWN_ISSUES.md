# Known Issues

- **NuGet Package Security Advisories (NU1902/NU1903)**: `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.0` and transitive `System.Security.Cryptography.Pkcs` / `Xml` packages emit NU1902/NU1903 warnings during restore/build. These are upstream .NET 10.0.0 NuGet advisories; upgrading to patched `10.0.x` minor versions when available will resolve them.
