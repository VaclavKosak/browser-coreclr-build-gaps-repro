# browser-wasm CoreCLR build gaps: repros

Small standalone apps that show two gaps in the browser-wasm build targets for CoreCLR, the only browser runtime for `net12.0`:

| Folder | Shows | Issue |
|---|---|---|
| [`jslib/`](jslib/) | An emscripten JS library that a package contributes the way the Mono link expects (`<Content Kind="js-library" />`, or a target hooked on `_BrowserWasmWriteRspForLinking`) never reaches the CoreCLR link: `undefined symbol: js_answer`. No third-party package. | `https://github.com/dotnet/runtime/issues/138764` |
| [`skia/`](skia/) | The same gap with a real package: SkiaSharp 4.157.0 fails to link on CoreCLR with `undefined symbol: emwgpuDelete`. | `https://github.com/dotnet/runtime/issues/138764` |
| [`ignored-props/`](ignored-props/) | `WasmEnableThreads=true` and `RunAOTCompilation=true` build without any message on CoreCLR, and neither has the effect it has on Mono. | `https://github.com/dotnet/runtime/issues/138765` |

## Requirements

- .NET 12 nightly SDK, `12.0.100-alpha.1.26604.104` or later, with the `wasm-tools` workload (`dotnet workload install wasm-tools`).
- Optional, for the Mono comparison: .NET 11 SDK `11.0.100` with the `wasm-tools` workload. Run the `-p:Tfm=net11.0` commands with this SDK's `dotnet`.
- Node.js 18 or later, to serve the published app (`serve.mjs`, no dependencies).
- A Chromium-based browser.

`nuget.config` clears all other package sources and uses nuget.org plus the public `dotnet12` feed.

## How to run

Run the commands in the app folder. Each `-o out/<name>` folder is one published app. Serve it and open `http://localhost:8080/`:

```bash
node ../serve.mjs out/<name>/wwwroot 8080
```

`serve.mjs` sends `Cross-Origin-Opener-Policy: same-origin` and `Cross-Origin-Embedder-Policy: require-corp` (needed for the multithreaded Mono build). Each app prints its result on the page and in the browser console.

`Directory.Build.props` gives every combination of the switches (`Tfm`, `UseMonoRuntime`, `FakePkgMode`, `UseWorkaround`, `WasmEnableThreads`, `RunAOTCompilation`) its own `bin/` and `obj/` folder. The commands can run in any order without deleting `bin`/`obj`.

## 1. `jslib/`: JS library from a "package" is not linked

`fakepkg/buildTransitive/FakePkg.targets` stands in for a package's `buildTransitive` targets. `JsLib.csproj` imports it, the same way NuGet imports a package's targets. It adds:

- `native/answer.c` as a `NativeFileReference`: `extern int js_answer(void); int native_answer(void) { return js_answer() + 1; }`
- `fakepkg/buildTransitive/answer.lib.js`, an emscripten JS library, `addToLibrary({ js_answer: function () { return 42; } });`. `-p:FakePkgMode=` selects how:
  - `hook` (default): a target with `BeforeTargets="_BrowserWasmWriteRspForLinking"` adds `<Content Include="answer.lib.js" Kind="js-library" />`. SkiaSharp does this.
  - `content`: the same `Content` item, static.
  - `extra`: `<WasmExtraJSFile Include="answer.lib.js" Kind="js-library" />`.

`Program.cs` calls `[LibraryImport("answer")] native_answer()` and expects `43`.

```bash
cd jslib
# .NET 12 nightly SDK (CoreCLR)
dotnet publish -c Release -o out/net12-hook
dotnet publish -c Release -o out/net12-content -p:FakePkgMode=content
dotnet publish -c Release -o out/net12-extra   -p:FakePkgMode=extra
# .NET 11 SDK 11.0.100: Mono (default for net11.0), and CoreCLR opt-in
dotnet publish -c Release -o out/net11-mono-hook    -p:Tfm=net11.0
dotnet publish -c Release -o out/net11-mono-content -p:Tfm=net11.0 -p:FakePkgMode=content
dotnet publish -c Release -o out/net11-mono-extra   -p:Tfm=net11.0 -p:FakePkgMode=extra
dotnet publish -c Release -o out/net11-clr-hook   -p:Tfm=net11.0 -p:UseMonoRuntime=false
```

**Expected:** every variant that works on Mono also links on CoreCLR, and the page shows `OK .NET … ; native_answer()=43`.

**Actual:**

| `FakePkgMode` | net11.0 Mono | net11.0 `UseMonoRuntime=false` | net12.0 (CoreCLR) |
|---|---|---|---|
| `hook` | links; `native_answer()=43` | link error | link error |
| `content` | links; `native_answer()=43` | link error | link error |
| `extra` | link error (Mono does not read `WasmExtraJSFile`) | links; `native_answer()=43` | links; `native_answer()=43` |

No single item works on both runtimes. On net12 in `hook` mode, the build log has no `FakePkg: _FakePkgAddJsLibrary ran` line: the target the hook is attached to does not exist on the CoreCLR path, and MSBuild skips the hook without a message. On net11 Mono the line is there.

net12 error (`hook` and `content`):

```
wasm-ld : error : …\jslib\obj\net12.0\Release\net12.0\wasm\for-publish\answer.o: undefined symbol: js_answer
…\packs\Microsoft.NET.Runtime.WebAssembly.Sdk\12.0.0-alpha.1.26604.104\Sdk\BrowserWasmApp.CoreCLR.targets(1027,5): error MSB3073: The command ""…\emcc" -fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0 -msimd128 "@…\jslib\obj\net12.0\Release\net12.0\wasm\for-publish\emcc-link.rsp"" exited with code 1.
```

net11 `UseMonoRuntime=false` gives the same `wasm-ld` error at `BrowserWasmApp.CoreCLR.targets(852,5)` (WebAssembly SDK 11.0.0). net11 Mono with `extra`:

```
wasm-ld : error : …\emscripten_temp_…\answer.o: undefined symbol: js_answer
…\packs\Microsoft.NET.Runtime.WebAssembly.Sdk\11.0.0\Sdk\BrowserWasmApp.targets(410,5): error : Use '-p:WasmAllowUndefinedSymbols=true' to allow undefined symbols
```

## 2. `skia/`: SkiaSharp 4.157.0 does not link on CoreCLR

`SkiaRepro.csproj` references `SkiaSharp` and `SkiaSharp.NativeAssets.WebAssembly` 4.157.0. `Program.cs` draws a circle into a 64x64 `SKBitmap` and encodes it as PNG (the page shows the image). `Zip.cs` round-trips data through `ZipArchive`, because SkiaSharp also reorders `libSkiaSharp.a` in the native link (dotnet/runtime#109289).

SkiaSharp's `buildTransitive/SkiaSharp.targets` adds four emdawnwebgpu `library_webgpu*.js` files as `<Content Kind="js-library" />`, in a target with `BeforeTargets="_BrowserWasmWriteRspForLinking"`: the `hook` case of `jslib/`.

`-p:UseWorkaround=true` adds the same four files as `WasmExtraJSFile` items, in the same order. The order matters. If `library_webgpu.js` comes first, which is what a `library_webgpu*.js` glob gives, emscripten fails with `ReferenceError: __HAVE_EMDAWNWEBGPU_STRUCT_INFO is not defined`. `$(NuGetPackageRoot)` may lack the trailing slash (for example when `NUGET_PACKAGES` is set without one), so the project wraps it in `EnsureTrailingSlash`.

```bash
cd skia
# .NET 12 nightly SDK
dotnet publish -c Release -o out/net12
dotnet publish -c Release -o out/net12-wa -p:UseWorkaround=true
# .NET 11 SDK 11.0.100
dotnet publish -c Release -o out/net11-mono -p:Tfm=net11.0
dotnet publish -c Release -o out/net11-clr  -p:Tfm=net11.0 -p:UseMonoRuntime=false
```

**Expected:** every variant links, and the page shows `OK .NET …; SkiaSharp 64x64 center=#ffff4500 png=1065 bytes; zip=1192 roundtrip=equal`.

**Actual:**

| Variant | Result |
|---|---|
| net12.0 | link error (below) |
| net12.0 + `UseWorkaround=true` | links; `OK .NET 12.0.0-alpha.1.26604.104; SkiaSharp 64x64 center=#ffff4500 png=1065 bytes; zip=1192 roundtrip=equal` |
| net11.0 Mono | links; `OK .NET 11.0.0; SkiaSharp 64x64 center=#ffff4500 png=1065 bytes; zip=1192 roundtrip=equal` |
| net11.0 `UseMonoRuntime=false` | same link error, at `BrowserWasmApp.CoreCLR.targets(852,5)` |

```
wasm-ld : error : …\skiasharp.nativeassets.webassembly\4.157.0\buildTransitive\netstandard1.0\libSkiaSharp.a\6.0.2\st,simd\libSkiaSharp.a(libemdawnwebgpu.webgpu.o): undefined symbol: emwgpuDelete
…\packs\Microsoft.NET.Runtime.WebAssembly.Sdk\12.0.0-alpha.1.26604.104\Sdk\BrowserWasmApp.CoreCLR.targets(1027,5): error MSB3073: The command ""…\emcc" -fwasm-exceptions -sWASM_LEGACY_EXCEPTIONS=0 -msimd128 "@…\skia\obj\net12.0\Release\net12.0\wasm\for-publish\emcc-link.rsp"" exited with code 1.
```

## 3. `ignored-props/`: Mono-only properties are accepted without a message

An empty app. `Program.cs` prints `RuntimeFeature.IsMultithreadingSupported`, `Environment.ProcessorCount` and the result of `new Thread(() => { }).Start()`. The page shows the same line.

```bash
cd ignored-props
# .NET 12 nightly SDK
dotnet publish -c Release -o out/net12-base
dotnet publish -c Release -o out/net12-mt  -p:WasmEnableThreads=true
dotnet publish -c Release -o out/net12-aot -p:RunAOTCompilation=true
# .NET 11 SDK 11.0.100 (Mono), for comparison
dotnet publish -c Release -o out/net11-base -p:Tfm=net11.0
dotnet publish -c Release -o out/net11-mt   -p:Tfm=net11.0 -p:WasmEnableThreads=true
dotnet publish -c Release -o out/net11-aot  -p:Tfm=net11.0 -p:RunAOTCompilation=true
```

Then compare the size of `out/<name>/wwwroot/_framework/dotnet.native.*.wasm` (the exact sizes below can differ with other SDK builds) and serve each folder.

**Expected:** on net12 each property either works, or the build says that it is not supported.

**Actual:** all six publishes succeed with no warning.

| Variant | `dotnet.native.*.wasm` | Page |
|---|---|---|
| net12 base | 4,244,483 bytes | `IsMultithreadingSupported=False`, `ProcessorCount=1`, `Thread.Start`: `System.PlatformNotSupportedException` |
| net12 `WasmEnableThreads=true` | 4,244,483 bytes, **identical** to base | `IsMultithreadingSupported=True`, `ProcessorCount=1`, `Thread.Start`: `System.PlatformNotSupportedException` |
| net12 `RunAOTCompilation=true` | 4,244,483 bytes, **identical** to base | same as base |
| net11 Mono base | 3,012,088 bytes | `IsMultithreadingSupported=False`, `ProcessorCount=1`, `System.PlatformNotSupportedException` |
| net11 Mono `WasmEnableThreads=true` | 3,110,433 bytes | `IsMultithreadingSupported=True`, `ProcessorCount=` the browser's `navigator.hardwareConcurrency`, `Thread.Start`: `started` |
| net11 Mono `RunAOTCompilation=true` | 7,565,195 bytes (AOT code) | same as base |

- With `WasmEnableThreads=true` on net12, the native runtime is the same single-threaded build (the link has no `-pthread`), but the boot config in `dotnet.js` sets `System.Runtime.CompilerServices.RuntimeFeature.IsMultithreadingSupported` to `true`. Code that checks `RuntimeFeature.IsMultithreadingSupported` takes the multithreaded path and then gets `PlatformNotSupportedException`.
- With `RunAOTCompilation=true` on net12, nothing is precompiled. The only change in the published files is the boot config in `dotnet.js` (all assemblies are listed under `coreAssembly`) and the app assembly.

## Versions used

| Item | Version |
|---|---|
| .NET 12 SDK | `12.0.100-alpha.1.26604.104`, `wasm-tools` workload: `Microsoft.NET.Runtime.WebAssembly.Sdk` and runtime pack `12.0.0-alpha.1.26604.104`, emscripten 6.0.2 pack `12.0.0-alpha.1.26575.1` |
| .NET 11 SDK | `11.0.100`, `wasm-tools` workload, WebAssembly SDK `11.0.0` |
| SkiaSharp | `SkiaSharp` and `SkiaSharp.NativeAssets.WebAssembly` 4.157.0 |
| OS / browser | Windows 11 x64, Chrome (headless), Node.js 25 |

Only Windows was tested.

## License

MIT, see [LICENSE](LICENSE).
