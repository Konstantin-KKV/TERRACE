# Platform verification

| Platform | Scope |
|---|---|
| macOS x86-64 | Local .NET and Godot Mono tests, native window screenshots and pointer routes. The ad-hoc local QA bundle from `50525f0` passed signature verification and opened its launcher in a native 1280 × 720 window. |
| Windows CI | Headless and rendered launches, package inspection and existing live QA smoke. [Northern Circuit workflow](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47251846472) |
| Linux CI | Headless tests, rendered pointer input in both languages and a packaged run reopening a played campaign. [Verified workflow](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47259262034) |
| Steam | Storefront and publication are outside the current authorized scope. |

The local bundle was exported with the official universal Mono template from Godot 4.7.2. The engine's ad-hoc bundle signing is for local QA. Execution was checked on Intel. Arm64 execution and distribution signing remain open. [Godot macOS export documentation](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_macos.html)

## Directive 4 executable checkpoint

| Target | Observed result at `0b4647c` |
|---|---|
| Intel macOS | The standard ad-hoc app passed deep signature validation, opened the Russian launcher and passed ZIP integrity checks. A separate export with the test main loop selected the regional campaign, opened both atlas cohorts and saved. In Russian and English, process one booked and saved a paid fixture. Process two reopened Continue and advanced to the next season. The normal package uses its own user directory. The test main loop is absent from that package. |
| Windows CI | The job completed for the same source revision, including rendered interactions and packaged, two-process gameplay in both interface languages. The earlier atlas hash failure on a Windows checkout was corrected by pinning SVG line endings. [Verified Windows job](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47444474996) |
| Linux CI | The same revision passed the regression suite, rendered input, asset gate and packaged save/continue workflow. [Verified Linux job](https://github.com/Konstantin-KKV/TERRACE/actions/runs/47444475021) |

The desktop evidence is under `~/Desktop/TERRACE-Directive-4-QA/receipts/macos`. The two-process checks exercise a separate QA export from the same game sources. Apple Silicon native execution and independent human platform sessions remain outstanding.
