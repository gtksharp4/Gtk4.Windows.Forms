# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this repository is

`Gtk.Windows.Forms` is a WinForms-compatibility layer implemented on top of GTK (via GtkSharp), letting existing C# WinForms apps compile once and run cross-platform (Windows, Linux, macOS) with the native Visual Studio WinForms designer. It ships as the NuGet packages **`Gtk.Windows.Forms`** (`Gtk.Windows.Forms.csproj`) and **`Gtk.Drawing`** (a `System.Drawing` shim split out of the main library).

This is a **maintained fork** of [GTKSystem.Windows.Forms](https://github.com/easywebfactory/gtksystem-windows-forms) (originally EasyWebFactory). The vendored submodule's own `LICENSE` — and the `Source/licenses/LICENSE.txt` that all five NuGet packages pack — is the **GNU LGPL v3**; this line previously said "MIT", which nothing in the tree supports. Confirm with upstream before relying on either. Instead of a git fork (which produced too many merge conflicts), upstream is vendored as the **`gtksystem-windows-forms` git submodule** and the shippable library was once regenerated from it by a build pipeline; that pipeline has been removed (see below) and the library is now edited directly. The `mono` submodule supplies reference implementations for unimplemented `System.Drawing` types.

## The solution

`Gtk.Windows.Forms.sln` is **the product**: the library projects, sample apps (`GtkWinFormsApp`, `GtkSystemWinFormsApp11`), and test projects. Build/run/test it normally.

### The library source is edited directly

The prepare pipeline (`PrepareProjects.sln`, `PrepareProjects`, `Prepare.Common`, `Align.Common`, `AlignProjects`, `AlignSamples`, `XmlDocSync`, `UpdatePostProcessing`), `patches/` and `Patches.txt` were **removed in commit `e3a433ac`** ("Cleaned solution removing prepare files etc"). `Gtk.Windows.Forms/` and `Gtk.Drawing/` are now ordinary hand-maintained source: edit them directly, and do not create patches. The `gtksystem-windows-forms` and `mono` submodules are kept as reference only; nothing regenerates the library from them any more.

Documents that still describe the pipeline (`AlignProjects.md`, `PrepareProjects/PrepareProjects.md` and similar) are gone with it; treat any remaining mention of regeneration, patches or `*.LatestBackup` directories as history.

## Common commands

Prerequisites: .NET SDK (net10.0 SDK required — test projects target `net10.0`) and GTK runtime for actually running the apps.

```sh
# Build / test the product
dotnet build Gtk.Windows.Forms.sln
dotnet test  Gtk.Windows.Forms.sln

# Run a single test project
dotnet test Gtk.Windows.Forms.Tests/Gtk.Windows.Forms.Tests.csproj

# Run a single test by name (xUnit)
dotnet test Gtk.Windows.Forms.Tests/Gtk.Windows.Forms.Tests.csproj --filter "FullyQualifiedName~SomeTestName"

# Run a sample app
dotnet run --project GtkWinFormsApp/GtkWinFormsApp.csproj
```

Test projects (all xUnit + `Microsoft.NET.Test.Sdk`): `Gtk.Windows.Forms.Tests`, `Gtk.Drawing.Tests`, `Gtk.Windows.FormsDesigner.Tests`, `ResxProcessor.Tests`, `AutoClosingMessageBox.Tests`, `Gtk.Windows.Forms.Automation.Tests`, `GtkWinFormsApp.UITests` (drives the sample forms; needs a desktop, not run in CI).

UI automation for consumers ships as `Gtk.Windows.Forms.Automation` (+ `.Xunit`), hand-maintained like `Gtk.Windows.Extensions`. GTK test code must run on one thread: test projects that create controls use an STA test framework (the `.Xunit` package's `GtkTestFramework`, or the linked `StaTestFramework.cs` copies).

## Build configuration

- **Central versioning & package pinning** live in [Directory.Nuget.props](Directory.Nuget.props) (a large generated-ish property/version manifest) and [Directory.Build.props](Directory.Build.props). Package version is `GtkWindowsFormsVersion` (currently `1.3.24`) + `VersionSuffix`; `GtkSharpLatestVersion` (currently `3.24.24`) pins GtkSharp. Prefer editing these variables over hardcoding versions in individual csproj files.
- **Target frameworks**: the shippable library is `netstandard2.0` (deliberately not tied to a specific .NET version). Tests target `net10.0`. Tooling targets modern .NET.
- **Signing**: assemblies are strong-name signed with `GtkForms.snk`; `InternalsVisibleTo` for test projects is declared with the matching public key.
- **NuGet feeds** ([Nuget.Config](Nuget.Config)): a local `Packages` folder (symlink) plus nuget.org. Built packages are emitted to `$(SolutionDir)Packages/`.

## Code architecture

- **`Gtk.Windows.Forms`** — the WinForms API surface. Public types live under `System/` mirroring the real `System.Windows.Forms` namespaces; GTK-backed implementations live under `GtkControls/` and `GtkSystem/`. The pattern throughout: public WinForms classes wrap GtkSharp widgets and translate GTK signals into WinForms events with compatible delegate signatures (e.g. `RichTextBoxBase` wraps `Gtk.TextView`). Layout/rendering rules are reimplemented on top of GTK's measure/allocate cycle. Image assets are `EmbeddedResource`s under `Resources/System/` and are loaded at runtime by assembly resource name (`Resources.System.<file>`).
- **`Gtk.Drawing`** — `System.Drawing` compatibility shim (brushes, `Matrix`, `StringFormat`, etc.) over GTK/Cairo, referenced by the Forms library. Referenced in test projects with the `gtk` extern alias to disambiguate from real `System.Drawing`.
- **`Gtk.Windows.FormsDesigner`** / **`Gtk.Resources.Extensions`** — design-time support and a `System.Resources.Extensions` reimplementation.
- **`ResxProcessor`** — a tool packaged with the library (shipped under `tools/`) for resource processing.

## Conventions (from `.github/copilot-instructions.md`)

- Gradient brushes (`PathGradientBrush`) should mimic `System.Drawing` semantics — use `Matrix` operations and clone semantics.
- On `Gdk.Pixbuf.SaveToBuffer` failure, catch `GLib.GException`, fall back to null `PixbufData`, and log via `System.Diagnostics.GtkLogger.Debug`.
- Public members require XML documentation; when fixing docs on fields, handle `FieldDeclaration` by inspecting `VariableDeclarator` symbols.
- Formatting is enforced by the root [.editorconfig](.editorconfig).
