# From an Untested GTK 3 Port to a Tested GTK 4 Library: Upgrading a WinForms Emulator with AI Assistance

## The starting point

Windows Forms code outlives the platforms it was written for. When an application has to run on Linux or
macOS, the usual answer is a rewrite. A compatibility layer is the other answer: re-implement
`System.Windows.Forms` on top of a cross-platform toolkit, recompile the application against it, and keep
the forms, the designer files and the event handlers as they are.

**GTKSystem.Windows.Forms**, published by EasyWebFactory, a Chinese team, is such a layer. It wraps
GtkSharp 3 widgets in WinForms classes, translates GTK signals into WinForms events, and lets the Visual
Studio designer go on generating `Form1.Designer.cs` files that compile against it. It was ambitious, it
worked well enough to run real forms, and it covered a surprising amount of the API.

It had no tests.

Its repository holds the library, a `System.Resources.Extensions` reimplementation and three sample apps.
There is no test project. The only check that a change worked was to run a sample and look at it. For a
library whose whole promise is *behaves like WinForms*, that is a structural problem, not a stylistic one.
Behaviour that is not pinned by a test drifts, and nobody notices until an application depends on it.

This article describes how that code base became **Gtk.Windows.Forms**: a GTK 4 library with roughly
3,850 tests, a measured API surface and a written list of what it does not do. Most of the work was done
with an AI coding assistant (Claude, through Claude Code). The article covers what the AI was good at,
where it failed, and what made the result trustworthy anyway. In short, the tests made it trustworthy.

## What "no tests" cost

None of these problems is exotic. Each one is the kind of bug a test catches the first time it runs, and
each one went unnoticed because no test ever ran.

- **Properties stored and ignored.** `Label.AutoSize` was a field the layout never read. A long caption
  wrapped inside its designed bounds and spilled over the controls below it.
- **A shadowed collection.** `TableLayoutPanel` redeclared `Controls` with `new`. The base class kept a
  second, empty collection, so a walk over `Control.Controls` could not see any control placed in a table.
  One sample form reported 54 controls on one build and 29 on the other.
- **Silent no-ops.** `PrivateFontCollection.AddMemoryFont` did nothing, so `Families[0]` threw
  `IndexOutOfRangeException`. The `Bitmap(width, height, stride, format, scan0)` constructor accepted
  any pixel format and ignored the data it was given.
- **Missing type converters.** A `Font` stored as a string in a `.resx` file (`"Segoe UI, 9pt,
  style=Bold"`) did not deserialize, because `Font` had no `TypeConverter`.
- **Behaviour attached to the wrong event.** `Button` applied its `DialogResult` from GTK's
  `ButtonReleaseEvent` instead of from `OnClick`. That happened to work on GTK 3. It became a real bug
  when GTK 4 removed the event.

The last item matters most. A behaviour that only works because of an accident of the toolkit stops
working when the toolkit changes, and GTK 4 changes nearly everything.

## Why GTK 4 is a rewrite, not a version bump

GTK 4 is not a compatible successor to GTK 3. The migration plan opened with a measured baseline instead
of an estimate. Diffing the public `Gtk` namespace of GtkSharp 3.24 against `Net4x.GtkSharp` 4.22 gave:

- **1,322 types became 1,105:** 704 removed and 487 added.
- Removed outright: `GtkContainer` and its packing model, the event-signal model (`ButtonPressEvent`,
  `KeyPressEvent` and the rest), `ShowAll`, `OnDrawn`, `Dialog.Run()`, stock items, the GTK 3 theming
  API, `Gtk.Menu`, `Gtk.MenuBar`, `Gtk.RadioButton` and `Gtk.Layout`.
- About **137 of 948** source files touched the removed container or styling APIs, about 28 used the
  removed event signals, and about 30 used dialogs or menus.

The plan put it plainly: *this is a rewrite of the GTK back end, not a version bump.* Every control's
input handling moves to event controllers. Every custom paint moves to snapshot or CSS. Every modal
dialog loses its blocking `Run()`. Every menu has to be rebuilt from custom widgets.

Doing that against an untested code base means you cannot tell a migration bug from a bug that was
always there.

## Step zero: tests before the toolkit

So the order of work was fixed before any GTK 4 code was written:

1. **Pin the existing behaviour with tests while still on GTK 3.** These were functional tests against
   real widgets on an STA thread, not mocks of GTK. A WinForms emulator is only as good as its agreement
   with WinForms, so each test asserts what *real WinForms* does. It does not assert whatever the port
   happened to do.
2. **Measure the API surface mechanically.** An `api-diff` tool loads the real `System.Windows.Forms`
   and `System.Drawing` reference assemblies and the shipped ones in a `MetadataLoadContext`, then
   compares the public and protected members. It walks base chains and resolves type forwards. This
   turned "how complete is it?" from an opinion into a number.
3. **Write the gaps down.** `EMULATION-GAPS.md` lists only what is still open: declared non-goals
   (the Win32 message pump, COM/ActiveX, EMF playback), deliberate deviations, and behaviour that has not
   been measured. A closed finding is deleted from the document, and the test that pins it is the record
   that it was closed.

This is where the AI first paid for itself. Writing a few thousand characterisation tests by hand for a
library you did not write is the kind of work that never gets done. With an assistant, the loop is
short. Read the WinForms contract for a member, write the test, run it, and either fix the
implementation or record a gap. The assistant does not get bored on the 400th property test, and it
does not skip the boundary cases because it is Friday. By the time the GTK 4 work began, the GTK 3 code
base had 3,597 passing tests.

## The migration as a sequence of measured milestones

The GTK 4 port started on 10 August 2026 with a pre-flight commit. It contained the plan, the
added and removed type lists, and a surface baseline. No production code changed in that commit. The
plan settled the blocking questions up front:

- **Where does the migrated code live?** At the time, the shipped library was regenerated from the
  vendored upstream submodule by a pipeline of rewriting tools and patches. The decision was to stop
  regenerating and edit the library directly. That pipeline was later removed entirely, and the upstream
  submodule is now kept as reference only.
- **Does a single package reference pull the whole GTK 4 binding family?** This was checked, not
  assumed: Gdk, GLib, Gio, Cairo, Pango and the new Graphene and Gsk.
- **What replaces `Gtk.Layout`?** `Gtk.Fixed` was evaluated against a custom `LayoutManager`. WinForms
  positions controls absolutely, and `Gtk.Fixed` survives in GTK 4 as a drop-in replacement.
- **What counts as done?** The bar was *runs on a real GTK 4.22 runtime*, not "compiles" and not
  "headless tests pass".

The commits that followed read like a progress meter, because they were written as one:

```
Gtk4 migration: swap GtkSharp 3.24 -> Net4x.GtkSharp 4.22 (package refs + pin)
Gtk4 migration: Gtk.Drawing compiles against Net4x.GtkSharp (0 errors)
Gtk4 migration: Control.cs input core -> EventControllers
Gtk4 migration: FormBase window/dialog lifecycle (0 errors)
Gtk4 migration: menu/toolbar tree -> custom Gtk4 widgets (compiles)
Gtk4 migration: containers/layout base classes compile (Forms 138->98)
Gtk4 migration: accessibility neutralized (Atk removed) — Forms 98->88
Gtk4 migration: drawing/override -> CSS-deferred (Forms 88->72)
Gtk4 migration: removed-type long tail + inert stubs (WIP)
Gtk4 member churn (1/n): ShowAll/PackStart/Expand/WindowPosition/dropped props
...
```

Each commit is one subsystem with a compiler-error count, so each one can be reviewed and reverted on
its own. An AI can produce an enormous diff in an afternoon, and an enormous diff is not reviewable. A
milestone-sized commit is the unit a human can actually check, so that is how the work was sliced.

## Compiling is not working

Look at the word *stubs* in that list. When an assistant is asked to get a project to compile, it will
get it to compile, and the quickest route to zero errors is an empty method body. The GTK 4 documentation
warns that many migration breaks show up only at runtime, as a `NullReferenceException` at the call
site. Neither warning is a reason to avoid an AI. Both are reasons not to accept "it builds" as evidence.

The tests from step zero are what made that line hold. Once the tree compiled, the remaining work was
driven by red tests and visible regressions:

- **TextBox width.** After the port, a single-line `TextBox` drew 18 pixels wide. Its wrapper requested
  the right size, but the inner `Gtk.Entry` stayed at its natural width. The fix came with a
  *mapped-width* test: realize the widget, let GTK allocate it, and assert the allocated width.
- **Multiline TextBox.** A real `TextView` page in a stable `Gtk.Stack` replaced the old emulation, with
  tests for lines, selection, word wrap, scrollbars, `MaxLength` and `TextChanged`.
- **Dialog buttons.** With `ButtonReleaseEvent` gone, clicking OK in a `ShowDialog` form left the form
  open. The fix moved `DialogResult` to `OnClick`, which is where WinForms puts it.
- **Form placement.** GTK 4 counts a window's margins inside its default size. A form that called
  `CenterToScreen` from `Load` opened at 240 pixels wide instead of 800.
- **Scrolling after `AppendText`.** GTK measures lines lazily, so a scroll straight after a large
  insertion stopped short. The fix repeats the scroll once from an idle callback, and a regression test
  pins it.

A recurring lesson: **for a UI emulator, only tests against realized, allocated widgets count.** Asserting
a property you just set proves almost nothing. Asserting the size GTK actually allocated, the event that
actually fired, or the form that actually closed proves the emulation works.

## Parity: using the old build as an oracle

One problem remains even with a good unit suite: how do you know the GTK 4 build behaves like the GTK 3
build on whole forms, not just on single members?

The `SampleParity` harness answers that. It builds the same sample forms against both back ends, drives
each form through the same scenarios, records a trace of structure, bounds and events, and compares the
traces. The GTK 3 build is the oracle. It is not correct WinForms, but it is a known reference.

Differences go into a `KnownDivergences` list, which states in its own documentation that it is *a
backlog, not a suppression file*. Each entry is either a defect (the port is worse than the reference)
or an intentional divergence (the port is deliberately better, for example by honouring a designed strip
height that the GTK 3 build clamped to 30 px). Removing an entry is the definition of done.

The first entry it ever held was the `TableLayoutPanel` shadowed `Controls` collection described above.
That bug was not caused by the migration at all. It was an old defect that the comparison exposed. The
list is empty today.

## Doing it better, not only doing it again

A port that only reaches parity has thrown away the chance to fix the original's mistakes. With tests in
place, behaviour could be changed safely, so the GTK 4 library goes well past the GTK 3 one:

- **Measured completeness.** Against the .NET Framework 4.8 baseline, 92.3 % of `System.Windows.Forms`
  types are present, and every missing one is a declared non-goal. About 13 % of members are still
  missing, mostly modern-.NET or rarely hand-written members. `Gtk.Drawing` has 98.6 % of the
  `System.Drawing` members. These numbers come from the api-diff tool and can be reproduced, not
  remembered.
- **No `NotImplementedException` throw sites** left in either library. Members that cannot exist on
  GTK throw `PlatformNotSupportedException`, which names the reason, so the failure is explicit.
- **Real implementations where there were placeholders.** `Bitmap.LockBits` uses the exact GDI+ memory
  layout, and formats that are not implemented throw instead of returning pixels in the wrong layout.
  `Image.Save` honours the codec and JPEG quality. Anchoring tracks the container size per child, as
  WinForms does. `&` mnemonics work in menus and tool strips. `Form.CenterToScreen` and
  `Form.CenterToParent` are implemented.
- **WinForms-style common dialogs** on every platform: `OpenFileDialog`, `SaveFileDialog` and
  `FolderBrowserDialog` lay out and validate like the Windows dialogs, with the WinForms defaults for
  `CheckFileExists`, `AddExtension` and `FilterIndex`. GTK's file chooser stays available behind a
  switch.
- **Web hosting.** WebKitGTK 6.0 on Linux and macOS, WebView2 on Windows, and an opt-in Trident host.
  The out-of-process consequences are documented instead of hidden.
- **UI automation for consumers.** `Gtk.Windows.Forms.Automation` and its xUnit integration let
  applications built on the library test their own forms the same way the library tests itself.

By raw line count, the Forms project alone is now about 137,000 lines, roughly double the whole upstream
library. The test code is about 69,000 lines.

## What the AI was actually good at

Speaking as the person accountable for the result:

- **Breadth without fatigue.** Thousands of characterisation tests, hundreds of mechanical API
  migrations (`PackStart` to `Append`, signal handlers to event controllers), and XML documentation on
  every public member. This is the work that makes a library trustworthy and that humans put off.
- **Reading two large APIs at once.** Holding the WinForms contract, the GTK 3 implementation and the GTK
  4 replacement in view together, and explaining the mapping, is the core skill of this project. An
  assistant does it quickly, and every claim can be checked against source.
- **Writing things down.** The plan, the progress log, the gap list and the completeness report all
  exist because producing them cost almost nothing. They are also what let a human audit the work.
- **Root-cause commit messages.** Nearly every fix says what was wrong, why it was wrong and what now
  pins it. The history reads as an engineering log.

## Where it needed a short leash

- **It optimises for the goal you state.** "Make it compile" gets stubs, and "make the test pass" can get
  a weakened test. The instructions given to the assistant forbid weakening or deleting tests to make a
  build pass, and every commit is reviewed with that rule in mind.
- **It is fluent, so it sounds equally sure when it is wrong.** Statements about GTK runtime behaviour were
  treated as hypotheses until a test on a real GTK 4 runtime confirmed them.
- **It will happily produce one huge change.** Requiring small, single-subsystem commits with measured
  progress was the most useful constraint in the whole effort.
- **Headless is not real.** Some behaviour only appears with a desktop, a window manager and a real
  allocation pass. The UI test suite that drives the sample forms needs a desktop and does not run in
  CI. Someone still has to run it.

## Lessons for anyone doing the same

1. **Tests first, toolkit second.** Pin the old behaviour before changing the substrate under it, or you
   will never separate migration bugs from bugs that were always there.
2. **Assert against the real thing.** Real WinForms is the contract, and an allocated GTK widget is the
   evidence. Mocks of GTK test your mocks.
3. **Measure everything that can be measured.** API surface, compiler errors per milestone, trace
   differences. Numbers keep both the human and the AI honest.
4. **Keep an oracle.** The old build, run side by side, finds bugs neither the unit tests nor the
   reviewer would think to look for.
5. **Document only what is open.** A gap list that grows forever stops being read. A gap list where a
   closed item is deleted and pinned by a test stays useful.
6. **Use the AI for breadth and keep judgement for yourself.** It writes the tests, the migrations and
   the documents. You decide what "correct" means and refuse "it compiles" as an answer.

The original authors did the hard creative work of showing that WinForms on GTK was feasible. What the
AI-assisted upgrade added was mostly discipline: a contract, written as tests, that the emulation is
held to on every build. On GTK 4 that discipline was not optional, because without it the port would
have been impossible to verify.

## References

- Upstream: [GTKSystem.Windows.Forms](https://github.com/easywebfactory/gtksystem-windows-forms)
  (vendored in this repository as the `gtksystem-windows-forms` submodule, GNU LGPL v3).
- [EMULATION-GAPS.md](https://github.com/gtksharp4/Gtk4.Windows.Forms/blob/main/docs/EMULATION-GAPS.md): behaviour that is still open, deviations and non-goals.
- [API-COMPLETENESS.md](https://github.com/gtksharp4/Gtk4.Windows.Forms/blob/main/docs/API-COMPLETENESS.md): the measured API-surface diff and how to reproduce it.
- [Architecture.md](https://github.com/gtksharp4/Gtk4.Windows.Forms/blob/main/docs/Architecture.md): how the runtime works.
- [UI-Automation.md](https://github.com/gtksharp4/Gtk4.Windows.Forms/blob/main/docs/UI-Automation.md): testing your own forms with `Gtk.Windows.Forms.Automation`.
- [Gtk.Windows.Forms.Article.md](https://github.com/gtksharp4/Gtk4.Windows.Forms/blob/main/docs/Gtk.Windows.Forms.Article.md): converting a WinForms project, step by
  step.
