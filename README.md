## A local AI agent for Android 

Built using .NET MAUI, LLamaSharp and MarkItDown.CSharp.

Current implementation:
- Each task gets a context window specific to that task, not a rolling chat window.
- A state machine keeps track of what step the model is currently in and which to go to next.
- The model gives calls and the code validates, performs the operations, then records the outcomes.
- File access is through Android's Storage Access Framework (SAF). Paths the model sees are a cached directory tree.
- All task operations can be restored, every call that modifes files or folders gets a restore record.

### Status

Early development, the model loads on device (Moto G Stylus 2025) and can perform tool calls, albeit with some mistakes occasionally.

### Legal and privacy

The app's own source code is proprietary; see [LICENSE](LICENSE). Third-party software and model terms are separate; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

The [privacy policy](docs/PRIVACY-POLICY.md) is a draft for review, not yet a published Play Store policy.
