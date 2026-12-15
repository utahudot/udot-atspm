# ATSPM Unit Test Trait & Organization Standard

This document defines the solution-wide xUnit `[Trait]` taxonomy, test-class inheritance conventions, and filtering commands for all `*Tests` projects in the ATSPM repository.

---

## 1. Standard `[Trait]` Taxonomy

xUnit's `[Trait(name, value)]` attribute supports multiple attributes on both classes and methods (`AllowMultiple = true`) and inherits class-level traits onto subclasses.

### Required Traits
| Trait Key | Allowed Values | Placement | Purpose |
|---|---|---|---|
| `Category` | `Unit` | Class *(or method if mixed)* | Pure in-memory, mocked dependencies, zero DB/disk/network I/O. Fast (`< 100ms`). Safe for every local build and PR gate. |
| `Category` | `Integration` | Class or method | Uses SQLite in-memory EF Core, local `TestData` files on disk, or multi-step workflow wiring. Fast & offline; runs on CI. |
| `Category` | `EndToEnd` | Class or method | Requires a live database, Docker container/emulator, or real traffic controllers. Opt-in only; excluded from default CI. |
| `Feature` | `EventLogUtility`, `DownloaderClients`, `EventLogDecoders`, `SignalTimingPlans`, `WatchDog`, `Aggregation`, `ConfigApi`, `ReportApi`, `DataApi`, `IdentityApi`, `DatabaseInstaller` | Class *(or base class)* | Groups tests by business capability across all test projects in Visual Studio Test Explorer (**Group By → Traits**). |

### Optional Traits
| Trait Key | Allowed Values | Placement | Purpose |
|---|---|---|---|
| `Interface` | `nameof(IDownloaderClient)`, `nameof(IEventLogDecoder)`, `nameof(IDeviceDownloader)`, `nameof(IEventLogImporter)`, etc. | Shared `*TestsBase` classes only | Automatically groups all implementations of an extensible interface (including future open-source implementations) under a single Test Explorer bucket with zero per-class boilerplate. Do **not** add per-concrete-class `Service` traits (Test Explorer already groups by class/namespace). |
| `Requires` | `TestData`, `Docker`, `LiveController` | Method or class | Marks tests with external or gitignored local file prerequisites so CI can filter them cleanly. |
| `Speed` | `Slow` | Method | Marks long-running tests (`> 2s`, e.g., large CSV replays). |

---

## 2. Trait Inheritance & Stacking Rule

> [!IMPORTANT]
> xUnit traits **accumulate** — method-level traits do **not** overwrite class-level traits.

- If a test class contains **only** `Unit` tests, place `[Trait("Category", "Unit")]` on the class.
- If a test class (or `*TestsBase`) mixes `Unit` and `Integration` tests (for example, `EventLogDecoderTestsBase<TDecoder>`, which has in-memory guard tests plus disk-backed `TestData` theory tests):
  - Place `[Trait("Feature", "...")]` and `[Trait("Interface", "...")]` on the **class**.
  - Place `[Trait("Category", "Unit")]` or `[Trait("Category", "Integration")]` on each **test method** so no test accidentally receives both `Category=Unit` and `Category=Integration`.

### Example

```csharp
[Trait("Feature", "EventLogDecoders")]
[Trait("Interface", nameof(IEventLogDecoder))]
public abstract class EventLogDecoderTestsBase<TDecoder>
    where TDecoder : class, IEventLogDecoder, new()
{
    [Fact]
    [Trait("Category", "Unit")]
    public void Decode_NullDevice_ThrowsArgumentNullException() { }

    [Theory]
    [EncodedControllerTestFiles]
    [Trait("Category", "Integration")]
    [Trait("Requires", "TestData")]
    public void Decode_TestDataFilesForDecoder_ReturnsEvents(FileInfo file) { }
}
```

---

## 3. Test Organization Conventions

- **Folder Structure:** Mirror the target library's folder hierarchy using the `*Tests` folder suffix (e.g., `Infrastructure/Services/DeviceDownloaders` → `InfrastructureTests/ServiceTests/DeviceDownloaderTests`).
- **Interface → Base → Implementation Tests:** When a service exposes an extensible interface + base class (`IDownloaderClient` / `DownloaderClientBase`, `IEventLogDecoder` / `EventLogDecoderBase<T>`, `ExecutableServiceWithProgressAsyncBase<,,>`), place all shared contract + base-class tests in an abstract `*TestsBase` using template-method factory hooks so new implementations inherit full contract coverage with minimal code.
- **Assembly-Scanning Discovery Tests:** Use reflection `[Theory]` discovery tests for zero-dependency contract invariants (e.g., valid `Protocol`, starts disconnected, null/empty/cancellation guards, safe `Dispose()`).
- **External `TestData` Files:** Resolve relative to the test project root (never hardcoded absolute machine paths) and organize decoder fixtures into decoder-named subfolders (`TestData/{DecoderClassName}/`) so real controller filenames remain unmodified and shared extensions (such as `.xml`) never collide.

---

## 4. Filtering in Visual Studio & CLI

### Visual Studio Test Explorer
Select **Group By → Traits** to organize tests by `Category`, `Feature`, `Interface`, or `Requires`.

### `dotnet test --filter` Examples
```powershell
# Fast local / PR unit test gate
dotnet test --filter "Category=Unit"

# All offline CI tests (Unit + Integration)
dotnet test --filter "Category=Unit|Category=Integration"

# Offline CI without gitignored local TestData files
dotnet test --filter "(Category=Unit|Category=Integration)&Requires!=TestData"

# Specific feature or interface
dotnet test --filter "Feature=DownloaderClients"
dotnet test --filter "Interface=IDownloaderClient"
```
