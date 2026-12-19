# Emulation gaps — `Gtk.Windows.Forms` vs `System.Windows.Forms`, `Gtk.Drawing` vs `System.Drawing`

**Bar being measured against.** The stated intent: *an existing WinForms application should compile unchanged against these two assemblies and behave the same on Windows, Linux and macOS.* Everything below is scored against that.

**This document lists only what is still open** — non-goals, deviations, and unmeasured behaviour. Closed findings are pruned once verified: their record is in git and their guarantee is the functional-test suite that pins each one. As of the current tree there is **no `NotImplementedException` throw site** left in either project (Class B is empty) and **no absent type that is merely not-done-yet** (every remaining absent type is a declared non-goal below). What is left is deliberate deviations and behaviour that has not been measured against real WinForms.

> **See also — [API-COMPLETENESS.md](API-COMPLETENESS.md).** The per-member API-surface diff supersedes this
> document on *what exists*. This document is authoritative on *behaviour* — members that exist and compile
> but do something other than what WinForms does, which a metadata diff cannot see.

**Method and its limits.** Findings come from reading the generated sources and from the functional-test suite. Static reading reliably finds missing types, throwing members and inert auto-properties; it does **not** find layout drift, event-ordering divergence, or focus/tab-order differences — those need tests. See §4.

**Caveat on line numbers.** Both directories are *generated* by the prepare pipeline from the `gtksystem-windows-forms` submodule (see [CLAUDE.md](CLAUDE.md)). Line references drift after the next pipeline run; type and member names will not.

---

## 1. Non-goals — absent by decision, not backlog

These will not be implemented; an application that needs them is not portable to this substrate. Named so the boundary is explicit rather than discovered in production.

- **Win32 message pump.** `Message`/`WndProc` compile, but `WndProc`/`DefWndProc` throw `PlatformNotSupportedException` naming GTK as the reason (`MessagePumpNonGoalFunctionalTests`). `NativeWindow` and `SendKeys` do not exist. `IMessageFilter` with `Application.AddMessageFilter`/`RemoveMessageFilter` exists, but no internal pump invokes the filters — they run only when the application calls `Application.FilterMessage` itself, as stated on the members. Anything reaching below the event model is unportable by construction.
- **`Control.Handle` is a GTK handle, not an `HWND`.** Returns `Widget.Handle`. Correct by necessity; stated so integrators do not assume Win32 semantics.
- **EMF/WMF metafiles.** `Metafile`, `MetafileHeader`, `MetaHeader`, `WmfPlaceableFileHeader`, `EmfPlusRecordType`, `PlayRecordCallback` exist as types, but the record format has no cross-platform playback.

**Correctly delegated, not a gap — preserve this.** `Color`, `Point`, `PointF`, `Size`, `SizeF`, `Rectangle`, `RectangleF` are deliberately absent from `Gtk.Drawing`; `netstandard2.0` supplies them from `System.Drawing.Primitives`, so they are the genuine BCL types. `Gtk.Drawing`'s interop entry points (`Graphics.FromHdc`/`FromHwnd`/`GetHdc`/`GetHalftonePalette`, `Font.FromHdc`/`FromHfont`/`FromLogFont`, `Icon.FromHandle`) throw `PlatformNotSupportedException` by design — "never", not "not yet".

---

## 2. Recorded deviations — present and running, but not WinForms-identical

Each of these works; each differs from WinForms in a way a caller could observe. Documented so the difference is a known quantity, not a surprise.

### 2.1 `Control.CreateGraphics()` is deferred, not immediate

Allocates a fresh Cairo `ImageSurface`/`Context` per call and blits it during the next paint cycle (drawing to the live GDK window during realize throws). Two consequences: the effect is **deferred, not immediate** (WinForms gives an immediate-mode DC), and only a **single live surface** exists (each call disposes the previous). This breaks the classic rubber-band (`CreateGraphics()` in `MouseMove` to XOR a rectangle): it compiles, runs, and does the wrong thing.

**Accepted.** GTK's retained paint cycle has no immediate-mode DC on an unrealized widget; a faithful fix means compositing through an overlay the paint cycle owns — out of proportion to the pattern's frequency, and still no second live surface. The portable idiom is to draw in `OnPaint` and call `Invalidate()`. Reopen only if overlay compositing is undertaken for other reasons.

### 2.2 `Application.Idle` is sampled

GTK has no "message queue drained" notification, so `Idle` is sampled: while something is subscribed, a 50 ms GLib source watches the main context and raises the event once each time it finds the queue empty, re-arming when events reappear. The once-per-lull contract matches WinForms; the latency (up to 50 ms) and the sampling cost do not exist in WinForms. Nothing is installed when nobody is subscribed.

### 2.3 `Region` — exact for curves, quantised to pixels

`Region(GraphicsPath)` keeps the path, and `Graphics.SetClip`/`Clip` clip through it via Cairo's native path clip, so an ellipse or rounded rectangle clips on its true curve. Combining is exact too: a curve's interior is scan-converted the way GDI+ obtains it (fill to a coverage bitmap, covered runs become bands). Residual limits, recorded:

- **Pixel resolution.** Scan conversion quantises a curve to whole pixels (half-coverage = centre-in). GDI+ scan-converts too, but the two rasterizers will not agree on every edge pixel, so `IsVisible` on a boundary pixel can differ by one.
- **Rectangles skip it.** A path of only rectangles keeps exact floating-point edges and never reaches the rasterizer — deliberately (pinned by `CombiningRectangles_KeepsExactFloatingPointEdges`).
- **Very large regions.** Past 16 megapixels the rasterizer is skipped and the bounding rectangle used — a pathological input, but a silent widening when it happens.

### 2.4 Shaped controls and colour-keyed transparency — what the substrate allows

`Control.Region` drives GTK's shape-combine and `Form.TransparencyKey`/`AllowTransparency` work, within two substrate limits:

- **A shape needs a GDK window.** Lightweight widgets (buttons, labels — anything drawing onto its parent) cannot be shaped; on those `Region` is stored and reported but changes nothing (logged at debug level, not thrown). Forms and container controls own a window and are shaped for real.
- **`TransparencyKey` is not per-pixel.** Emulated case: a form whose `BackColor` *is* the key, so the window background is punched out and only controls remain. A key matching a colour inside a child or a background image leaves those pixels opaque, and keyed areas are not click-through — both would need an input shape recomputed from rendered pixels each paint. `Form.IsTransparencySupported` (no WinForms equivalent) reports whether the screen composites, so an opaque form on a compositor-less X11 session is diagnosable rather than mysterious.

### 2.5 Printing model and `Image.RawFormat`

- **Enum numbering differs** — `PaperKind` (`Custom = 0`, not 256), `PaperSourceKind` (0-based, `Custom = 13`) and `PrinterResolutionKind` (`High = 1`…) do not use the DEVMODE values. Code comparing `RawKind` against Win32 `DMPAPER_*`/`DMBIN_*` constants misreads them.
- **Virtual-device defaults** — with no print system, `PageSettings` defaults to Letter (850×1100), `PaperSourceKind.FormSource`, a 200×200 custom resolution, and a `PrintableArea` of the whole page (no hard margins). Real WinForms reads these from the default printer.
- **`Image.RawFormat` on fresh bitmaps reports `Bmp`, not `MemoryBmp`** — the shim keeps an encoded buffer and defaults `RawFormat` to `Bmp` when there is no source format. Stream-loaded images report their detected format correctly.

- **Printing records the whole document before GTK prints it.** GTK needs the page count up front, so `BeginPrint` is followed by every `QueryPageSettings`/`PrintPage` pair (until `HasMorePages` is false or `Cancel` is set) and the pages are replayed from Cairo recording surfaces; `EndPrint` is raised after GTK has printed. The event order and the page sizes (`PageBounds`, `MarginBounds`, `Graphics.PageUnit = Display`, `DpiX/DpiY = 100`, all in hundredths of an inch) are the WinForms ones, but every page stays in memory until the job ends, and `PrintPage` runs before the print dialog's page range or copies are applied. `Graphics.DpiX/DpiY` is 100 on a print page, not the printer's resolution. The origin is the paper corner (no hard margins), so `HardMarginX/Y` are 0. **Memory:** Cairo snapshots every image a page draws into its recording, so a page that draws a full-page bitmap holds the uncompressed pixels (a Letter page is about 8 MB at 150 dpi, 15 MB at 200 dpi and 34 MB at 300 dpi, 4 bytes per pixel) until the job ends, and the peak is reached before the first page is printed. GTK paginates before it draws, so a lazy per-page `PrintPage` is not possible without raising the handlers twice; disposing a recording after its `draw-page` would not lower that peak and would break the print dialog preview, which draws pages again. A caller that prints large documents has to bound the size of what it draws (the PdfViewerLibrary GTK build budgets the page bitmaps of a job).
- `PrintDocument.Print()` and `PrintDialog.RunPrint` with print-to-file are covered by functional tests (a PDF is exported and its pages counted); `PrinterSettings.PrinterName` is passed to GTK as the print settings' `printer` key (`PrintDialog.CreateGtkPrintSettings`), so a named printer is used instead of the default one. Verified on Windows with "Microsoft Print to PDF" (`PrintToNamedPrinterWindowsTests`: the default printer was another one, and the PDF printer wrote the file). **Gap:** a non-interactive print to that printer is not possible through GTK. The driver's port is `PORTPROMPT:`, so it always shows its own "Save Print Output As" dialog, and the GTK Win32 backend has no output-file setting for a physical printer (an output file exists only for the PDF export action, which `PrintToFile`/`PrintFileName` use). The test answers that dialog through Win32 messages. A printer whose port is a fixed file or a real device prints without any prompt. Printing on Linux/macOS goes through CUPS and is untested here. **Gaps:** the behaviour of GTK for a `PrinterName` that matches no installed printer is untested (WinForms throws `InvalidPrinterException` on `Print()`); and after an interactive `PrintDialog` the printer the user picked is not written back to `PrinterSettings.PrinterName`, as WinForms does. `PrintToNamedPrinterWindowsTests` skips on CI, in a non-interactive session and when the PDF printer is the default one, and closes the driver's dialog on timeout so it cannot hang.

### 2.6 Dock/anchor — a residual pixel artifact

Dock and anchor reproduce WinForms arithmetic (pinned in `LayoutArrangementFunctionalTests` against real `System.Windows.Forms` oracle values). Anchoring is tracked per child (the container size its bounds correspond to) and applied to invisible children too, so a resize made before the first allocation, or while a child is hidden, is already in its bounds when it is shown (`AnchorBaselineFunctionalTests`); only the window-chrome/content-fit growth is deliberately not treated as a resize. Known limits: `Form.Width`/`Height` are minimum size requests on GTK, so a shrink is not honoured (children follow the size the window actually opens at; a Height set before the first allocation on a form designed with `Size` only is compared as requests); a hidden or unmapped control with no size request (an AutoSize label) reports `Width`/`Height` -1 until it is shown, where WinForms reports its preferred size; a `Resize` handler that assigns a child's bounds while a container resize is still being applied re-bases that child to the new size, which can swallow the part of the resize it had not yet received. `SplitContainer` keeps `SplitterDistance` as a WinForms value (the paned's position is that less a legacy 5 px handle offset) and re-applies it on allocation; `Panel1MinSize`/`Panel2MinSize`, `SplitterWidth` defaults and `SplitterIncrement` are not emulated, and after the control is resized the distance follows GTK's rule for the fixed panel. One deviation remains: exact rectangles occasionally leave a filled child a hair larger than its GTK viewport, which can raise a scrollbar WinForms would not show — a one-to-two-pixel artifact, cosmetic, recorded rather than chased. (Separately, the resize *rule* is pinned against oracle values rather than a live resize, because the headless GTK host does not propagate a runtime resize to a modal dialog's allocation; the *wiring* is covered by the dock tests, which run through a real allocation. A display-backed run would close that coverage gap.)

### 2.7 `TableLayoutPanel`/`FlowLayoutPanel` — arranged on screen, positions not surfaced

Measured against real WinForms (oracles: a 2×2 table with `Absolute 60`/`Percent 100` columns and `Absolute 30`/`Percent 100` rows gives `c00=(3,3,54,24) c10=(63,3,134,24) c01=(3,33,54,64) c11=(63,33,134,64)`; a 100-wide `LeftToRight`+`WrapContents` flow of three 40×20 panels gives `a=(3,3) b=(49,3) c=(3,29)`). Both **diverge**, and unlike dock/anchor the divergence is not in the arithmetic but in what reaches the WinForms API. These panels lay out with the native `Gtk.Grid`/`Gtk.FlowBox`, which position children by allocation rather than the `MarginStart`/`MarginTop` that `Control.Left`/`Top` read. So a child is arranged correctly on screen but reports the origin: every table cell reports the same border-offset position with unset size, and flow children report `(0,0)` while keeping their explicit size. Code that reads a child's `Left`/`Top`/`Width` after adding it to one of these panels gets the wrong value. Pinned as the known state by `TableFlowLayoutFunctionalTests`. Closing it means reproducing the table/flow measure-arrange in managed code and pushing margins, as the dock/anchor work did (§2.6) — a dedicated effort, not a patch.

### 2.8 `WebBrowser` — a snapshot of the page, not a live DOM

`WebBrowser`, `HtmlDocument`, `HtmlElement`, `HtmlWindow`, `HtmlHistory` and the collections are present and driving a real engine: WebKitGTK 6.0 on Linux and macOS, and the Microsoft Edge WebView2 runtime on Windows through the `Gtk.Windows.Forms.WebView2` companion package. Where neither is installed the control still constructs, lays out and raises its navigation events, showing a localised message naming what to install — an application's state machine keeps running instead of the constructor throwing.

Real WinForms hosted Internet Explorer **in process**, so an `HtmlElement` getter read the live DOM and `InvokeMember` returned what the method produced. Both engines here run the page in a separate process, and there is no way to read it synchronously without spinning a nested main loop on the UI thread. The consequences, in the order they will bite:

- **`InvokeMember` and `InvokeScript` return `null`.** They post the call and do not wait. This is the sharpest edge. `Gtk.Windows.Extensions` carries `InvokeScriptAsync`, `InvokeMemberAsync` and `GetDocumentTextAsync`, which do return the value.
- **Getters read a cached snapshot.** It is pulled when a load finishes, and before `DocumentCompleted` is raised, so `Document` is usable in that handler. A change the page then makes to itself is invisible until `RefreshDomAsync` (also in `Gtk.Windows.Extensions`). Setters update the cache immediately and post the real change, so a value written through a setter reads back at once.
- **The members needing an in-process object throw** `NotSupportedException` naming the process split, rather than returning `null`: `HtmlDocument.DomDocument`, `HtmlElement.DomElement`, `HtmlWindow.DomWindow`, `HtmlHistory.DomHistory`.
- **One control hosts one view.** `HtmlWindow.Open`/`OpenNew`/`Close`/`MoveTo`/`ResizeTo` throw rather than silently navigating the current window somewhere the caller did not ask for, which is what mono did. Handle `WebBrowser.NewWindow` and host a second `WebBrowser`. `HtmlWindow.Frames` is empty for the same reason the snapshot stops at the main frame: a cross-origin frame cannot be walked from the page's own script.
- **`GetElementFromPoint` is computed from cached geometry**, not from the engine's hit test, so it approximates `document.elementFromPoint` and can be stale.
- **`GoHome`/`GoSearch` go to `about:blank`** unless an application sets `WebBrowserDefaults.HomeUrl`/`SearchUrl` (`Gtk.Windows.Extensions`). WinForms reads Internet Explorer's registry settings, which a cross-platform library cannot.
- **`EncryptionLevel` is coarse.** Neither engine reports a cipher strength: TLS with a clean certificate reports `Bit128`, a flagged certificate `Mixed`, plain HTTP `Insecure`.
- **`Refresh(WebBrowserRefreshOption)` has two modes, not four.** `Completely` bypasses every cache; the other three revalidate.
- **Windows only — airspace.** GTK 4 gives a window handle only to toplevels, so the WebView2 browser is a child window of the *form*, positioned over the control's area. It paints above all GTK content in that window: overlapping widgets, popovers, menus and window opacity do **not** clip it. There is no fix short of compositing the page into a GTK texture on every frame.
- **Windows only — no incremental progress.** WebView2 reports no load percentage, so `ProgressChanged` fires 0 at the start and 100 at the end rather than counting up.
- **`ShowPageSetupDialog`, `ShowPrintPreviewDialog`, `ShowPropertiesDialog`, `ShowSaveAsDialog` throw — except on the Internet Explorer backend.** WebKitGTK and WebView2 expose no separate dialogs; `Print`/`ShowPrintDialog` reach the page's own print path. The `Gtk.Windows.Forms.InternetExplorer` backend does implement all of them through `IWebBrowser2.ExecWB`, so they work when that backend is in use.
- **The ActiveX-shaped surface is inert.** `ActiveXInstance`, `AttachInterfaces`, `CreateSink`, `DetachInterfaces`, `DetachSink`, `CreateWebBrowserSiteBase` and `WebBrowserSiteBase` exist for source compatibility and throw `NotSupportedException`; there is no ActiveX control here. (This is the control's own COM surface; it is unrelated to the Internet Explorer *backend*, which hosts a real ActiveX control internally.)

### Internet Explorer (Trident) backend — `Gtk.Windows.Forms.InternetExplorer`

An opt-in Windows-only backend that hosts the legacy `SHDocVw.WebBrowser` ActiveX control. It registers below WebView2 (priority 75), so WebView2 is still preferred when installed. Internet Explorer is end of life; use it only for legacy intranet content that requires Trident. Its specific deviations:

- **Windows only — airspace.** Same as WebView2: the control is in-place activated into a child window of the *form* positioned over the control's area, so it paints above all GTK content in that window and is not clipped by overlapping widgets, popovers, menus or opacity.
- **Delegated DOM events are not delivered.** `HtmlDocument`/`HtmlElement` reads, mutations and `InvokeScript` work (the DOM bridge is pulled through MSHTML), but the bridge's delegated element events are dropped: Trident offers no host callback channel without an `IDocHostUIHandler.GetExternal` sink, which this backend does not install.
- **IE7 quirks by default, raised to IE11.** An embedded WebBrowser control renders as IE7 unless told otherwise; the backend writes `FEATURE_BROWSER_EMULATION = 11001` for the host executable under `HKEY_CURRENT_USER` on first use (no admin rights) so pages render as IE11.
- **MTA host — events on the apartment thread.** When the application's GTK loop runs on an MTA thread, the control is hosted on a dedicated STA thread and its `WebBrowser` events are raised on that thread rather than the GTK thread; an application that handles them must marshal to the UI thread itself. The usual `[STAThread]` WinForms host is unaffected — the control then lives directly on the GTK thread.
- **`EncryptionLevel` is coarser still.** Trident reports a security zone, not a cipher strength: `https` is reported as `Bit128` and everything else as `Insecure`.

---

### 2.9 Members added for PdfViewerLibrary, and where they differ

Each member was checked against real WinForms (net10.0-windows); the differences that remain are:

- **`ControlPaint.DrawReversibleFrame(Rectangle, Color, FrameStyle)` is a no-op.** WinForms XORs the frame onto the desktop; GTK 4 has no screen device context and Wayland forbids drawing outside the window. Draw the rubber band in the control's `Paint` handler instead.
- **`TreeView.NodeMouseClick` is raised on mouse press, not release.** GTK's tree view claims the pointer sequence when the button goes down and cancels any gesture next to it, so a release is never seen. Coordinates are tree-view client coordinates.
- **`ListView.DrawItem` draws into the item's own cell.** `DrawListViewItemEventArgs.Bounds` is `(0, 0, width, height)` in item-local coordinates, not in list-view client coordinates. The cell is `TileSize` in `View.Tile`. `DrawListViewColumnHeader` and `DrawSubItem` are not raised.
- **`Form.ParentForm` keeps its older meaning (the owner form).** `ContainerControl.ParentForm` (the form the control sits on, as in WinForms) is public; `Form` hides it with its own owner-based property, so `((ContainerControl)form).ParentForm` and `form.ParentForm` can differ.
- **`Form.AutoScaleBaseSize` is stored and read back but does not trigger scaling**, like `AutoScaleDimensions` (this library never applies auto-scaling implicitly, see the note in `ContainerControl`).
- **`ScrollBar`**: `Scroll` is raised only for changes the user (or code writing to `Adjustment`) makes, never for a write to `Value`, as in WinForms. The GTK adjustment is `Lower = Minimum`, `Upper = Maximum + 1`, `PageSize = LargeChange`, so the thumb stops at `Maximum - LargeChange + 1` while `Value` itself may still be set up to `Maximum`.
- **A mouse button held inside a control** keeps `MouseMove`/`MouseUp` flowing to it, with unclipped client coordinates, through GTK's implicit pointer grab. The grab is GTK's behaviour and no test can inject a pointer into a test display, so it is covered by the control-side handlers only. `Click` is not raised when the button is released outside the control.
- **Custom-painted controls**: a bare `Control` (or any subclass that does not bring its own widget) is now backed by the same widget as `Panel`, so it receives `OnPaint`/`Paint` and can host children; `UserControl.Paint` is the inherited event.
- **The one-time GTK initialization can run on a thread that is not an STA (fixed).** On Windows GDK needs a single-threaded apartment (`OleInitialize`); on the MTA main thread of a console application or on a pool thread `gtk_init` used to kill the host ("OleInitialize failed", or a hang). `Application.Init` (also run by the `Application` static constructor, so touching `Application` is enough) now goes through `Gtk.Drawing`'s internal `GtkRuntime.EnsureInitialized()`: on an STA thread, or off Windows, it initializes in place; on any other Windows thread it marshals `gtk_init` to a dedicated STA background thread that stays alive for the process and pumps its window messages (GDK's display-change and IME windows live on that thread, and a parked thread leaves broadcasts and `WM_QUERYENDSESSION` unanswered). The rest of `Application.Init` (the `Gtk.Application`, CSS) runs on the calling thread. What this does not do: widgets and the main loop still belong to an STA thread that runs `Application.Run`; a consumer that created its own pumping STA thread first (as PdfViewerLibrary's `EngineBitmaps.EnsureInitialized` does) is unaffected, because the display then already exists and the call returns at once, so that workaround is harmless but no longer needed. `SystemIcons` still draws placeholder icons on an MTA thread. An application that runs a GTK main loop should make its first `Application.Init` call on that STA thread (the thread that runs `Application.Run`): the display and its window-message pump then belong to the thread that owns the widgets, and the dedicated helper thread is not involved. Covered by `ApplicationInitThreadFunctionalTests` (child process, test-framework pre-initialization off). **Application id and instances (fixed).** The `GApplication` id used to be the same for every application built on the layer (`Gtk.Windows.Forms`), so a second process timed out in `Application.Register`. It is now derived from the entry assembly name (sanitized to a valid id: elements of letters, digits, `_` and `-`, none starting with a digit, at least two elements; `Gtk.Windows.Forms` when there is no entry assembly), and the application is created with `NonUnique`, so it never claims the id on the session bus and any number of instances of the same application run side by side, as WinForms allows. Overrides: `GTK_WINFORMS_APPLICATION_ID` sets the id, `GTK_WINFORMS_APPLICATION_UNIQUE=1` drops `NonUnique` (a second instance then registers as a remote of the first). The public opt-in is `Application.UniqueApplication` (default `false`; set it before the first `Application.Init`, afterwards a change throws `InvalidOperationException`). An over-long name is shortened per element (120 characters) and trailing elements are dropped, never below two elements, so the id stays valid; empty, dot-only and non-ASCII names are covered by `LayerWave7FunctionalTests`. Every non-ASCII character becomes `_`, so two different fully non-ASCII application names get the same id; that is harmless with the default `NonUnique`, but with `UniqueApplication = true` they would be treated as the same application (set `GTK_WINFORMS_APPLICATION_ID` to tell them apart). Covered by `ApplicationInitThreadFunctionalTests.TwoProcessesOfTheSameApplication_CanStartConcurrently`.
- **macOS: the first `Application.Init` must come from the process main thread.** AppKit allows the UI only on the main thread and aborts the process (`NSInternalInconsistencyException`, "setting the main menu on a non-main thread") when GTK starts on any other thread. Unlike Windows there is no thread the layer can move the start-up to before GTK exists, so a thread-pool or worker-thread first call is unsupported there (`ApplicationInitThreadFunctionalTests` skips that case on macOS).

### 2.10 Behaviour changes for PdfViewerLibrary (Phase 4), and what remains

- **Creating an `Image` no longer initializes GTK.** It used to call `Gtk.Application.Init()` in a static constructor, which on Windows aborts the process ("OleInitialize failed") when the first image is created off an STA thread, and which also installed a `GLibSynchronizationContext` on that thread as a side effect. Images, bitmaps and graphics only need gdk-pixbuf and Cairo. `SystemIcons` initializes GTK itself when the thread can host it (any thread off Windows, an STA thread on Windows); on a Windows MTA thread it draws its placeholder icons instead of themed ones. Code that relied on the first `Image` having initialized GTK must call `Application.Init()` (or create a `Form`/`Control`) itself.
- **Images are decoded through one helper.** BMP and ICO data (which the Windows GtkSharp4 runtime cannot load) is decoded by the managed codecs first; nothing calls `new Gdk.Pixbuf(image.PixbufData)` any more. `Image.PixbufData` still returns the raw BMP/ICO bytes.
- **`PaddingConverter` parses the `l, t, r, b` form only**, as WinForms does: a single value ("5") throws `ArgumentException`.
- **`OnXxx` accessibility.** `Control.OnClick`, `Binding.OnBindingComplete`, `LinkLabel.OnLinkClicked`, `TabControl.OnDrawItem` and `UserControl.OnLoad` are `protected virtual` as in WinForms (internal `Raise...` helpers exist for the library and its tests). Still different from WinForms, in the permissive-to-narrow direction: `SplitContainer.OnSplitterMoved` and `OnSplitterMoving` are `protected virtual` (public in the net10.0 WinForms reference), `FileDialog.OnFileOk` and `PropertyGrid.OnComComponentNameChanged` are `protected virtual` (non-virtual there), and `Control.OnEnter`, `Control.OnLeave`, `DataGridView.OnRowPrePaint`/`OnRowPostPaint`, `ToolStripItem.OnLayout`, `TreeView.OnBeforeCollapse`/`OnAfterCollapse` are `protected virtual` (`protected internal` there, which is the same for code outside the assembly).

Found while hosting `PdfViewerControl` and `PageViewer` (Phase 4, steps 1 and 2); fixed unless listed here as a deviation:

- **`Resize`, `SizeChanged` and `ClientSizeChanged` come from the layout pass.** GTK has no per-widget size signal, so they are raised when the dock/anchor pass changes a control's size, after the children of a container are laid out (as `OnResize` does in WinForms). Nested containers are allocated over several frames, so a handler on an outer container can still see an inner control at its old size; hook the inner control's own `Resize` when that matters. The first size seen is recorded, not reported.
- **`ClientSize` of a shown form resizes the window** (grow and shrink). `Width`/`Height` of a shown form still only grow it: GTK 4 ignores a smaller default size once the window is mapped.
- **`UserControl.Paint` is raised below the child widgets**, so docked children (scroll bars) are not painted over. `Paint` on other containers is unchanged.
- **`ScrollBar` has no default size** (WinForms: 17 x 80 / 80 x 17): a bar that is docked without a size has zero thickness.
- **`ToolStripTextBox.TextBox` does not exist**: the item is not backed by a `TextBox`. `KeyDown`/`KeyPress` are raised from its entry instead.
- **`TableLayoutSettings` is an empty stub.** Its converter accepts the designer text and returns an empty instance, so a form that stores one in a `.resx` loads, but the table layout it describes is not applied.
- **One-pixel lines and rectangles are drawn on pixel centres only for odd pen widths** and only when smoothing is off; even widths are untouched.
- **`ListViewItem.Bounds` is known only for an owner-drawn item** (the bounds of its cell in the list view); other items report `Rectangle.Empty`.
- **`FormStartPosition.CenterScreen` is a no-op on Wayland** (the X11 path was taken on a Wayland display and crashed the process); X11, Win32 and macOS are unchanged.
- **A docked status strip reports `Bounds` one pixel off** from WinForms.

Found while running the forms, the color controls and the dialogs (Phase 4, steps 3 to 5); fixed unless listed as a deviation:

- **`Control.Invoke`/`BeginInvoke` of an `EventHandler` without arguments** passes the control and `EventArgs.Empty`, as WinForms does.
- **`RadioButton.CheckedChanged` is raised for both buttons of a group.** GTK unchecks the previously checked button before it checks the new one, so a handler that reads the group sees the old button unchecked first; WinForms raises the unchecking event after the check.
- **`Control.Font` is never null**: the ambient font of the parent or the default font. `FontChanged` is not propagated to children when the parent font changes.
- **`ClientSize` of a control that is not a form equals its `Size`** (no non-client area), and assigning it resizes the control.
- **`Resize`/`SizeChanged` are raised synchronously, once per change, when `Width`, `Height` or `Size` is assigned**; the layout pass raises them for the other changes.
- **A modal form ends when `DialogResult` is assigned**, and `Show(owner)` takes the form of a control passed as owner.
- **`ControlPaint.DrawBorder3D` without sides draws the four edges** and leaves the interior alone.
- **`PrintDocument.Print()` honours `PrinterSettings.PrintToFile`**: it writes a PDF (the PrintOperation export action) to `PrintFileName`, whatever the extension; GTK appends nothing, but the content is always PDF, not the printer's native format.

Found while hosting `PdfViewerControl` (listed as open layer gaps in the cross-platform plan) and fixed in the layer, each with a functional test in `LayerGapsFunctionalTests` / `LayerGapsTextBoxApiFunctionalTests` and the expected values checked against real WinForms on net10.0-windows:

- **`ListBox.SelectedItems` and `SelectedIndices` no longer recurse.** The getters built a collection by calling `Add` for each selected item, which assigned `SelectedIndex`, which read `SelectedItems` again, until the stack overflowed (a process crash, not an exception) as soon as one item was selected. The collections now read the selection of the GTK rows directly (live, not a snapshot) and work for single and multiple selection. `SelectedIndex = -1` clears the selection, and `SelectedItem = x` selects the row (it only set a flag before; in `MultiSimple` and `MultiExtended` it adds to the selection, as in WinForms). A ListBox shown on a form has no selection until one is made, as in WinForms: GTK selected the first row when the form's mapping moved the initial focus into it, so the layer remembers the selected rows (by row, so inserting or removing items does not shift them) and restores them around that focus move (no `SelectedIndexChanged`); a selection made before or after `Show` is kept. **Gap:** only that initial focus seed is covered. Later focus entry (the user tabbing into the ListBox, `Control.Focus()`, `ActiveControl`) still goes through GTK's list box focus handler, which selects the focused row, where WinForms keeps -1. `CheckedListBox.SelectedItems` was not affected.
- **`CheckBox.CheckedChanged` and `CheckStateChanged` are raised whether or not the control is visible**, as in WinForms (they were raised only while the widget was visible, so a handler never heard a change made before the form was shown). They go through `OnCheckedChanged`/`OnCheckStateChanged`, so overrides see them. `Indeterminate` counts as checked: `Checked` is true and `CheckedChanged` is not raised for a change between `Checked` and `Indeterminate`. `RadioButton.CheckedChanged` was already unconditional.
- **`Control.Cursor` follows WinForms**: the control's own cursor, else `DefaultCursor`, else the parent's cursor, else `Cursors.Default`; it is never null. `CursorChanged` is raised when the resulting cursor changes (not for an equal assignment) and reaches the children (`OnParentCursorChanged`). `ResetCursor()` assigns `null`, so the control inherits again. **`UseWaitCursor` shows the wait cursor**, checked against WinForms: setting it applies `Cursors.WaitCursor` to the control and, recursively, to the children it has at that moment (not to children added later, as in WinForms), `Cursor` returns `Cursors.WaitCursor` while it is set (and the previous cursor again after it is cleared), and `CursorChanged` is not raised. It is applied to the GTK widget when the control is realized if it was set earlier.
- **`TextBox.MaxLength` limits user input only.** A programmatic `Text` (also `Lines`, and lowering `MaxLength` below the current length) is kept whole, as in WinForms; it used to be cut to `MaxLength` (the GTK entry limit and, for a multiline box, an explicit truncation). The limit is enforced after the edit: the part of an insertion that does not fit is removed again and `TextChanged` is raised once, for the final text; text that is already over the limit is left alone and refuses further insertion. `MaxLength` defaults to 32767 as in WinForms (0 means no limit for the user, a negative value throws `ArgumentOutOfRangeException`; this applies to a multiline box and to `MaskedTextBox` too). `AppendText`, `SelectedText` and `InsertTextAtCursor` are not limited either, as in WinForms (checked: `SelectedText` in the middle of `abc` with `MaxLength` 4 gives `aXYbc`); the excess of an insertion is found by comparing with the previous text, not from the caret.
- **`TextBox.UseSystemPasswordChar` and `AcceptsReturn` exist.** `UseSystemPasswordChar` masks the single-line text with the bullet character and takes precedence over `PasswordChar`, which keeps its own value (default `'\0'`, no mask; it used to return the GTK invisible character). A multiline box is never masked, as in WinForms. `AcceptsReturn` (default false): in a multiline box ENTER presses the form's `AcceptButton` unless `AcceptsReturn` is true, otherwise (or with no accept button) the text view inserts the new line. On a single-line box the property is stored and has no effect, as in WinForms. The key path is tested by emitting `key-pressed` on the text view's capture-phase key controller (`TextBox.EnterKeyController`, `LayerWave7FunctionalTests`); a real keystroke from the window system is not injected, because the only injection path, `SendKeys`, goes through the OS keyboard queue and needs a focused, visible window, which a headless test run does not have.

## 3. Open — not yet measured against WinForms

Genuinely unfinished, distinct from the deliberate deviations above.

- **Event ordering is not pinned.** The common lifecycles (show, resize, click, focus change, close) have a defined WinForms order that is invisible to the API diff and to a reading pass; it has not been asserted here.
- **The property browser beyond its contract.** Its throw sites and three value-flow defects are closed, but category grouping, sorting, expansion and value-editor selection are only lightly exercised. Treat as under-tested rather than verified.

---

## 4. Priority order

Ranked by (damage × frequency) ÷ effort.

**P1 — measurement, not code.** Behavioural divergence is the largest remaining unknown, but it is now partly charted (anchor/dock measured and fixed).

1. Reproduce `TableLayoutPanel`/`FlowLayoutPanel` measure-arrange in managed code so child positions reach the WinForms API — the divergence is now measured (§2.7); this is the fix, and it is the same shape of work as the dock/anchor arithmetic.
2. Pin event *order* for the common lifecycles (§3).
3. Exercise the property browser past its contract — grouping, sorting, expansion, editor selection (§3).
4. Re-run the layout suite on a display-backed host where a live resize propagates (§2.6).

**P2 — recorded deviations worth revisiting if they bite**

5. Per-pixel `TransparencyKey` and click-through on keyed areas (§2.4).
6. `Control.Region` on windowless widgets (§2.4) — would mean hosting them in a windowed GTK container.
7. Scan-conversion edge agreement with GDI+ (§2.3).

**P3 — accepted, reopen only with a reason**

8. `CreateGraphics` immediate-mode semantics (§2.1), EMF/WMF metafiles (§1), the Win32 message pump and what depends on it (§1), the printing enum numbering and virtual-device defaults (§2.5).

---

## 5. What this review does not cover

Stated so the gaps in the gap analysis are visible.

- **Behavioural divergence is the dominant unmeasured risk.** Layout drift, event ordering and focus/tab-order are invisible to source reading. This limit was demonstrated, not asserted: several past fixes (unraised `HandleCreated`/`HandleDestroyed`, one-member `AccessibleRole`, `Padding.Horizontal` = `Right − Left`, the three property-browser defects, the dock/anchor collapse) were found only by *writing tests*. Wrong-but-plausible code is invisible to a reading pass in a way that missing code is not.
- **The property browser beyond its contract** (§3) is under-tested.
- **`Gtk.Windows.FormsDesigner`** and the ResX/designer round-trip are out of scope here.
- **Per-member API-surface diffing** is handled by [API-COMPLETENESS.md](API-COMPLETENESS.md) and the re-runnable tool in [api-diff/](api-diff/), strictly more complete than this document at the type/member level.
