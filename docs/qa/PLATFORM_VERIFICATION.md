# Platform verification

| Platform | Scope |
|---|---|
| macOS x86-64 | Local .NET and Godot Mono tests, native window screenshots and pointer routes. The ad-hoc local QA bundle from `50525f0` passed signature verification and opened its launcher in a native 1280 × 720 window. |
| Windows CI | Headless and rendered launches, package inspection and existing live QA smoke. [Northern Circuit workflow](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47251846472) |
| Linux CI | Headless tests, rendered pointer input in both languages and a packaged run reopening a played campaign. [Verified workflow](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47259262034) |
| Steam | Storefront and publication are outside the current authorized scope. |

The local bundle was exported with the official universal Mono template from Godot 4.7.2. The engine's ad-hoc bundle signing is for local QA. Execution was checked on Intel. Arm64 execution and distribution signing remain open. [Godot macOS export documentation](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_macos.html)
