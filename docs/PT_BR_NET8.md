# Retarget .NET 10 -> .NET 8 (Visual Studio 2022)

Alan's Visual Studio 2022 refuses net10.0-windows
(NETSDK: use .NET 9.0 or lower, or VS 18+). The console now targets
net8.0-windows (LTS): VS2022 17.8+ opens and builds it, and the
Actions workflow installs the .NET 8 SDK.

Why net8 and not net9: net9 needs VS2022 17.12+; net8 works on more
VS2022 installs and is LTS. The code uses no .NET 9/10-only APIs and
no NuGet packages (WPF + WinForms + BCL only: HttpClient,
System.Text.Json, records/init accessors), so the retarget is just
the TargetFramework line plus the workflow SDK version.

Publish is self-contained single-file, so end users still need no
.NET install; the embedded runtime is now .NET 8.
