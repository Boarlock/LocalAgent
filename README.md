# LocalAgent (Luna)

![Lines of code](https://img.shields.io/endpoint?url=https%3A%2F%2Fghloc.vercel.app%2Fapi%2FBoarlock%2FLocalAgent%2Fbadge%3Ffilter%3D.cs%24)

A local AI agent for Android, built with .NET MAUI and C#. The model runs entirely on the phone — no cloud, no account, your files stay yours — and acts through tool calls: reading, organizing, and managing files inside folders you explicitly grant it.

## How it works

- **On-device model.** A quantized GGUF model (currently Qwen3-4B-Instruct) runs locally via LLamaSharp/llama.cpp. Verified loading on physical arm64 hardware.
- **Task-scoped contexts.** Each job gets a fresh, small context instead of one rolling chat, so a 4B model only has to hold the current task, the current step, and the results that step depends on.
- **Logic in code, judgment in the model.** A hierarchical state machine drives the phases — planning, clarification, plan approval, per-step execution, verification, synthesis. The model decides tool calls; C# validates them, gates writes/deletes behind your approval, and records outcomes.
- **Your folders, your permission.** File access goes through Android's Storage Access Framework: the agent only sees folders you grant, paths are resolved against a cached directory tree, and the model never sees raw URIs.
- **Exact token budgets.** Prompts are counted with the model's own BPE tokenizer, so context limits are measured, not guessed.

## Status

Early development. The model loads on-device, the state machine and directory caching are in place, and the planning/execution loop is being built. Expect things to change.

## Building

Requires the .NET 10 SDK with the MAUI Android workload. The model file is not included — place a GGUF model in the app's `Models` folder on the device.

## License

No license yet — all rights reserved for now.
