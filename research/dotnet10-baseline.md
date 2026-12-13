# .NET 10 baseline measurements

Ticket: #178 (map #170). Commit measured: 164a023 on `main`.

## Machine

- Intel Core Ultra 7 255H, 10 logical CPUs, Linux (Omarchy).
- SDK 11.0.101 builds the `net10.0` TFM. No 10.0.x SDK is installed. CI uses `10.0.x`.
- Runtime 10.0.14. The SDK resolves the implicit 10.0.16 packs (`Microsoft.NET.ILLink.Tasks`, `Microsoft.NET.Sdk.WebAssembly.Pack`).
- Chrome headless (`google-chrome-stable`), Node 26.

## Results

| Metric | .NET 10 value |
| --- | --- |
| WASM payload, published `_framework`, uncompressed | 12,830,336 B (56 files) |
| WASM payload, published `_framework`, Brotli | 3,807,833 B |
| WASM payload, published `_framework`, gzip | 4,858,337 B |
| First render, published Release build, cold cache | median 539 ms (517-566, 7 runs), 74 requests, 4,216 KiB transferred |
| First render, `scripts/preview.sh` (Debug), cold cache | median 755 ms (740-780, 7 runs), 235 requests, 35,330 KiB transferred |
| `dotnet test --no-build` | 784 tests pass; 20.5 s median (19.7, 20.5, 21.8) |

The `_framework` totals include all three ICU files. A browser loads only one. The CJK file (248,840 B Brotli) and the no-CJK file (222,250 B Brotli) are not loaded for `en`.

Largest Brotli files: `dotnet.native.wasm` 976,857 B, `System.Private.CoreLib` 627,651 B, `MudBlazor` 332,555 B, `Headroom.Client` 168,806 B.

## Method

Repeat every step on the same machine. Change only the TFM, the SDK and the packages.

1. Payload size:
   ```bash
   dotnet publish src/Headroom -c Release -o $OUT
   cd $OUT/wwwroot/_framework
   du -cb $(ls | grep -vE '\.(br|gz)$') | tail -1   # uncompressed
   du -cb *.br | tail -1                             # Brotli
   du -cb *.gz | tail -1                             # gzip
   ```
2. First render. "First render" is the time from navigation start until `.mud-layout` (the WASM `MainLayout`) is in the DOM. The page has no prerendering, so this is the first visible app render.
   1. Start `scripts/preview.sh` and wait for "Application started". It seeds the demo data.
   2. Run `node research/ttfr.mjs http://localhost:5002 7` for the Debug number.
   3. Start the published build on port 5003 with the same environment as `preview.sh`:
      ```bash
      cd $OUT && ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5003 BaseUri=http://localhost:5003 \
        EntraId__Authority=http://localhost:8080/default EntraId__TenantId=11111111-1111-1111-1111-111111111111 \
        EntraId__ClientId=headroom EntraId__ClientSecret=preview dotnet Headroom.dll
      ```
   4. Run `node research/ttfr.mjs http://localhost:5003 7` for the Release number.
   The script logs in once through the mock provider. Each run then clears the HTTP cache, disables the cache and loads `/`. It reports the median of the runs. Over plain HTTP, Chrome negotiates the encoding itself, so the transferred bytes are not the Brotli total.
3. Test duration: stop the preview, then run `dotnet build`, then `dotnet test --no-build` three times with `DOCKER_HOST=unix:///var/run/docker.sock`. Take the median of the reported `duration`.

Compare the Release first render and the Brotli payload for the gain claims. The Debug number is only a check.
