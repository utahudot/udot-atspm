# ATSPM Repository Agent Guidelines

This file is the single source of truth for all AI coding agents working in the `udot-atspm` repository.

---

## Custom Service Standard

Every custom service MUST:
- Implement the appropriate `IService` interface (and define a shared `*Base` class when there are 2+ implementations).
- Have unit test coverage.
- Have a matching configuration options class under `/Configuration` (when configurable).
- Place applicable telemetry under `/Telemetry/LogMessages`, `/Telemetry/Traces`, and `/Telemetry/Metrics`.

---

## Unit Testing & xUnit `[Trait]` Standard

Full reference documentation: [docs/unit-test-traits-standard.md](docs/unit-test-traits-standard.md).

### 1. Required xUnit `[Trait]` Attributes
Every test class and test method in any `*Tests` project MUST follow this taxonomy:

- **`Category`** *(Required)*:
  - `Unit`: Pure in-memory, mocked dependencies, zero DB/disk/network I/O. Fast (`< 100ms`).
  - `Integration`: SQLite in-memory EF Core, local `TestData` files on disk, or multi-step workflow wiring. Fast & offline.
  - `EndToEnd`: Live DB, Docker container/emulator, or real traffic controllers (opt-in only; excluded from default CI).
- **`Feature`** *(Required, class-level)*:
  - Use one of: `EventLogUtility`, `DownloaderClients`, `EventLogDecoders`, `SignalTimingPlans`, `WatchDog`, `Aggregation`, `ConfigApi`, `ReportApi`, `DataApi`, `IdentityApi`, `DatabaseInstaller`.
- **`Interface`** *(Optional, shared `*TestsBase` class level only)*:
  - Place `[Trait("Interface", nameof(I...))]` once on shared `*TestsBase` classes for multi-implementation interfaces (`IDownloaderClient`, `IEventLogDecoder`, `IDeviceDownloader`, `IEventLogImporter`).
  - Do **not** add per-concrete-class `Service` traits (Test Explorer already groups by class and namespace).
- **`Requires`** *(Optional, method or class level)*:
  - Use `TestData`, `Docker`, or `LiveController` whenever a test depends on external/gitignored files or infrastructure.
- **`Speed`** *(Optional, method level)*:
  - Use `Slow` for tests taking longer than 2 seconds.

### 2. Trait Stacking Rule (Avoid Accidental Dual Categories)
xUnit traits accumulate and do **not** override each other:
- Pure unit-test classes: place `[Trait("Category", "Unit")]` and `[Trait("Feature", "...")]` on the class.
- Mixed `Unit` + `Integration` classes (e.g., `EventLogDecoderTestsBase<TDecoder>`): place `[Trait("Feature", "...")]` and `[Trait("Interface", "...")]` on the class, and place `[Trait("Category", "Unit")]` or `[Trait("Category", "Integration")]` on each test method so no test ends up tagged with both categories.

### 3. Test Architecture & Hygiene Rules
- **Folder Mirroring:** Mirror the target library's folder hierarchy using the `*Tests` folder suffix (e.g., `Infrastructure/Services/DeviceDownloaders` → `InfrastructureTests/ServiceTests/DeviceDownloaderTests`).
- **Interface → Base → Implementation:** For extensible services with an interface + base class, place shared contract and base-class tests in an abstract `*TestsBase` using template-method factory hooks so new implementations inherit full contract coverage with minimal boilerplate.
- **Discovery Tests:** Use assembly-scanning `[Theory]` tests for zero-dependency contract invariants (e.g., valid `Protocol`, starts disconnected, null/empty/cancellation guards, safe `Dispose()`).
- **External `TestData`:** Never hardcode developer machine paths. Resolve `TestData` relative to the test project root and organize decoder fixtures by decoder class name (`TestData/{DecoderName}/`) rather than file extension.
- **Async Tests:** Always use `async Task` (never `async void`).
- **Never Alter Tests to Fit Broken Code:** If a test fails, fix the production defect or discuss the expected contract first rather than weakening the test.
