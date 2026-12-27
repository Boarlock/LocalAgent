# Third-party notices

This file records third-party software and models identified in the current
repository. It does not replace the license or terms supplied by each
upstream project. The proprietary `LICENSE` at the repository root applies
only to app-owned material.

This is a preliminary inventory, not a complete release bill of materials.
In particular, the exact resolved .NET MAUI version, the LLamaSharp package
version, and transitive NuGet dependencies must be verified against the
release build. Include all applicable notices for the precise release bundle
before distributing the app.

## Identified components

| Component | Version or source currently identified | License / terms |
| --- | --- | --- |
| llama.cpp native libraries | Built from commit [`1579b02545274244eb159d204218d8dfab37baf0`](https://github.com/ggml-org/llama.cpp/tree/1579b02545274244eb159d204218d8dfab37baf0) by `.github/workflows/llama-android.yml` | [MIT](https://raw.githubusercontent.com/ggml-org/llama.cpp/1579b02545274244eb159d204218d8dfab37baf0/LICENSE); copyright notice: The ggml authors, 2023-2026 |
| LLamaSharp | Referenced by app source; the exact NuGet package version is not pinned in `App.csproj` | Upstream project is [MIT](https://raw.githubusercontent.com/SciSharp/LLamaSharp/master/LICENSE); copyright notice: SciSharp STACK, 2025. Verify the package/version and bundled notices used by the release. |
| Markitdown.CSharp | NuGet `1.0.2`; source commit [`c8b82c9`](https://github.com/FabioSFernandes/markitdown.cshasp/tree/c8b82c9cdce10b8e84d2534c10472aac49bca1e8) | MIT; copyright notice: Fabio Fernandes, 2025 |
| .NET MAUI (`Microsoft.Maui.Controls`) | Version provided by `$(MauiVersion)` at build time | [MIT](https://raw.githubusercontent.com/dotnet/maui/main/LICENSE.txt); .NET Foundation and Contributors. Record the resolved package version for each release. |
| Microsoft.AspNetCore.WebUtilities | NuGet `10.0.16` | MIT; Microsoft Corporation |
| System.Security.Cryptography.Pkcs | NuGet `10.0.16` | MIT; Microsoft Corporation |
| Microsoft.Extensions.Logging.Debug | NuGet `10.0.0` | MIT; Microsoft Corporation |
| OpenMcdf | NuGet `3.4.0` | MPL-2.0; copyright notice and source repository are included in the [NuGet package metadata](https://www.nuget.org/packages/OpenMcdf/3.4.0). See the [Mozilla Public License 2.0](https://www.mozilla.org/MPL/2.0/) for its terms. |

The NuGet packages above can have their own dependencies. The
`Markitdown.CSharp` package, in particular, declares multiple transitive
dependencies. This list does not claim to enumerate every transitive
component. Generate and review a license inventory from the resolved release
dependencies before publishing.

## Planned Qwen GGUF model downloads

The model catalog defines these Qwen3.5 GGUF model sources:

- [Qwen3.5-2B-GGUF](https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/tree/f6d5376be1edb4d416d56da11e5397a961aca8ae), revision `f6d5376be1edb4d416d56da11e5397a961aca8ae`
- [Qwen3.5-4B-GGUF](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/tree/e87f176479d0855a907a41277aca2f8ee7a09523), revision `e87f176479d0855a907a41277aca2f8ee7a09523`
- [Qwen3.5-9B-GGUF](https://huggingface.co/unsloth/Qwen3.5-9B-GGUF/tree/3885219b6810b007914f3a7950a8d1b469d598a5), revision `3885219b6810b007914f3a7950a8d1b469d598a5`

Model weights are not included in this repository. The current app code loads
model files already present on the device; it does not yet implement the
downloads described by these catalog URLs. The applicable license and use,
redistribution, and attribution terms for the exact selected GGUF artifacts
have not been verified for this notice. Check the model card and any
upstream/base-model terms for each exact revision before shipping a download
feature or distributing model files, and add any required attribution or
notices. Do not assume that the app's proprietary license applies to model
files.

No Qwen4 model is listed here. Add one only after a specific public model,
revision, and its terms have been selected and verified.

## MIT license text

The MIT-licensed components listed above are subject to their respective
copyright notices and the following permission notice:

> MIT License
>
> Permission is hereby granted, free of charge, to any person obtaining a copy
> of this software and associated documentation files (the "Software"), to deal
> in the Software without restriction, including without limitation the rights
> to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
> copies of the Software, and to permit persons to whom the Software is
> furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all
> copies or substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
> IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
> FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
> AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
> LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
> OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
> SOFTWARE.
