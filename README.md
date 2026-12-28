# LocalAgent (Luna)

![Lines of code](https://img.shields.io/endpoint?url=https%3A%2F%2Fghloc.vercel.app%2Fapi%2FBoarlock%2FLocalAgent%2Fbadge%3Ffilter%3D.cs%24)

A local AI agent for Android, built with .NET MAUI. The model runs entirely on the phone, no cloud, no account, your files stay yours. The agent acts through tool calls: reading, moving, renaming, etc. files inside folders you grant access to.

## How it works

- A GGUF model (currently Qwen3.5) runs locally via LLamaSharp/llama.cpp.
- Each job, aka task, gets a fresh, small context instead of one rolling chat, so a 2B model only has to hold the current task, the current step.
- A state machine drives the phases. Deciding, clarification, executing, composing, etc. The model decides tool calls; C# validates / parses them, and records outcomes.
- File access goes through Android's Storage Access Framework. The agent only sees folders you grant, paths are resolved against a cached directory tree, and the model never sees raw URIs.
- All tasks are restorable. For every operation that changes file structure, a restore record is made and backup file stored if necessary. This ensures even if the model makes a mistakes your files are safe.

## Status

Early development. The model loads on device and can output tool calls. The state machine and directory caching are in place, and the planning / execution loop is being built. Expect some things to change.

## Legal and privacy

The app's own source code is proprietary; see [LICENSE](LICENSE). Third-party
software and model terms are separate; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The [privacy policy](docs/PRIVACY-POLICY.md) is a draft for review, not yet a
published Play Store policy. Replace its placeholders and verify it against
the release behavior before publishing the app.
